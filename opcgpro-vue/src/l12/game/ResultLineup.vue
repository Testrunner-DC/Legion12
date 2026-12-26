<script setup lang="ts">
import { computed } from 'vue'
import { sideOf } from '../variantAccess'
import type { GameState } from '../types'
import CardImage from '../CardImage.vue'

const props = defineProps<{ game: GameState }>()
const teams = computed(() => {
  const { game } = props
  const own = sideOf(game, game.you)
  return [own, 1 - own].map(side => {
    const players = game.players.filter(p => sideOf(game, p.playerIndex) === side)
    const god = game.variant?.variantId === 'deity' && side === 0
    const leader = players[0]
    const role = game.variant?.variantId === 'deity' ? (god ? '主神' : '挑战者') : '阵容'
    return {
      side, title: (side === own ? '我方' : '对方') + role,
      armor: god && leader ? game.variant?.armor?.[leader.playerIndex]?.length : undefined,
      members: players.sort((a, b) => Number(b.playerIndex === game.you) - Number(a.playerIndex === game.you))
        .map((p, i) => ({
          seat: p.playerIndex, name: p.name, master: p.master,
          label: p.playerIndex === game.you ? '本人' : side === own ? '队友'
            : players.length > 1 ? '对手 ' + (i + 1) : '对手',
        })),
    }
  })
})
</script>

<template>
  <div class="lineup" aria-label="双方阵容">
    <section v-for="(team, index) in teams" :key="team.side" class="report-squad"
      :class="{ away: index === 1, single: team.members.length === 1 }">
      <div class="report-tableau" aria-hidden="true">
        <div v-for="member in team.members" :key="member.seat" class="roster-card">
          <CardImage :card-id="member.master.masterId" :legacy-url="member.master.masterImageUrl"
            :alt="member.master.masterName" intent="detail" eager />
        </div>
      </div>
      <div class="roster-label">
        <b>{{ team.title }}</b><span v-if="team.armor != null">城甲 {{ team.armor }}</span>
      </div>
      <div class="nameset">
        <div v-for="member in team.members" :key="member.seat" class="report-member" :data-seat="member.seat">
          <div><span>{{ member.label }}</span><b>{{ member.master.masterName }}</b></div>
          <strong dir="auto" tabindex="0" :title="member.name">{{ member.name }}</strong>
        </div>
      </div>
    </section>
    <i class="report-vs" aria-hidden="true">VS</i>
  </div>
</template>

<style scoped>
.lineup {
  position:absolute; inset:5% 2.5% 5% 45%; container-type:size;
  display:grid; grid-template-columns:45% 45%; justify-content:space-between;
}
.report-squad {
  --accent:var(--cyan); align-self:center; min-width:0; text-align:center;
  display:grid; grid-template-rows:min(41cqw, 58cqh) auto auto; gap:min(1.6cqh,1.6cqw);
  translate:0 5cqh; text-shadow:0 1px 5px #040b15;
}
.away { --accent:var(--coral); translate:0 -5cqh }
.report-tableau { position:relative; isolation:isolate; min-height:0 }
.roster-card {
  position:absolute; height:82%; aspect-ratio:5/7; top:16%; right:46%; z-index:1;
  rotate:-7deg; filter:drop-shadow(0 12px 12px #030714af);
}
.roster-card+.roster-card { top:0; left:42%; right:auto; rotate:9deg; z-index:0 }
.away .roster-card:first-child { top:0; z-index:0; rotate:-9deg }
.away .roster-card+.roster-card { top:17%; z-index:1; rotate:7deg }
.single .report-tableau .roster-card { inset:0 auto auto 50%; translate:-50% 0; height:96%; rotate:-4deg }
.single.away .report-tableau .roster-card { rotate:5deg }
.roster-card :deep(.l12-card-image) { display:block; width:100%; height:100%; border-radius:5% / 4%; overflow:hidden }
.report-vs { position:absolute; top:43%; left:50%; translate:-50% -50%; color:#f7d697; font-size:min(4cqw,5cqh); font-weight:800; font-style:italic }
.roster-label,.report-member>div { display:flex; justify-content:center; gap:.5em; align-items:center }
.roster-label { color:var(--accent); font-size:clamp(12px,2.3cqw,23px); letter-spacing:.08em }
.roster-label:before,.roster-label:after { content:''; height:1px; background:linear-gradient(90deg,transparent,currentColor); flex:1; opacity:.6 }
.roster-label:after { transform:rotate(180deg) }
.roster-label span { color:#edd395; font-size:.92em }
.nameset { display:flex; min-width:0 }
.report-member { flex:1; min-width:0; padding:0 3px; line-height:1.45 }
.report-member+.report-member { border-left:1px solid #dec48961 }
.report-member>div { font-size:clamp(11px,1.9cqw,19px); flex-wrap:wrap; row-gap:0 }
.report-member span { color:var(--accent) }
.report-member strong { display:block; padding:1px 0; font-size:clamp(13px,2.65cqw,26px); text-overflow:ellipsis; white-space:nowrap; overflow:hidden; color:#fff8e8 }
.report-member strong:is(:focus,:hover) { overflow:auto; text-overflow:clip; scrollbar-width:thin }
@container (max-width:550px) {
  .report-member>div { flex-direction:column }
  .report-squad { grid-template-rows:min(37cqw,45cqh) auto auto; gap:1cqh }
  .roster-card { height:min(82%,30cqw) }
}
@container (min-aspect-ratio:1.5) {
  .report-squad { grid-template-rows:53cqh auto auto }
  .roster-card { right:48% }
  .roster-card+.roster-card { left:41% }
}
@container (max-aspect-ratio:6/5) {
  .lineup { inset:19% 4% auto; height:32% }
}
@container (max-height:220px) {
  .report-squad { translate:0; grid-template-rows:min(35cqw,50cqh) auto auto; gap:2px }
  .report-member { line-height:1.2 }
  .report-member>div { font-size:10px }
  .report-member strong { font-size:12px }
  .report-vs { top:32% }
}
</style>
