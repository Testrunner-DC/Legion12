<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { destructionRoundBackUrl, disasterRoundUrl, masterProfileUrl, siteBrandIconUrl } from '../specialAssets'
import type { GameState } from '../types'

const props = defineProps<{ game: GameState; clean: boolean }>()
// L12PromptsAndSetup.ContinueDisasterPreparation. Never infer private choices from
// event text, prompt candidates, chosen card ids or the shuffled disaster deck.
const step = computed(() => props.game.disasterPreparationStep ?? 0)
const first = computed(() => props.game.firstPlayer === 1 ? 1 : 0)
const order = computed(() => {
  const a = first.value, b = 1 - a
  return [a, b, a, -1, a, b]
})
const stage = computed(() => step.value < 3 ? 'ban' : step.value === 3 ? 'reveal' : 'pick')
const actor = computed(() => order.value[step.value])
const status = (i: number) => i < step.value ? 'locked' : i === step.value ? 'active' : 'waiting'
function ban(i: number) {
  const card = props.game.bannedDisasters?.[i]
  return i < step.value && card?.cardId && !card.hidden ? card : null
}
const publicCard = computed(() => step.value < 3 ? null :
  props.game.revealedDisasters?.find(c => c.cardId && c.cardId !== 'S01-DS10' && !c.hidden))
// Hold the third public ban briefly without delaying any private pick.
const lastBan = ref(false)
watch(step,(now,was,cleanup)=>{
  lastBan.value = was===2 && now===3 && !!ban(2)
  if (!lastBan.value) return
  const timer=window.setTimeout(()=>{lastBan.value=false},1100)
  cleanup(()=>clearTimeout(timer))
})
const showBan = computed(()=>stage.value==='ban' || lastBan.value)
const feature = computed(() => showBan.value ? ban(step.value - 1) : publicCard.value)
const previous = computed(()=>props.game.players[order.value[step.value-1]]?.name)
const teams = computed(() => props.game.players.map((p,i) => ({
  player:p, first:i === first.value, acting:i === actor.value || actor.value === -1,
  bans:i === first.value ? [0,2] : [1],
  pick:status(i === first.value ? 4 : 5),
})))
</script>

<template>
  <section class="director-draft" :class="{full:clean}" :data-stage="stage" :data-step="step" aria-label="天灾禁选">
    <div class="draft-head">
      <div><img :src="siteBrandIconUrl" alt=""><b>{{ game.directorTable?.name || game.tournamentCode || '十二军团' }}</b></div>
      <h2>天灾禁选</h2>
      <div v-if="game.directorTable">第 {{ game.directorTable.round }} 轮　·　第 {{ game.directorTable.table }} 桌</div>
      <div v-else>{{ game.disasterMode === 'season' ? '赛季天灾池' : '全天灾池' }}</div>
    </div>

    <div class="draft-stage">
      <div v-for="({player:p,first:leads,acting,bans,pick},i) in teams" :key="p.playerIndex"
        class="draft-side" :class="{acting,reverse:i===1}" :data-side="i">
        <div class="team">
          <img :src="masterProfileUrl(p.master.masterId,p.master.masterImageUrl)" :alt="p.master.masterName">
          <div><strong>{{ p.name }}</strong><span>{{ p.master.masterName }}</span></div>
          <b>{{ leads?'先攻':'后攻' }}</b>
        </div>

        <div class="section-title">禁用 <b>BAN</b></div>
        <div class="bans">
          <div v-for="turn in bans" :key="turn" class="ban-slot" :data-status="status(turn)">
            <template v-if="ban(turn)">
              <div class="struck"><img :src="disasterRoundUrl(ban(turn)?.cardId,ban(turn)?.imageUrl)" alt=""></div>
              <strong>{{ ban(turn)?.name }}</strong>
            </template>
            <template v-else>
              <i class="hollow"></i><span>{{ turn===step?'禁用中':'待禁用' }}</span>
            </template>
            <b>0{{ turn+1 }}</b>
          </div>
        </div>

        <div class="section-title">选取 <b>PICK</b></div>
        <div class="pick-slot" :data-status="pick">
          <img v-if="pick==='locked'" :src="destructionRoundBackUrl" alt="未公开">
          <i v-else class="hollow"></i>
          <div>
            <strong>{{ pick==='locked'?'已锁定':pick==='active'?'选取中':'待选取' }}</strong>
            <span>{{ pick==='locked'?'尚未公开':leads?'三选一':'二选一' }}</span>
          </div>
          <svg v-if="pick==='locked'" viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true">
            <rect x="4" y="10" width="16" height="12" rx="2"/><path d="M7 10V7a5 5 0 0 1 10 0v3M12 14v4"/>
          </svg>
        </div>
      </div>

      <div class="draft-center" :data-actor="actor">
        <div :key="step" class="decision">
          <span>{{ ['第 1 次禁用','第 2 次禁用','第 3 次禁用',lastBan?'禁用结束':'随机公开天灾','从 3 张中选取 1 张','从 2 张中选取 1 张'][step] }}</span>
          <strong v-if="lastBan">即将公开天灾</strong>
          <strong v-else-if="actor===-1">双方确认中</strong>
          <strong v-else><b>{{ game.players[actor]?.name }}</b>{{ stage==='ban'?'禁用中':'选取中' }}</strong>
        </div>
        <div class="orbit" :class="{banned:showBan && feature}">
          <img :key="feature?.cardId" :src="feature ? disasterRoundUrl(feature.cardId,feature.imageUrl) : destructionRoundBackUrl" alt="">
        </div>
        <div v-if="publicCard && !showBan" class="draft-public">
          <span>公开天灾</span><strong>{{ publicCard.name }}</strong>
        </div>
        <div v-else-if="feature" class="draft-last">
          <span><b>{{ previous }}</b> 已禁用</span><strong>{{ feature.name }}</strong>
        </div>
        <div v-else class="draft-pending">等待首次禁用</div>
        <div class="draft-final">
          <img :src="disasterRoundUrl('S01-DS10')" alt="">
          最终天灾 <b>湮灭</b><span>天灾牌库底</span>
        </div>
      </div>
    </div>

    <ol class="draft-progress" aria-label="禁选顺序">
      <li v-for="(side,i) in order" :key="i" :data-side="side" :data-status="status(i)" :aria-current="step===i?'step':undefined">
        <b>0{{ i+1 }}</b>
        <div><strong>{{ i<3?'禁用':i===3?'公开':'选取' }}</strong><span>{{ side===-1?'双方确认':game.players[side]?.name }}</span></div>
        <i v-if="i<step">✓</i><i v-else-if="i===step">◀</i>
      </li>
    </ol>
  </section>
</template>

<style scoped>
.director-draft{position:absolute;inset:0 0 2.95cqw;z-index:21;display:grid;grid-template-rows:5.4cqw minmax(0,1fr) 6.9cqw;overflow:hidden;color:#faf6eb;background:radial-gradient(ellipse at 50% 45%,#342739 0,transparent 46%),linear-gradient(90deg,#0b2327,#0e1014 33% 67%,#29151b);--fine:1px solid #ddd3bb32;--accent:var(--gold);font-size:1.16cqw}
.director-draft.full{bottom:0}
.director-draft *{box-sizing:border-box;min-width:0}
.director-draft img{display:block;object-fit:cover}
.director-draft :is(strong,span,b){white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
:is([data-side="0"],[data-actor="0"]){--accent:var(--blue);--wash:#1c65685c}
:is([data-side="1"],[data-actor="1"]){--accent:var(--red);--wash:#89304055}
.draft-head{display:grid;grid-template-columns:1fr 27% 1fr;align-items:center;padding:0 1.7cqw;background:#080b0ea8;border-bottom:var(--fine)}
.draft-head>div{display:flex;gap:.8cqw;align-items:center;font-size:1.34cqw;color:#e8e8e3}
.draft-head>div:last-child{justify-content:end;color:#c1bcae;font-size:1.2cqw}
.draft-head img{width:2.9cqw;height:2.9cqw}
.draft-head h2{display:flex;align-items:center;justify-content:center;gap:1.15cqw;margin:0;color:var(--gold);font-size:1.84cqw;letter-spacing:.22cqw}
.draft-head h2:before,.draft-head h2:after{content:"";width:4.7cqw;height:1px;background:linear-gradient(90deg,transparent,#e5c878)}
.draft-head h2:after{transform:scaleX(-1)}
.draft-stage{display:grid;grid-template-columns:27.5cqw 1fr 27.5cqw;padding:1.6cqw 1.9cqw;min-height:0}
.draft-side{grid-row:1;display:grid;grid-template-rows:8.4cqw 3.7cqw minmax(0,1fr) 3.7cqw 8.4cqw}
.reverse{grid-column:3;text-align:right}
.team,.section-title,.ban-slot,.pick-slot{display:flex;align-items:center;gap:1cqw}
.reverse :is(.team,.section-title,.ban-slot,.pick-slot){flex-direction:row-reverse}
.team,.ban-slot,.pick-slot{border:var(--fine);background:#090c10a1;padding:0 1.1cqw}
.team{position:relative;padding:0 1.1cqw 0 0;background:linear-gradient(105deg,var(--wash),#0b0e11);border-top:.19cqw solid var(--accent)}
.reverse .team{padding:0 0 0 1.1cqw;background:linear-gradient(-105deg,var(--wash),#0b0e11)}
.team img{height:100%;aspect-ratio:1}
.team>div,.pick-slot>div{display:grid;flex:1;gap:.35cqw}
.team strong{font-size:2cqw}
.team span,.section-title b{color:var(--accent)}
.team b{flex:none;color:#eee4ce;font-size:1.14cqw}
.acting .team{box-shadow:inset 0 .35cqw 1cqw var(--wash),0 -.15cqw .8cqw var(--wash)}
.section-title{gap:.55cqw;color:#dcd8cd;font-weight:700}
.section-title b{font-size:.95cqw;letter-spacing:.13cqw}
.section-title:after{content:"";flex:1;height:1px;background:#ffffff25}
.bans{display:grid;grid-auto-rows:1fr;gap:.55cqw}
.ban-slot,.pick-slot{position:relative;overflow:hidden;color:#8d979c}
.ban-slot strong,.pick-slot strong{color:#f4efe6;font-size:1.45cqw}
.ban-slot>span,.pick-slot strong{font-weight:700;font-size:1.35cqw}
.ban-slot>b,.pick-slot svg{margin-left:auto;flex:none;color:#938e84}
.reverse :is(.ban-slot>b,.pick-slot svg){margin-left:0;margin-right:auto}
.struck,.hollow,.pick-slot img{width:4.2cqw;aspect-ratio:1;border-radius:50%;position:relative;flex:none}
.struck img{height:100%;width:100%;border-radius:50%;filter:grayscale(.85) brightness(.75)}
.struck:after,.banned:after{position:absolute;content:"";height:.19cqw;width:106%;left:-3%;top:50%;transform:rotate(-45deg);background:#ff8181;box-shadow:0 0 .3cqw #10080b}
.hollow{border:1px dashed #ffffff47;background:#ffffff05}
.pick-slot .hollow,.pick-slot img{width:5.65cqw}
.pick-slot img{filter:grayscale(.65) brightness(.7);border:var(--fine)}
.pick-slot[data-status="locked"] :is(svg,strong){color:var(--gold)}
:is(.pick-slot,.ban-slot)[data-status="active"]{color:var(--accent);background:linear-gradient(105deg,var(--wash),#0b1014);border-color:var(--accent)}
[data-status="active"] .hollow{border-color:currentColor}
[data-status="active"] img{filter:none;border-color:var(--accent)}
.draft-center{grid-area:1/2;display:flex;flex-direction:column;align-items:center;justify-content:space-between;text-align:center}
.decision{display:grid;gap:.4cqw;max-width:92%}
.decision span,.draft-pending{color:#d0c1ad;letter-spacing:.12cqw}
.decision strong{display:flex;align-items:center;justify-content:center;gap:.65cqw;font-size:2.18cqw}
.decision strong b{color:var(--accent)}
.orbit{position:relative;width:17.8cqw;aspect-ratio:1;border-radius:50%;border:.14cqw solid #c3a877;box-shadow:0 0 4cqw #a178bf40,0 0 0 .55cqw #141218,0 0 0 .62cqw #e5c87852}
.orbit:before{content:"";position:absolute;inset:-1.18cqw;border-radius:50%;background:repeating-conic-gradient(#dcbf8499 0 .55deg,transparent .55deg 4deg);mask-image:radial-gradient(closest-side,transparent 96%,#000 96%)}
.orbit img{width:100%;height:100%;border-radius:50%;animation:reveal calc(var(--slide)*1.6) ease-out}
.banned img{filter:saturate(.25) brightness(.77)}
.banned:after{height:.3cqw;width:100%;left:0}
.draft-public,.draft-last,.draft-final{display:flex;align-items:center;gap:.95cqw;max-width:94%}
.draft-public span,.draft-last span{padding:.2cqw .5cqw;background:#34283c;color:#ebcaef;border:1px solid #c595ce66}
.draft-last{flex-direction:column;gap:.25cqw}
.draft-last span{display:flex;align-items:center;gap:.4cqw;max-width:100%;flex-shrink:0}
.draft-last span b{max-width:16cqw}
.draft-last span{background:#29171e;border-color:#fa80806e;color:#ffabab}
.draft-public strong,.draft-last strong{font-size:1.82cqw}
.draft-final{font-size:1.1cqw;color:#b7b2a8}
.draft-final img{width:2.6cqw;height:2.6cqw;border-radius:50%;border:var(--fine)}
.draft-final b{color:var(--gold);font-size:1.34cqw}
.draft-final span{padding-left:.95cqw;border-left:var(--fine)}
.draft-progress{list-style:none;display:grid;grid-template-columns:repeat(6,1fr);gap:.42cqw;margin:0;padding:0 1.9cqw 1.05cqw}
.draft-progress li{display:flex;align-items:center;gap:1cqw;padding:0 1.1cqw;color:#929798;background:#07090ba6;border-top:.14cqw solid #ffffff28}
.draft-progress li>b{flex:none;font-size:1.85cqw;font-weight:500}
.draft-progress li>div{display:grid;flex:1;gap:.14cqw}
.draft-progress span{font-size:1.02cqw}
.draft-progress i{font-style:normal;color:var(--accent)}
.draft-progress li[data-status="locked"]{border-color:var(--accent)}
.draft-progress li[data-status="active"]{background:var(--wash,#493925);color:#fff9ec;border-color:var(--accent)}
.draft-progress li[data-status="active"] b{color:var(--accent)}
.director[data-motion="standard"] .orbit:before{animation:spin 64s linear infinite}
.director[data-motion="standard"] .draft-side [data-status="active"]:after{content:"";position:absolute;inset:0;pointer-events:none;background:linear-gradient(105deg,transparent 38%,#fff1 50%,transparent 62%);animation:sweep 4s ease-in-out infinite}
@keyframes spin{to{transform:rotate(360deg)}}
@keyframes reveal{from{transform:perspective(42cqw) rotateY(86deg);opacity:.1}}
@keyframes sweep{0%,24%{transform:translateX(-100%)}80%,100%{transform:translateX(100%)}}
</style>
