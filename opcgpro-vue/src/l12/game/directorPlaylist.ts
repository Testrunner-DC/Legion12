import { computed, shallowRef } from 'vue'
import { directorClips, type DirectorClip } from './directorMedia'

export type VideoRow = { link:string; title:string; tag:string; duration:string }
export const tags=['宣传片','教学片','赛事回顾','访谈','场间视频']
export function rowOf(clip:DirectorClip):VideoRow {
  const seconds=clip.seconds
  const duration=!clip.url && seconds ? Math.floor(seconds/60)+':'+String(seconds%60).padStart(2,'0') : ''
  const part=(clip.page??1)>1?'?p='+clip.page:''
  return {link:clip.url || 'https://www.bilibili.com/video/'+clip.id+'/'+part, title:clip.title,tag:clip.tag,duration}
}
export function readClip(row:VideoRow):DirectorClip {
  const link=row.link.trim()
  const tag=tags.includes(row.tag)?row.tag:'场间视频'
  const title=row.title.trim().slice(0,80)
  const bv=/^BV[0-9a-zA-Z]{10}$/
  let src:URL
  try { src=new URL(bv.test(link)?'https://www.bilibili.com/video/'+link:link) }
  catch { throw Error('请粘贴完整的视频链接或 BV 号') }
  if(src.username || src.password || (src.protocol!=='https:' && !(src.protocol==='http:' && src.origin===location.origin)))
    throw Error('请使用 HTTPS 视频链接')
  if(src.hostname==='b23.tv') throw Error('请在浏览器打开短链接，再复制含 BV 号的完整地址')
  if(['www.bilibili.com','bilibili.com','m.bilibili.com','player.bilibili.com'].includes(src.hostname)){
    const id=src.hostname==='player.bilibili.com'?src.searchParams.get('bvid'):src.pathname.split('/video/')[1]?.split('/')[0]
    if(!id || !bv.test(id)) throw Error('请使用含 BV 号的视频地址')
    const page=Number(src.searchParams.get('p') || 1)
    if(!Number.isSafeInteger(page) || page<1) throw Error('视频分 P 编号不正确')
    const time=row.duration.trim()
    if(time && !/^\d{1,4}(:[0-5]\d){0,2}$/.test(time)) throw Error('片长请填秒数或分:秒，如 03:21')
    const known=directorClips.find(c=>c.id===id && c.page===page)
    const seconds=time?time.split(':').reduce((n,x)=>n*60+Number(x),0):known?.seconds??0
    if(time && (!seconds || seconds>86400)) throw Error('片长应在 1 秒到 24 小时之间')
    return {id,page,seconds,title:title||id,tag,url:''}
  }
  if(!/\.(mp4|webm|m4v)$/i.test(src.pathname) && !directorClips.some(c=>c.url===src.href))
    throw Error('支持 B 站视频页、BV 号和 MP4、WebM、M4V 视频直链')
  return {id:src.href,title:title||src.pathname.split('/').at(-1)!.slice(0,80),url:src.href,seconds:0,tag}
}

export function useDirectorPlaylist(owner:string,playing:()=>boolean) {
  const key='l12.director.videos.v1.'+owner
  function load():DirectorClip[]{
    try {
      const raw=localStorage.getItem(key)
      if(raw) return (JSON.parse(raw) as VideoRow[]).map(readClip)
    } catch { /* Unavailable storage or invalid old data. */ }
    return [...directorClips]
  }
  const list=shallowRef(load())
  const current=shallowRef<DirectorClip|undefined>(list.value[0])
  const queued=shallowRef<DirectorClip>()
  const next=computed(()=>{
    if(queued.value) return queued.value
    const index=list.value.findIndex(c=>c.id===current.value?.id && c.page===current.value?.page)
    return list.value.length?list.value[(index+1)%list.value.length]:undefined
  })
  function advance(){
    current.value=next.value
    queued.value=undefined
  }
  function save(clips:DirectorClip[],cue:number){
    list.value=clips
    queued.value=clips[cue]
    if(!playing()) {
      current.value=queued.value || clips[0]
      queued.value=undefined
    }
    try { localStorage.setItem(key,JSON.stringify(clips.map(rowOf))); return true }
    catch { return false }
  }
  return {list,current,next,queued,advance,save}
}
