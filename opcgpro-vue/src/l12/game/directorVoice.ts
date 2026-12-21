import { reactive, watch } from 'vue'
import { directorMix as mix } from './directorMix'
import type { Call } from './directorCommentary'

// Pairing and program state last only for the lifetime of this director window.
export const commentary = reactive({
  mode:'off' as 'off'|'preview'|'live', code:'', status:'未连接', last:'', ready:false, editor:false,
})
const endpoint='http://127.0.0.1:18762/'
// Bypass platform auth entirely. Never follow redirects or attach cookies.
function localAudio(route:'ready'|'speak', signal:AbortSignal, choices?:string[]) {
  return fetch(endpoint+route,{method:'POST', credentials:'omit', redirect:'error', referrerPolicy:'no-referrer',
    headers:{'X-L12-Code':commentary.code.trim(),'Content-Type':'application/json'},
    signal, body:choices?JSON.stringify(choices):undefined})
}
let probe:AbortController|undefined
export async function connectVoice() {
  probe?.abort()
  const attempt=probe=new AbortController()
  const timeout=window.setTimeout(()=>attempt.abort(),3500)
  commentary.mode='off'
  commentary.ready=false
  commentary.status='连接中'
  try {
    const res=await localAudio('ready',attempt.signal)
    if(probe!==attempt) return
    commentary.ready=res.ok
    commentary.editor=res.headers.get('X-Editor')==='local'
    commentary.status=res.ok?'已连接':res.status===403?'配对码不正确':'服务未就绪'
  } catch {
    if(probe===attempt) commentary.status='连接失败，请检查本机服务和浏览器本地网络权限'
  } finally { window.clearTimeout(timeout) }
}

export function createVoiceChannel(context:()=>AudioContext|undefined, lowerMusic:(yes:boolean)=>void) {
  let active:AbortController|undefined
  let priority=0, watchdog=0, endTimer=0
  let pending:{line:Call;expires:number}|undefined
  let gain:GainNode|undefined
  const sources=new Set<AudioBufferSourceNode>()
  function clear() {
    active?.abort()
    active=undefined
    pending=undefined
    priority=0
    window.clearTimeout(watchdog)
    window.clearTimeout(endTimer)
    for(const src of sources) { src.onended=null; src.stop(); src.disconnect() }
    sources.clear()
    lowerMusic(false)
    commentary.last=''
    if(commentary.ready) commentary.status='已连接'
  }
  watch(()=>commentary.code,()=>{
    probe?.abort()
    probe=undefined
    commentary.ready=false
    commentary.mode='off'
    commentary.status='未连接'
    clear()
  },{flush:'sync'})
  watch([()=>mix.master,()=>mix.voice],()=>{
    if(!mix.master || !mix.voice) clear()
    if(gain) gain.gain.value=mix.master*mix.voice/10000
  },{flush:'sync'})

  function offer(line?:Call) {
    if (!line?.options.length || commentary.mode==='off') return
    if(commentary.mode==='preview') {
      commentary.last=line.options[0]
      return
    }
    if(!commentary.ready || !mix.master || !mix.voice) return
    const ctx=context()
    if(!ctx || ctx.state!=='running') {
      commentary.status='请在节目窗口点击一次恢复音频'
      return
    }
    if(active) {
      if(line.priority===1) return
      if(priority===1 || line.priority>=5) clear()
      else {
        // Keep at most one fresh outcome. Never build a narration backlog.
        if(!pending || line.priority>=pending.line.priority || pending.expires<performance.now())
          pending={line,expires:performance.now()+1450}
        return
      }
    }
    priority=line.priority
    const job=active=new AbortController()
    commentary.last=line.options[0]
    commentary.status='合成中'
    const fail=(message:string)=>{
      if(active!==job) return
      clear()
      commentary.ready=false
      commentary.mode='off'
      commentary.status=message
    }
    const finish=()=>{
      if(active!==job) return
      active=undefined
      window.clearTimeout(watchdog)
      lowerMusic(false)
      commentary.status='已连接'
      const next=pending
      pending=undefined
      if(next && next.expires>=performance.now()) offer(next.line)
    }
    const deadline=(ms:number)=>{
      window.clearTimeout(watchdog)
      watchdog=window.setTimeout(()=>fail('合成超时，请重新连接'),ms)
    }
    deadline(line.priority===1?4600:2400)
    void (async()=>{
      const res=await localAudio('speak',job.signal,line.options)
      if(active!==job) return
      if(res.status===429) { finish();return }
      if(!res.ok || !res.body) throw Error()
      commentary.editor=res.headers.get('X-Editor')==='local'
      commentary.last=line.options[Number(res.headers.get('X-Choice'))]??line.options[0]
      const reader=res.body.getReader()
      if(!gain) { gain=ctx.createGain();gain.connect(ctx.destination) }
      gain.gain.value=mix.master*mix.voice/10000
      let edge=0, carry:number|undefined, bytes=0
      for(;;) {
        const {done,value}=await reader.read()
        if(active!==job) return
        if(done) break
        if(ctx.state!=='running') { clear();return }
        bytes+=value.length
        if(bytes>1440000) throw Error()
        const prefix=carry===undefined?0:1
        const raw=new Uint8Array(value.length+prefix)
        if(carry!==undefined) raw[0]=carry
        raw.set(value,prefix)
        carry=raw.length%2?raw.at(-1):undefined
        if(raw.length<2) continue
        const samples=new Int16Array(raw.buffer,0,Math.floor(raw.length/2))
        const buf=ctx.createBuffer(1,samples.length,24000)
        const data=buf.getChannelData(0)
        for(let i=0;i<data.length;i++) data[i]=samples[i]/32768
        const src=ctx.createBufferSource()
        src.buffer=buf
        src.connect(gain)
        sources.add(src)
        src.onended=()=>{sources.delete(src);src.disconnect()}
        if(!edge) { lowerMusic(true);commentary.status='解说中' }
        const at=Math.max(edge,ctx.currentTime+(edge ? .005 : .10))
        src.start(at)
        edge=at+buf.duration
        deadline(3000)
      }
      if(!edge || carry!==undefined) throw Error()
      window.clearTimeout(watchdog)
      const checkEnd=()=>{
        if(active!==job) return
        if(ctx.state!=='running') {clear();return}
        if(!sources.size) finish()
        else endTimer=window.setTimeout(checkEnd,40)
      }
      checkEnd()
    })().catch(()=>fail('语音中断，请检查本机服务并重新连接'))
  }
  function destroy(){
    clear()
    probe?.abort()
    probe=undefined
    gain?.disconnect()
    Object.assign(commentary,{mode:'off',code:'',ready:false,editor:false,status:'未连接'})
  }
  return {offer,clear,destroy}
}
