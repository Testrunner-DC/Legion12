<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import CardImage from '../CardImage.vue'
import { playL12OsirisVictorySound } from './useL12ActionAudio'
import { landscapeTeleportTarget } from '../mobileViewport'

const emit = defineEmits<{ complete: [] }>()
const stage = ref(0)
const jarIds = ['S01-0216', 'S01-0217', 'S01-0218', 'S01-0219', 'S01-0220']
const timers: Array<ReturnType<typeof setTimeout>> = []
// 胜利序列原本固定 7 s 且不可跳过（台账 EFF-12）。这里补三件事：
// 关掉动画时不再空等、可按「跳过」或 Esc 立即收束、卸载时统一清理。
const completed = ref(false)
function finish() {
  if (completed.value) return
  completed.value = true
  timers.forEach(timer => clearTimeout(timer))
  timers.length = 0
  emit('complete')
}
function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') finish()
}

onMounted(() => {
  // 关掉战斗动画的玩家不该为一个看不见的演出等 7 秒。
  if (document.documentElement.dataset.l12Animation === 'off') { finish(); return }
  playL12OsirisVictorySound()
  jarIds.forEach((_, index) => timers.push(setTimeout(() => { stage.value = index + 1 }, 650 + index * 700)))
  timers.push(setTimeout(() => { stage.value = 6 }, 4700))
  timers.push(setTimeout(() => { stage.value = 7 }, 5650))
  timers.push(setTimeout(finish, 7000))
  window.addEventListener('keydown', onKeydown)
})
onBeforeUnmount(() => {
  timers.forEach(timer => clearTimeout(timer))
  window.removeEventListener('keydown', onKeydown)
})
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <div class="osiris-victory-sequence" data-ui-contract="osiris-special-victory-sequence" role="status"
      aria-label="复苏的奥西里斯特殊胜利动画">
      <div class="osiris-void" aria-hidden="true" />
      <div class="canopic-pentagram">
        <svg class="pentagram-lines" viewBox="0 0 100 100" aria-hidden="true">
          <circle cx="50" cy="50" r="42.4" />
          <circle cx="50" cy="50" r="46" stroke-dasharray=".24 1.366" />
          <polyline points="50,92 20,18 92,56 8,56 80,18 50,92" pathLength="100" />
        </svg>
        <span v-for="(cardId, index) in jarIds" :key="cardId" class="canopic-vessel"
          :class="[`vessel-${index + 1}`, { visible: stage >= index + 1 }]">
          <CardImage :card-id="cardId" alt="卡诺匹斯圣物" intent="board" eager />
        </span>
      </div>
      <div class="osiris-card" :class="{ visible: stage >= 6 }">
        <CardImage card-id="S01-02M2" alt="复苏的奥西里斯" intent="detail" eager />
        <strong>复苏的奥西里斯</strong>
      </div>
      <div class="osiris-flash" :class="{ active: stage >= 7 }" />
      <button type="button" class="osiris-skip" data-ui-contract="osiris-victory-skip" @click="finish">跳过</button>
    </div>
  </Teleport>
</template>

<style scoped>
.osiris-victory-sequence {
  position:fixed;z-index:var(--l12-battle-victory-layer,5050);inset:0;overflow:hidden;
  display:grid;place-items:center;pointer-events:all;container-type:size;
  background:radial-gradient(ellipse at center,#624820f0 0,#182221fa 49%,#060e13 85%);
}
/* Size from the actual portal, including when the mobile canvas is rotated. */
.osiris-void,.canopic-pentagram,.osiris-card {
  --seal:min(88vw,80vh,660px);
  position:absolute;left:50%;top:50%;transform:translate(-50%,-50%);
}
@supports (width:1cqw) {
  .osiris-void,.canopic-pentagram,.osiris-card { --seal:min(88cqw,80cqh,660px) }
}
.osiris-void {
  width:calc(var(--seal) * 1.32);aspect-ratio:1;border-radius:50%;
  background:repeating-conic-gradient(#fbd88318 0deg .18deg,transparent .22deg 6deg);
  mask-image:radial-gradient(circle,#0000 50%,#000 51%,#0000 68%);
  animation:osiris-void-turn 38s linear infinite;
}
.canopic-pentagram { width:var(--seal);aspect-ratio:1 }
.pentagram-lines { position:absolute;inset:0;width:100%;height:100%;overflow:visible;fill:none }
.pentagram-lines circle { stroke:#e7c47f88;stroke-width:.23 }
.pentagram-lines polyline {
  stroke:#efcc83;stroke-width:.45;stroke-linecap:round;stroke-linejoin:round;
  filter:drop-shadow(0 0 1px #d7983e);stroke-dasharray:100;stroke-dashoffset:100;
  animation:osiris-lines 4.4s .35s ease-in-out forwards;
}
.canopic-vessel {
  position:absolute;width:16%;aspect-ratio:5/7;opacity:0;
  transform:translate(-50%,-50%) scale(.78);
  filter:drop-shadow(0 5px 6px #0009) drop-shadow(0 0 4px #f4d27866);
  transition:opacity .3s ease,transform .58s cubic-bezier(.22,.88,.32,1);
}
.vessel-1{left:50%;top:92%}.vessel-2{left:20%;top:18%}
.vessel-3{left:92%;top:56%}.vessel-4{left:8%;top:56%}.vessel-5{left:80%;top:18%}
.osiris-card {
  width:calc(var(--seal) * .26);aspect-ratio:5/7;opacity:0;
  transform:translate(-50%,-46%) scale(.75);
  transition:opacity .55s ease,transform .85s cubic-bezier(.18,.9,.28,1);
  filter:drop-shadow(0 8px 12px #0009) drop-shadow(0 0 9px #ffd47888);
}
.canopic-vessel.visible,.osiris-card.visible { opacity:1;transform:translate(-50%,-50%) scale(1) }
.canopic-vessel :deep(.l12-card-image),.osiris-card :deep(.l12-card-image) { width:100%;height:100% }
.osiris-card strong {
  position:absolute;left:50%;top:103%;transform:translateX(-50%);
  color:#fff1bf;font:800 clamp(13px,calc(var(--seal) * .032),20px)/1.3 var(--l12-font-sans,system-ui);
  letter-spacing:.1em;text-shadow:0 1px 4px #000;white-space:nowrap;
}
.osiris-flash {
  position:absolute;inset:0;opacity:0;pointer-events:none;
  background:radial-gradient(circle,transparent 12%,#fadc883d 22%,transparent 49%);
}
.osiris-flash.active { animation:osiris-flash 1.25s ease-out }
@keyframes osiris-lines { to { stroke-dashoffset:0 } }
@keyframes osiris-void-turn { to { transform:translate(-50%,-50%) rotate(360deg) } }
@keyframes osiris-flash { 0%,100% { opacity:0 } 25% { opacity:1 } }
.osiris-skip {
  position:absolute;right:max(12px,env(safe-area-inset-right));bottom:max(10px,env(safe-area-inset-bottom));
  box-sizing:border-box;min-width:80px;min-height:44px;padding:6px 14px;cursor:pointer;z-index:2;
  background:#0b171ce8;border:0;border-bottom:1px solid #dcb56c;color:#f4d894;
  font-size:var(--l12-board-copy,13px);font-weight:800;letter-spacing:.06em;
}
.osiris-skip:hover { background:#223036;color:#fff }
.osiris-skip:focus-visible { outline:2px solid #e0b85a;outline-offset:2px }
:global(html[data-l12-animation="off"] .osiris-void),
:global(html[data-l12-animation="off"] .pentagram-lines polyline),
:global(html[data-l12-animation="off"] .osiris-flash.active) { animation:none }
:global(html[data-l12-animation="off"] .canopic-vessel),
:global(html[data-l12-animation="off"] .osiris-card) { transition:none }
</style>
