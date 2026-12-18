<script setup lang="ts">
import { ref } from 'vue'
import { directorClips, type DirectorClip } from './directorMedia'
import { readClip, rowOf, tags, type VideoRow } from './directorPlaylist'

const props=defineProps<{
  list:DirectorClip[]
  current?:DirectorClip
  next?:DirectorClip
  queued?:DirectorClip
  playing:boolean
  save:(clips:DirectorClip[],cue:number)=>boolean
}>()
const dialog=ref<HTMLDialogElement>()
const rows=ref<VideoRow[]>([])
const error=ref('')
const volatile=ref(false)
const cue=ref(-1)
function open(){
  rows.value=props.list.map(rowOf)
  error.value=''
  cue.value=props.queued?props.list.indexOf(props.queued):-1
  dialog.value?.showModal()
}
function replace(items:VideoRow[]){
  rows.value=items
  cue.value=-1
  error.value=''
}
function move(index:number,offset:number){
  const items=rows.value.slice()
  const picked=items[cue.value]
  const [row]=items.splice(index,1)
  items.splice(index+offset,0,row)
  replace(items)
  cue.value=picked?items.indexOf(picked):-1
}
function changeLink(row:VideoRow){
  if(props.list.some(c=>c.title===row.title)) row.title=''
  row.duration=''
  error.value=''
}
function apply(){
  const clips:DirectorClip[]=[]
  for(const row of rows.value){
    try {
      const clip=readClip(row)
      if(!clip.url && !clip.seconds) throw Error('请填写该分集片长，以便自动轮播')
      if(clips.some(c=>c.id===clip.id && c.page===clip.page)) throw Error('列表中已有该视频')
      clips.push(clip)
    } catch(e) {
      error.value='第 '+(clips.length+1)+' 条 · '+(e as Error).message
      return
    }
  }
  volatile.value=!props.save(clips,cue.value)
  dialog.value?.close()
}
</script>
<template>
  <button type="button" class="playlist-open" @click="open">场间片单 · {{ list.length }}</button>
  <span v-if="list.some(c=>!c.url && !c.seconds)" role="status">未填片长的视频已跳过，请编辑片单</span>
  <span v-if="volatile" role="status">浏览器无法保存，仅本次连播有效</span>
  <dialog ref="dialog" class="playlist" aria-label="场间片单" @keydown.stop>
    <form @submit.prevent="apply">
      <div class="plist-title"><h2>场间片单</h2><span>仅导播可见</span><button type="button" @click="dialog?.close()">取消</button></div>
      <div class="playlist-status">
        <b>{{ playing?'正在播放':'备播' }}</b><span>{{ current?.title || '等待画面' }}</span>
        <b>{{ cue>=0?'待播选择':'下一条' }}</b><span>{{ cue>=0 ? rows[cue]?.title || '第 '+(cue+1)+' 条' : next?.title || '等待画面' }}</span>
      </div>
      <p>粘贴 B 站链接、BV 号或视频直链。B 站按分集片长自动轮播，默认两条可自动识别，其他请填分:秒。直链播完自动切换。</p>
      <div class="plist-items">
        <div v-for="(row,i) in rows" :key="i" class="plist-row">
          <b>{{ String(i+1).padStart(2,'0') }}</b>
          <div class="plist-fields">
            <input v-model="row.link" aria-label="视频链接" placeholder="B 站链接 / BV 号 / MP4、WebM、M4V 直链" autocomplete="off" spellcheck="false" @input="changeLink(row)">
            <select v-model="row.tag" aria-label="视频类别"><option v-for="tag in tags" :key="tag">{{ tag }}</option></select>
            <input v-model="row.title" aria-label="播出标题" maxlength="80" placeholder="播出标题">
            <input v-model="row.duration" aria-label="B 站片长" placeholder="分:秒" maxlength="10">
          </div>
          <div class="plist-actions">
            <button type="button" :aria-pressed="cue===i" @click="cue=cue===i?-1:i">{{ playing?'下一条':'首播' }}</button>
            <button type="button" aria-label="上移" :disabled="!i" @click="move(i,-1)">↑</button>
            <button type="button" aria-label="下移" :disabled="i===rows.length-1" @click="move(i,1)">↓</button>
            <button type="button" @click="replace(rows.filter((_,n)=>i!==n))">移除</button>
          </div>
        </div>
        <p v-if="!rows.length">片单为空，场间将显示赛事等待画面。</p>
      </div>
      <div class="plist-tools">
        <button type="button" @click="rows=[...rows,{link:'',title:'',tag:'场间视频',duration:''}]">＋ 添加链接</button>
        <button type="button" @click="replace(directorClips.map(rowOf))">恢复默认</button>
      </div>
      <p v-if="error" role="alert">{{ error }}</p>
      <div class="plist-end"><span>保存在本机当前账号，排位和赛事共用。保存不会中断当前视频。</span>
        <button type="submit">保存片单</button>
      </div>
    </form>
  </dialog>
</template>
