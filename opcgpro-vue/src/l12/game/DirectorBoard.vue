<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { Card, GameState, Phase, PlayerView } from '../types'
import { useDirectorAccess } from '../directorAccess'
import { masterProfileUrl, disasterRoundUrl, destructionRoundBackUrl, factionLogoUrls } from '../specialAssets'
import { getFactionPresentation } from '../factionPresentation'
import { canopicRelicPresentation } from './canopicRelicPresentation'
import { createPresentationSequenceCoordinator } from './presentationSequenceCoordinator'
import PlayerMat from './PlayerMat.vue'
import CardImage from '../CardImage.vue'
import AttackConnectionPresentationLayer from './AttackConnectionPresentationLayer.vue'
import CombatMotionPresentationLayer from './CombatMotionPresentationLayer.vue'
import ZoneMovementPresentationLayer from './ZoneMovementPresentationLayer.vue'
import CardStateTransitionLayer from './CardStateTransitionLayer.vue'
import TroopsDeltaFloats from './TroopsDeltaFloats.vue'

const props = defineProps<{ game: GameState; online: boolean }>()
const emit = defineEmits<{ exit: [] }>()
const { wide } = useDirectorAccess()
const clean = ref(false)
const auto = ref(true)
type Detail = Pick<Card, 'cardId' | 'name' | 'imageUrl' | 'effectText'>
const focus = ref<Detail | null>(null)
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
  if (combat.value) return g.players[combat.value.attackerPlayer]?.name + '　进攻　' + combat.value.attackValue
  return events.value.at(-1)?.text || phase[g.phase]
})
const panels = computed(() => props.game.players.map(player => {
  const { primary, retained } = canopicRelicPresentation(player)
  const relic = primary ?? retained.at(-1)
  const slots = Array.from({ length: 6 }, (_, i) => player.field[Math.floor(i / 3)]?.[i % 3])
  return { player, slots, relic, extra: retained.length - Number(!primary && !!relic),
    active: player.morale.filter(x => !x.tapped).length + (player.temporaryMorale ?? 0) }
}))
function inspect(card?: Detail | null) {
  if (!card?.cardId || ('hidden' in card && card.hidden)) return
  focus.value = focus.value?.cardId === card.cardId ? null : card
}
function master(player: PlayerView) {
  const m = player.master
  inspect({ cardId: m.masterId, name: m.masterName, imageUrl: m.masterImageUrl, effectText: m.effectText })
}
function highlighted(card?: Card | null) {
  return !!(auto.value && card && !card.hidden && (combat.value?.attackerInstanceId === card.instanceId
    || combat.value?.target.instanceId === card.instanceId))
}
function key(event: KeyboardEvent) {
  if (event.repeat || event.metaKey || event.ctrlKey || event.altKey || event.isComposing) return
  if (event.key === 'Escape') { if (focus.value) focus.value = null; else clean.value = false }
  else if (event.key.toLowerCase() === 'f') clean.value = !clean.value
  else if (event.code === 'Space' && !(event.target instanceof HTMLButtonElement)) auto.value = !auto.value
  else return
  event.preventDefault()
}
watch([wide, () => props.online], ([allowed, online]) => {
  if (!allowed || !online) { focus.value = null; sequence.reset() }
  if (!allowed && online) emit('exit')
}, { immediate: true })
watch(() => props.game.phase, value => { if (value === 'GameOver') focus.value = null })
onMounted(() => window.addEventListener('keydown', key))
onBeforeUnmount(() => { window.removeEventListener('keydown', key); sequence.reset() })
</script>
<template>
  <div class="director" :class="{ clean }">
    <div v-if="!wide || !online" role="status">{{ wide ? '等待恢复连接' : '导播仅支持桌面宽屏' }}</div>
    <template v-else>
      <div v-if="!clean" class="tools">
        <b>赛事导播</b>
        <button @click="auto = !auto">自动焦点 {{ auto ? '开' : '关' }}</button>
        <button @click="clean = true">净画面 F</button>
        <button @click="emit('exit')">退出导播</button>
      </div>
      <div class="canvas" data-l12-game-stage>
        <div id="desk">
          <aside v-for="({ player:p, slots, relic, extra, active }, k) in panels" :key="p.playerIndex"
            :class="{r:k===1}" :data-player-index="p.playerIndex">
            <header><b>{{ p.name }}</b><small>{{ game.firstPlayer===p.playerIndex?'先手':'后手' }}{{ game.activePlayer===p.playerIndex?' · 当前回合':'' }}</small></header>
            <div class="hero" :class="{ solo: !relic }">
              <button class="portrait" data-l12-zone="master" :data-card-instance-id="'master-'+p.playerIndex"
                :class="{ targeted: auto && combat?.target.type==='master' && combat.attackerPlayer!==p.playerIndex }" @click="master(p)">
                <img :src="masterProfileUrl(p.master.masterId,p.master.masterImageUrl)" :alt="p.master.masterName" @error.once="($event.target as HTMLImageElement).src=p.master.masterImageUrl || '/favicon.png'">
              </button>
              <button v-if="relic && !relic.hidden" class="relic" data-l12-zone="relic"
                :data-card-instance-id="relic.instanceId" @click="inspect(relic)">
                <CardImage :card-id="relic.cardId" :legacy-url="relic.imageUrl" :alt="relic.name" intent="board" eager />
                <strong>{{ relic.name }}{{ extra?' +'+extra:'' }}</strong>
              </button>
              <div class="identity"><img :src="factionLogoUrls[p.faction]" alt=""><b :class="{long:p.master.masterName.length>2}">{{ p.master.masterName }}</b><span>{{ getFactionPresentation(p.faction).label }}</span></div>
            </div>
            <div class="info">
              <div class="stat">血量<b>{{ p.master.hp }}<i> / {{ p.master.maxHp }}</i></b></div>
              <div class="stat" data-l12-zone="morale">士气<b>{{ active }}<i> / {{ p.morale.length }}</i></b></div>
              <div class="counts">
                <div class="stat" data-l12-zone="hand">手牌<b>{{ p.handCount ?? '—' }}</b></div>
                <div class="stat" data-l12-zone="library">牌库<b>{{ p.libraryCount }}</b></div>
                <div class="stat" data-l12-zone="graveyard">墓地<b>{{ p.graveyardCount ?? p.graveyard?.length ?? 0 }}</b></div>
              </div>
            </div>
            <div>
              <div v-for="(c,i) in slots" :key="i" class="row" :class="{empty:!c,hot:highlighted(c)}" @click="inspect(c)">
                <span class="pos">{{ i<3?'前':'后' }}<br>{{ i%3+1 }}</span>
                <template v-if="!c"><i>◇</i><small>空位</small></template>
                <template v-else-if="c.hidden"><img src="/assets/l12/card-back-official-v3.webp" alt="覆盖"><div>覆盖<small>未公开</small></div></template>
                <template v-else>
                  <CardImage :card-id="c.cardId" :legacy-url="c.imageUrl" :alt="c.name" intent="thumb" />
                  <div>{{ c.name }}<small>{{ c.tapped?'休整':'活跃' }}</small></div>
                  <b v-if="c.cardType==='legion'||c.isMasterLegion" :class="{plus:c.troops>(c.displayBaseTroops??c.baseTroops)}">{{ c.troops }}</b>
                </template>
              </div>
            </div>
          </aside>
          <article>
            <div class="head">
              <div class="score"><img src="/brand/l12-mark-color.png" alt="十二军团"><div>{{ game.directorTable?.name || (game.tournamentCode?'赛事对局':'公开对局') }}<small v-if="game.directorTable">第 {{ game.directorTable.round }} 轮 · 第 {{ game.directorTable.table }} 桌</small><small v-else>{{ game.tournamentCode }}</small></div></div>
              <button class="weather" data-l12-zone="disaster" :disabled="!disaster" @click="inspect(disaster)">
                <img :src="disaster ? disasterRoundUrl(disaster.cardId,disaster.imageUrl) : destructionRoundBackUrl" alt="">
                <div><small>当前天灾</small><b>{{ disaster?.name || '尚未揭示' }}</b></div>
                <div class="gauge"><img src="/assets/l12/disaster-icon-source.png" alt=""><div><small>天灾值</small><b>{{ game.disasterValue }}</b></div></div>
              </button>
              <div class="phase"><small>第 {{ game.round }} 回合</small><b>{{ phase[game.phase] }}</b></div>
            </div>
            <div class="felt-board" data-l12-game-board>
              <PlayerMat v-for="(p,k) in game.players" :key="p.playerIndex" :player="p" formation-only :side="k===0?'my':'opponent'"
                :round="game.round" :turn-serial="game.turnSerial" :viewer-player-index="game.you"
                :combat-attacker-id="auto ? combat?.attackerInstanceId : null" :combat-target-id="auto ? combat?.target.instanceId : null"
                @slot="(_row,_slot,card)=>inspect(card)" />
              <div class="seam"><div></div><span v-for="i in 3" :key="i">0{{ i }}</span></div>
              <div class="col">后排</div><div class="col">前排</div><div class="col">前排</div><div class="col">后排</div>
              <div v-if="focus" class="spot" @click="focus=null">
                <CardImage :card-id="focus.cardId" :legacy-url="focus.imageUrl" :alt="focus.name" intent="board" eager />
                <div><h2>{{ focus.name }}</h2><p>{{ focus.effectText }}</p></div>
              </div>
              <ZoneMovementPresentationLayer v-bind="effects" :players="game.players" :prompts="[]" :viewer-player-index="game.you" />
              <CardStateTransitionLayer v-bind="effects" :players="game.players" />
              <CombatMotionPresentationLayer v-bind="effects" />
              <AttackConnectionPresentationLayer :pending-defense="combat" :events="events" :match-id="game.matchId"
                :revision="game.revision" :viewer-player-index="game.you" :paused="!!focus" />
              <TroopsDeltaFloats :events="events" :match-id="game.matchId" :paused="!!focus" />
            </div>
            <div class="log" data-l12-zone="resolving"><span>{{ game.phase==='GameOver'?'赛果':combat?'进攻':'对局记录' }}</span><div>{{ message }}</div></div>
          </article>
        </div>
      </div>
    </template>
  </div>
</template>
<style scoped src="./DirectorBoard.css"></style>
