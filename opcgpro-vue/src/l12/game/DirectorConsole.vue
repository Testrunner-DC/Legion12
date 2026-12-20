<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { Card, GameState } from '../types'
import type { DirectorDetail } from './useDirectorStudio'
import { reviewDuel } from './useDirectorStory'
import DirectorLookup from './DirectorLookup.vue'
import DirectorMixer from './DirectorMixer.vue'
import CardImage from '../CardImage.vue'
import { masterProfileUrl, siteBrandIconUrl } from '../specialAssets'

const props=defineProps<{
  game:GameState | null; host:HTMLElement; status:string; hands:boolean[]; delay:number; auto:boolean
  disabled:boolean; output:string; emergency:boolean
}>()
const emit=defineEmits<{
  emergency:[]; hand:[side:number]; take:[detail:DirectorDetail,side?:number]; clear:[]; auto:[]; delay:[number]; close:[]
}>()
const zones=ref(['hand','hand'])
const selection=ref<{card:DirectorDetail; side?:number; private?:boolean; sequence?:number} | null>(null)
const players=computed(()=>props.game?.players ?? [])
const history=computed(()=>[...(props.game?.recentEvents ?? [])].reverse())
const preview=computed(()=>selection.value?.card)
const latestAttack=computed(()=>props.game && reviewDuel(props.game))
const source=(i:number)=>history.value.find(e=>e.playerIndex===i &&
  ['play','effect-response','effect-activation','effect-trigger'].includes(e.type) && face(e.cards?.[0]))
function face(c?:Card|null):c is Card {
  return !!c?.cardId && c.cardId!=='hidden-card' && !c.hidden
}
function cards(i:number){
  const p=players.value[i]
  return zones.value[i]==='hand' ? p.hand ?? [] : [...(p.graveyard ?? [])].reverse()
}
function chooseZone(i:number,zone:string) {
  zones.value[i]=zone
  const card=cards(i).find(face)
  selection.value=card?{card,side:i,private:zone==='hand'}:null
}
function master(i:number) {
  const m=players.value[i].master
  return {cardId:m.masterId,name:m.masterName,imageUrl:m.masterImageUrl,effectText:m.effectText}
}
function pick(c:Card|undefined,i?:number,secret=false) {
  if (face(c)) selection.value={card:c,side:i,private:secret}
}
function review() {
  if(latestAttack.value) selection.value=latestAttack.value
}
// A pending preview follows a redirect within this attack only. Never substitute the next attack.
watch(latestAttack,(next,previous)=>{
  const id=selection.value?.sequence
  if(id==null || id!==previous?.sequence) return
  if(next?.sequence===id) selection.value=next
  else if(!next) selection.value=null
})
function take() {
  const selected=selection.value
  if (!selected || selected.private || props.disabled || !props.game) return
  emit('take',selected.card,selected.side)
}
function clear() { selection.value=null; emit('clear') }
function key(e:KeyboardEvent) {
  if(e.code==='F8' && !e.repeat && !e.ctrlKey && !e.metaKey && !e.altKey) {
    e.preventDefault()
    if(!props.emergency) emit('emergency')
    return
  }
  if((e.target as HTMLElement)?.closest?.('input,textarea,select,dialog,[contenteditable=true]')) return
  if(e.repeat || e.altKey || e.metaKey || e.ctrlKey || e.shiftKey || e.isComposing) return
  if(e.key==='Escape') { clear(); e.preventDefault(); return }
  if(props.disabled || !props.game || (e.target as HTMLElement)?.tagName==='SELECT') return
  const index=['Digit2','Numpad2','Digit4','Numpad4','KeyE','KeyD'].includes(e.code)?1:0
  switch(e.code) {
    case 'Digit1': case 'Digit2': case 'Numpad1': case 'Numpad2': chooseZone(index,'hand');break
    case 'Digit3': case 'Digit4': case 'Numpad3': case 'Numpad4': chooseZone(index,'graveyard');break
    case 'KeyQ': case 'KeyE':selection.value={card:master(index),side:index};break
    case 'KeyA': case 'KeyD':pick(source(index)?.cards?.[0],index);break
    case 'KeyW':pick(props.game.activeDisaster ?? undefined);break
    case 'KeyR':review();break
    case 'Space':emit('auto');break
    default:return
  }
  e.preventDefault()
}
const hostWindow=props.host.ownerDocument.defaultView!
onMounted(()=>hostWindow.addEventListener('keydown',key,true))
onBeforeUnmount(()=>hostWindow.removeEventListener('keydown',key,true))
// Permanent public preview until the director replaces it. Private faces must still
// disappear when the hand changes, or if access to the scene is lost.
watch([()=>props.disabled,()=>props.game?.matchId],()=>{selection.value=null})
watch(()=>players.value.map(p=>p.hand?.map(c=>[c.instanceId,c.cardId,c.hidden]).join('|')), (now,old)=>{
  const i=selection.value?.side
  if(selection.value?.private && i!=null && now[i]!==old[i]) selection.value=null
})
</script>
<template>
  <main class="studio" :class="{series:!!$slots.default}">
    <header>
      <img :src="siteBrandIconUrl" alt=""><h1>赛事导播台</h1>
      <span class="private">仅供导播预览</span>
      <span class="out" role="status"><i></i> 播出　{{ output }}</span>
      <label>播出延时
        <select :disabled="emergency" :value="delay" @change="emit('delay',Number(($event.target as HTMLSelectElement).value))">
          <option v-for="n in [0,5,15,30,60]" :key="n" :value="n">{{ n?n+' 秒':'实时' }}</option>
        </select>
      </label>
      <DirectorMixer />
      <button class="panic" :class="{restore:emergency}" @click="emit('emergency')">{{ emergency?'恢复播出':'应急垫片 F8' }}</button>
      <button title="关闭后节目窗口仍保持锁定，按 F 解除" @click="emit('close')">关闭控制台</button>
    </header>
    <section v-if="!game || disabled" class="wait">{{ status }}</section>
    <section v-else class="surface">
      <article v-for="(p,i) in players" :key="i" class="seat" :class="{right:i===1,on:hands[i]}">
        <div class="identity">
          <button class="master" @click="selection={card:master(i),side:i}">
            <img :src="masterProfileUrl(p.master.masterId,p.master.masterImageUrl)" :alt="p.master.masterName">
          </button>
          <div><h2>{{ p.name }}</h2><small>{{ p.master.masterName }}　{{ p.master.hp }} / {{ p.master.maxHp }}</small></div>
          <button @click="selection={card:master(i),side:i}">主宰 <kbd>{{ i?'E':'Q' }}</kbd></button>
        </div>
        <nav>
          <button :aria-pressed="zones[i]==='hand'" @click="chooseZone(i,'hand')">手牌 {{ p.handCount }} <kbd>{{ i+1 }}</kbd></button>
          <button :aria-pressed="zones[i]==='graveyard'" @click="chooseZone(i,'graveyard')">墓地 {{ p.graveyardCount ?? p.graveyard?.length ?? 0 }} <kbd>{{ i+3 }}</kbd></button>
          <button :disabled="!source(i)" @click="pick(source(i)?.cards?.[0],i)">最近出牌 <kbd>{{ i?'D':'A' }}</kbd></button>
        </nav>
        <div class="cards">
          <button v-for="c in cards(i)" :key="c.instanceId" :disabled="!face(c)" :class="{chosen:preview===c}"
            @click="pick(c,i,zones[i]==='hand')">
            <CardImage v-if="face(c)" :card-id="c.cardId" :legacy-url="c.imageUrl" :alt="c.name" intent="board" eager/>
            <span v-else>未公开</span>
          </button>
          <small v-if="!cards(i).length">{{ zones[i]==='hand'?'暂无手牌':'暂无可查看的墓地卡牌' }}</small>
        </div>
        <button class="broadcast" :aria-pressed="hands[i]" :disabled="!p.hand?.length && !hands[i]" @click="emit('hand',i)">
          {{ hands[i]?'正在播出 · 收起':'播出'+(i?'右':'左')+'侧手牌' }}
        </button>
      </article>
      <article class="monitor">
        <div class="match"><b>{{ game.directorTable?.name || '赛事对局' }}</b><span>第 {{ game.round }} 回合</span></div>
        <nav>
          <button :disabled="!face(game.activeDisaster)" @click="pick(game.activeDisaster ?? undefined)">天灾 <kbd>W</kbd></button>
          <DirectorLookup @select="selection={card:$event}"/>
          <button :disabled="!latestAttack" @click="review">最近交战 <kbd>R</kbd></button>
        </nav>
        <div class="view">
          <template v-if="preview">
            <div class="faces" :class="{pair:preview.opponent}">
              <CardImage :card-id="preview.cardId" :legacy-url="preview.imageUrl" :alt="preview.name" intent="board" eager/>
              <template v-if="preview.opponent"><b>VS</b>
                <CardImage :card-id="preview.opponent.cardId" :legacy-url="preview.opponent.imageUrl" :alt="preview.opponent.name" intent="board" eager/>
              </template>
            </div>
            <h2>{{ preview.name }}{{ preview.opponent?' 对 '+preview.opponent.name:'' }}</h2>
            <p>{{ preview.effectText }}</p>
          </template>
          <template v-else>
            <h3>对局记录</h3>
            <ol><li v-for="e in history.slice(0,7)" :key="e.sequence">{{ e.text }}</li></ol>
            <small v-if="!history.length">等待对局事件</small>
            <p>选择两侧卡牌，在这里预览。<br>两侧手牌仅在点击播出后进入直播画面。</p>
          </template>
        </div>
        <button class="take" :disabled="!selection || selection.private" @click="take">
          {{ selection?.private?'手牌仅供预览':'播出特写' }}
        </button>
      </article>
    </section>
    <div v-if="$slots.default" class="extras"><slot /></div>
    <footer><span>播出锁已开启　·　仅采集节目窗口</span>
      <button :disabled="emergency" :aria-pressed="auto" @click="emit('auto')">自动特写 {{ auto?'开':'关' }} <kbd>Space</kbd></button>
      <button :disabled="emergency" class="reset" @click="clear">恢复战场 <kbd>Esc</kbd></button>
    </footer>
  </main>
</template>
