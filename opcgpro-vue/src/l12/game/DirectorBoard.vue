<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { Card, GameState, Phase, PlayerView } from '../types'
import { directorRanked } from './directorMode'
import { retainDirectorFace } from './directorExit'
import { useDirectorAccess } from '../directorAccess'
import { masterProfileUrl, disasterRoundUrl, destructionRoundBackUrl, factionLogoUrls, siteBrandIconUrl } from '../specialAssets'
import { getFactionPresentation } from '../factionPresentation'
import { canopicRelicPresentation } from './canopicRelicPresentation'
import { createPresentationSequenceCoordinator } from './presentationSequenceCoordinator'
import DirectorDraft from './DirectorDraft.vue'
import type { DirectorDetail } from './useDirectorStudio'
import { compactRevealReceipt } from './publicRevealReceipt'
import { effectResultPresentationText } from './effectResultPresentation'
import PlayerMat from './PlayerMat.vue'
import DirectorSignal from './DirectorSignal.vue'
import DirectorMeter from './DirectorMeter.vue'
import DirectorRail from './DirectorRail.vue'
import { useDirectorStory } from './useDirectorStory'
import { useDirectorCues } from './useDirectorCues'
import { audioPreferences } from '../audioPreferences'
import CardImage from '../CardImage.vue'
import AttackConnectionPresentationLayer from './AttackConnectionPresentationLayer.vue'
import CombatMotionPresentationLayer from './CombatMotionPresentationLayer.vue'
import ZoneMovementPresentationLayer from './ZoneMovementPresentationLayer.vue'
import CardStateTransitionLayer from './CardStateTransitionLayer.vue'
import TroopsDeltaFloats from './TroopsDeltaFloats.vue'

const props = defineProps<{ game: GameState; online: boolean; locked: boolean }>()
const emit = defineEmits<{ exit: []; studio: [] }>()
const { wide } = useDirectorAccess()
const clean = defineModel<boolean>('clean',{ required:true })
const auto = defineModel<boolean>('auto',{ required:true })
const draft = computed(()=>props.game.phase==='DisasterPreparation' && ['all','season'].includes(props.game.disasterMode) && (props.game.disasterPreparationStep ?? 0)<6)
const focus = ref<DirectorDetail | null>(null)
const phase: Record<Phase, string> = {
  Initiative: '先后手', DisasterPreparation: '天灾准备', Mulligan: '调度', Disaster: '触发天灾',
  Reset: '重置阶段', Draw: '抽牌阶段', Morale: '士气阶段', Main: '主要阶段',
  End: '结束阶段', Defense: '进攻结算', GameOver: '对局结束',
}
const busy = ref(false)
const sequence = createPresentationSequenceCoordinator(value => { busy.value = value })
const combat = computed(() => props.game.pendingDefense)
const disaster = computed(() => props.game.activeDisaster?.hidden ? null : props.game.activeDisaster)
const events = computed(() => props.game.recentEvents ?? [])
const effects = computed(() => ({ events: events.value, matchId: props.game.matchId,
  revision: props.game.revision, sequenceCoordinator: sequence }))
const message = computed(() => {
  const g = props.game
  if (g.phase === 'GameOver' && !busy.value)
    return g.winner != null && g.players[g.winner] ? g.players[g.winner].name + ' 获胜' : g.winnerReason || '对局结束'
  if (beat.value) return beat.value.text
  if (duel.value && combat.value && clean.value) {
    switch(combat.value.stage){
      case 'AttackerAttackTiming': return '进攻方响应中'
      case 'DefenderAttackTiming': return '等待防守方响应'
      case 'DefenseChoice': return '防守方决策中'
      default:return '交战结算中'
    }
  }
  if (combat.value) {
    const { attackerPlayer, attackerInstanceId, target, attackValue } = combat.value
    const units = g.players.flatMap(p=>p.field.flat()).filter(c=>c && !c.hidden)
    const a = units.find(c=>c?.instanceId===attackerInstanceId)
    const b = units.find(c=>c?.instanceId===target.instanceId)
    return (a?.name || g.players[attackerPlayer]?.name)+'　'+(attackValue>0?attackValue:a?.troops||'响应中')+'　→　'+
      (target.type==='master'?g.players[1-attackerPlayer]?.master.masterName:b?.name || '防守方')
  }
  const e = [...events.value].reverse().find(event => !['priority-pass','stack-push','prompt','prompt-resolved','combat-stage','combat-resume','authority-event','attack-ended'].includes(event.type))
  const source = e?.cards?.[0]
  const side = e?.playerIndex
  const actor = side===0 || side===1 ? g.players[side]?.name : ''
  const face = source && !source.hidden && source.cardId && source.cardId!=='hidden-card' ? source : undefined
  const semantic = face && e?.playerLogSemantic?.sourceInstanceId===face.instanceId ? e?.playerLogSemantic : undefined
  const max = clean.value ? 54 : 32
  if (e?.type==='effect-result' && face) {
    const result = compactRevealReceipt(e,face,events.value) ?? effectResultPresentationText(e,face)
    const receipt = result.replace(/\s+/g,' ').trim()
    const line = receipt.includes(face.name) ? receipt : face.name+'　'+receipt
    if (line.length<=max) return line
    const status = { resolved:'结算完成',negated:'被无效',skipped:'已跳过',failed:'未能完成',
      declined:'选择不发动',declared:'发动',unavailable:'无法发动' }[e.effectResultStatus ?? 'resolved']
    const outcome = semantic?.outcomeLabel?.trim()
    return face.name+'　'+(outcome && outcome.length+face.name.length<max ? outcome : status)
  }
  if (cut.value && (!e || e.sequence<=cut.value.sequence)) {
    const {source,title,card,position}=cut.value
    return [source,title,card.name,position && '→ '+position].filter(Boolean).join('　')
  }
  const text = e?.text?.trim()
  if (text && text.length<=max) return text
  if (semantic && face) {
    const fact = [face.name,semantic.actionLabel,semantic.outcomeLabel].filter(Boolean).join('　')
    if (fact.length<=max) return fact
  }
  return [actor,phase[g.phase]].filter(Boolean).join('　')
})
const category = computed(()=>props.game.phase==='GameOver'?'赛果':beat.value?.tag ?? (combat.value?'进攻':
  events.value.at(-1)?.type==='effect-result'?'结算':cut.value?'焦点':'对局记录'))
const panels = computed(() => props.game.players.map(player => {
  const { primary, retained } = canopicRelicPresentation(player)
  const relic = primary ?? retained.at(-1)
  const slots = Array.from({ length: 6 }, (_, i) => player.field[Math.floor(i / 3)]?.[i % 3])
  return { player, slots, relic, extra: retained.length - Number(!primary && !!relic),
    active: player.morale.filter(x => !x.tapped).length + (player.temporaryMorale ?? 0) }
}))
// Hand cards are rendered only by the explicitly opened side panel.
const fieldPlayers = computed(() => props.game.players.map(player => ({ ...player, hand: undefined })))
const hands = ref([false, false])
const live = computed(() => wide.value && props.online && !draft.value && props.game.phase !== 'GameOver')
const motion = computed(() => audioPreferences.animation)
const hold = computed(() => motion.value === 'fast' ? 2400 : 3800)
const showMotion = computed(() => motion.value !== 'off')
const visible = ref(!document.hidden)
const ready = () => live.value && auto.value && showMotion.value && !focus.value &&
  !hands.value.some(Boolean) && visible.value
const {beat,broad,duel,reset:resetStory}=useDirectorStory(()=>props.game,ready,()=>motion.value==='fast')
const { current:cut, combat:exchange, dismiss:nextCut, reset:cancelCuts } =
  useDirectorCues(() => props.game, ready, () => hold.value, () => broad.value)
const storm = computed(() => cut.value?.kind === 'disaster' ? cut.value : null)
const dim = computed(() => auto.value && !!exchange.value && !focus.value && !hands.value.some(Boolean))
const hit = ref([0,0])
watch(() => props.game.players.map(p => p.master.hp), (hp,old) => {
  if (!live.value || !showMotion.value) return
  hp.forEach((value,i) => { if (value < old[i]) hit.value[i]++ })
})
function closePanels() {
  resetStory()
  hands.value = [false, false]
  focus.value = null
  cancelCuts()
}
function toggleHand(side: number) {
  if (!live.value) return
  hands.value[side] = !hands.value[side]
  focus.value = null
  if (hands.value[side]) cancelCuts()
}
function hideOnBlur() {
  visible.value = !document.hidden
  if (!visible.value) closePanels()
}
watch([() => props.game.matchId, live], closePanels)
onMounted(() => document.addEventListener('visibilitychange', hideOnBlur))
onBeforeUnmount(() => { document.removeEventListener('visibilitychange', hideOnBlur); cancelCuts() })
const origin = ref<number | undefined>()
function inspect(card?: DirectorDetail | null, side?: number) {
  if (!card?.cardId || ('hidden' in card && card.hidden)) return
  origin.value = side
  focus.value = focus.value?.cardId === card.cardId ? null : card
}
function master(player: PlayerView) {
  const m = player.master
  inspect({ cardId: m.masterId, name: m.masterName, imageUrl: m.masterImageUrl, effectText: m.effectText }, player.playerIndex)
}
function highlighted(card?: Card | null) {
  return !!(auto.value && card && !card.hidden && (beat.value?.target === card.instanceId || duel.value?.from===card.instanceId || duel.value?.to===card.instanceId || exchange.value?.attackerInstanceId === card.instanceId
    || exchange.value?.target.instanceId === card.instanceId || cut.value?.card.instanceId === card.instanceId))
}
const output=computed(()=>focus.value?.name || (hands.value.some(Boolean)?
  ['左','右'].filter((_,i)=>hands.value[i]).join('、')+'侧手牌':cut.value?.card.name || beat.value?.tag))
// Consent covers only the faces shown when the operator opened this side.
watch(()=>props.game.players.map(p=>JSON.stringify(p.hand?.map(c=>[c.instanceId,c.cardId,c.hidden]))), (ids,old)=>{
  ids.forEach((id,i)=>{if(id!==old[i]) hands.value[i]=false})
})
defineExpose({ draft, live, hands, closePanels, inspect, toggleHand, output })
function key(event: KeyboardEvent) {
  if (props.locked) return
  if (event.defaultPrevented || event.repeat || event.metaKey || event.ctrlKey || event.altKey || event.isComposing) return
  if (event.shiftKey) return
  if (event.code === 'Digit1' || event.code === 'Digit2' || event.code === 'Numpad1' || event.code === 'Numpad2') {
    toggleHand(event.code.endsWith('1') ? 0 : 1)
  } else if (event.key === 'Escape') {
    if (focus.value || hands.value.some(Boolean) || cut.value) closePanels()
    else clean.value = false
  } else if (event.key.toLowerCase() === 'f') { closePanels(); clean.value = !clean.value }
  else if (event.code === 'Space' && !(event.target instanceof HTMLButtonElement)) auto.value = !auto.value
  else return
  event.preventDefault()
}
watch([wide, () => props.online], ([allowed, online]) => {
  if (!allowed || !online) { closePanels(); sequence.reset() }
  if (!allowed && online) emit('exit')
}, { immediate: true })
onMounted(() => window.addEventListener('keydown', key))
onBeforeUnmount(() => { window.removeEventListener('keydown', key); sequence.reset() })
</script>
<template>
  <div class="director" :class="{ clean }" :data-motion="motion" :style="{'--hold':hold+'ms'}">
    <div v-if="!wide || !online" role="status">{{ wide ? '等待恢复连接' : '导播仅支持桌面宽屏' }}</div>
    <template v-else>
      <div class="canvas" data-l12-game-stage>
        <div id="desk" :inert="locked" :data-disaster="disaster?.cardId" :data-impact="beat?.tone" :data-struck="beat?.side" :class="{ dueling:dim, drafting:draft }">
          <div class="flight-anchors" aria-hidden="true">
            <template v-for="(p,side) in game.players" :key="'flight-'+p.playerIndex">
              <i v-for="zone in ['library','hand','graveyard']" :key="zone" class="flight-anchor"
                :class="{right:side===1}" :data-director-anchor="zone" :data-director-owner="p.playerIndex" aria-hidden="true"></i>
            </template>
          </div>
          <Transition name="draft-switch"><DirectorDraft v-if="draft" :game="game" :clean="clean" /></Transition>
          <aside v-for="({ player:p, slots, relic, extra, active }, k) in panels" :key="p.playerIndex"
            :class="{r:k===1,critical:p.master.hp>0 && p.master.hp*4<=p.master.maxHp}" :data-player-index="p.playerIndex">
            <header :class="{turn:game.activePlayer===p.playerIndex}"><b>{{ p.name }}</b><small>{{ game.firstPlayer===p.playerIndex?'先手':'后手' }}{{ game.activePlayer===p.playerIndex?' · 当前回合':'' }}</small></header>
            <div class="hero" :class="{ solo: !relic }">
              <button class="portrait" data-l12-zone="master" :data-card-instance-id="'master-'+p.playerIndex"
                :class="{ targeted: auto && exchange?.target.type==='master' && exchange.attackerPlayer!==p.playerIndex }" @click="master(p)">
                <span v-if="hit[k]" :key="hit[k]" class="hit" @animationend="hit[k]=0"></span>
                <img :src="masterProfileUrl(p.master.masterId,p.master.masterImageUrl)" :alt="p.master.masterName" @error.once="($event.target as HTMLImageElement).src=p.master.masterImageUrl || siteBrandIconUrl">
              </button>
              <button v-if="relic && !relic.hidden" class="relic" :class="{ready:relic.abilities?.some(a=>a.enabled===true && !a.triggerOnly),lit:cut?.kind==='relic' && cut.card.instanceId===relic.instanceId}" data-l12-zone="relic"
                :data-card-instance-id="relic.instanceId" @click="inspect(relic,k)">
                <CardImage :card-id="relic.cardId" :legacy-url="relic.imageUrl" :alt="relic.name" intent="board" eager />
                <strong>{{ relic.name }}{{ extra?' +'+extra:'' }}</strong>
              </button>
              <div class="identity"><img :src="factionLogoUrls[p.faction]" alt=""><b :class="{long:p.master.masterName.length>2}">{{ p.master.masterName }}</b><span>{{ getFactionPresentation(p.faction).label }}</span></div>
            </div>
            <div class="info">
              <DirectorMeter class="master-life" life :value="p.master.hp" :base="p.master.maxHp" />
              <div class="stat" data-l12-zone="morale">士气<b>{{ active }}<i> / {{ p.morale.length }}</i></b></div>
              <div class="counts">
                <button class="stat" data-l12-zone="hand" :aria-pressed="hands[k]" :disabled="!live || clean" @click="toggleHand(k)">手牌<b :key="p.handCount">{{ p.handCount ?? '—' }}</b></button>
                <div class="stat" data-l12-zone="library">牌库<b>{{ p.libraryCount }}</b></div>
                <div class="stat" data-l12-zone="graveyard">墓地<b>{{ p.graveyardCount ?? p.graveyard?.length ?? 0 }}</b></div>
              </div>
            </div>
            <div class="rail">
              <TransitionGroup name="roster" tag="div" class="roster">
                <div v-for="(c,i) in slots" :style="{'--slot':i}" :key="i+':'+(c?.instanceId??'')" class="row" :data-role="duel && c && !c.hidden ? (duel.from===c.instanceId?'attacker':duel.to===c.instanceId?'target':undefined):undefined" @vue:before-unmount="retainDirectorFace" :class="{empty:!c,hot:highlighted(c),changed:!!c}" @click="inspect(c,k)">
                  <span class="pos">{{ i<3?'前':'后' }}<br>{{ i%3+1 }}</span>
                  <div v-if="!c && beat?.lost?.side===k && beat.lost.slot===i" class="fallen">
                    <b>已击破</b><strong>{{ beat.lost.name }}</strong>
                  </div>
                  <template v-else-if="!c"><i>◇</i><small>空位</small></template>
                  <template v-else-if="c.hidden"><img src="/assets/l12/card-back-official-v3.webp" alt="覆盖"><div>覆盖<small>未公开</small></div></template>
                  <template v-else>
                    <CardImage :card-id="c.cardId" :legacy-url="c.imageUrl" :alt="c.name" intent="thumb" />
                    <div class="unit">
                      <div class="unit-name"><strong>{{ c.name }}</strong><small>{{ c.tapped?'休整':'活跃' }}</small></div>
                      <DirectorMeter v-if="c.cardType==='legion'||c.isMasterLegion" :value="c.troops" :base="c.displayBaseTroops??c.baseTroops" />
                    </div>
                  </template>
                </div>
              </TransitionGroup>
              <DirectorRail :reverse="k===1" :player="p"
                :open="hands[k]" :cut="cut?.side===k ? cut : null" @close="toggleHand(k)" @dismiss="nextCut" />
            </div>
          </aside>
          <article>
            <div class="head">
              <div class="score"><img :src="siteBrandIconUrl" alt="十二军团"><div>{{ game.directorTable?.name || (game.tournamentCode?'赛事对局':directorRanked?'天梯排位':'公开对局') }}<small v-if="game.directorTable">第 {{ game.directorTable.round }} 轮 · 第 {{ game.directorTable.table }} 桌</small><small v-else>{{ game.tournamentCode }}</small></div></div>
              <button :class="{omen:!!storm}" class="weather" data-l12-zone="disaster" :disabled="!disaster" @click="inspect(disaster)">
                <img :src="disaster ? disasterRoundUrl(disaster.cardId,disaster.imageUrl) : destructionRoundBackUrl" alt="">
                <div><small>当前天灾</small><b>{{ disaster?.name || '尚未揭示' }}</b></div>
                <div class="gauge"><img src="/assets/l12/disaster-icon-source.png" alt=""><div><small>天灾值</small><b>{{ game.disasterValue }}</b></div></div>
              </button>
              <div class="phase"><small>第 {{ game.round }} 回合</small><b>{{ phase[game.phase] }}</b></div>
            </div>
            <Transition name="forecast">
              <button v-if="storm" :key="storm.sequence" class="storm" @click="nextCut">
                <b>天灾触发</b><span>{{ storm.card.name }}</span>
              </button>
            </Transition>
            <div class="felt-board" data-l12-game-board>
              <ZoneMovementPresentationLayer director v-bind="effects" :players="fieldPlayers" :prompts="[]" :viewer-player-index="game.you" />
              <CardStateTransitionLayer v-bind="effects" :players="fieldPlayers" />
              <PlayerMat v-for="(p,k) in fieldPlayers" :key="p.playerIndex" :player="p" formation-only :side="k===0?'my':'opponent'"
                :round="game.round" :turn-serial="game.turnSerial" :viewer-player-index="game.you"
                :combat-attacker-id="auto ? exchange?.attackerInstanceId : null" :combat-target-id="auto ? exchange?.target.instanceId : null"
                @slot="(_row,_slot,card)=>inspect(card,k)" />
              <div class="seam"><div></div><span v-for="i in 3" :key="i">0{{ i }}</span></div>
              <div class="col">后排</div><div class="col">前排</div><div class="col">前排</div><div class="col">后排</div>
              <Transition name="inspect">
              <div v-if="focus" :key="focus.cardId" class="spot" :class="{pair:focus.opponent}" @vue:before-unmount="retainDirectorFace" :data-origin="origin" @click="focus=null">
                <CardImage :card-id="focus.cardId" :legacy-url="focus.imageUrl" :alt="focus.name" intent="board" eager />
                <div><h2>{{ focus.opponent?'VS':focus.name }}</h2></div>
                <CardImage v-if="focus.opponent" :card-id="focus.opponent.cardId" :legacy-url="focus.opponent.imageUrl" :alt="focus.opponent.name" intent="board" eager/>
              </div>
              </Transition>
              <CombatMotionPresentationLayer v-bind="effects" />
              <AttackConnectionPresentationLayer :pending-defense="combat" :events="events" :match-id="game.matchId"
                :revision="game.revision" :viewer-player-index="game.you" :paused="!!focus" />
              <TroopsDeltaFloats :events="events" :match-id="game.matchId" :paused="!!focus" />
            </div>
            <DirectorSignal :clean="clean" :duel="duel" :message="message" :category="category"
              :side="beat?.side" :tone="beat?.tone ?? (storm?'storm':duel?'attack':undefined)" />
            <div v-if="!clean" class="tools">
              <button class="studio-open" @click="emit('studio')">控制台 C</button>
              <button v-for="(side,i) in ['左','右']" :key="side" :aria-pressed="hands[i]" :disabled="!live"
                :title="'按 '+(i+1)+' 切换手牌'" @click="toggleHand(i)">{{ side }}手牌 {{ i+1 }}</button>
              <button @click="auto = !auto">自动焦点 {{ auto ? '开' : '关' }}</button>
              <button @click="closePanels(); clean = true">净画面 F</button>
              <button @click="emit('exit')">退出导播</button>
            </div>
          </article>
        </div>
      </div>
    </template>
  </div>
</template>
<style scoped src="./DirectorBoard.css"></style>
<style scoped src="./DirectorAtmosphere.css"></style>
