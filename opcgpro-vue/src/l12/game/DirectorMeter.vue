<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { audioPreferences } from '../audioPreferences'

const props = defineProps<{ value: number; base: number; life?: boolean }>()
const shown = ref(props.value)
watch([() => props.value, () => audioPreferences.animation], ([to,mode], [,previousMode],onCleanup) => {
  if (mode === 'off' || mode !== previousMode) { shown.value = to; return }
  const from = shown.value
  const start = performance.now()
  const duration = mode === 'fast' ? 145 : 275
  let frame: number
  function step(now: number) {
    const progress = Math.min(1, Math.max(0, (now-start)/duration))
    shown.value = Math.round(from + (to-from)*(1-(1-progress)**3))
    if (progress < 1) frame = requestAnimationFrame(step)
  }
  frame = requestAnimationFrame(step)
  onCleanup(() => cancelAnimationFrame(frame))
})
const fill = computed(() => props.base > 0
  ? Math.max(0, Math.min(1, props.value / props.base))
  : Number(props.value > 0))
// A legion's displayed base is a comparison point. Only master life has a maximum.
const bonus = computed(() => props.life ? 0 : Math.max(0, props.value - Math.max(0, props.base)))
const compact = computed(() => String(props.value).length + String(bonus.value || props.base).length > 12)
const description = computed(() => props.life
  ? `血量 ${props.value}，上限 ${props.base}`
  : `当前兵力 ${props.value}，比较基准 ${props.base}${bonus.value ? '，高出 ' + bonus.value : ''}`)
</script>

<template>
  <span class="meter" :class="{life, weakened:value<base, boosted:value>base}"
    :title="description" :aria-label="description"
    :style="{'--fill':fill,'--extra':bonus ? bonus / value : 0}">
    <em></em><i></i><span v-if="!life" class="extra"></span>
    <span v-if="bonus" class="delta">+{{ compact ? '' : bonus }}</span>
    <span v-if="life" class="label">血量</span>
    <strong :key="value">{{ shown }}<small v-if="base>0 && !bonus && !compact"> / {{ base }}</small></strong>
  </span>
</template>

<style scoped>
/* Match CardTile's neutral, boosted and weakened values and PlayerMat's life badge. */
.meter {
  --tone:#353a39;
  --edge-color:#aeb4b0;
  display:flex;
  align-items:center;
  justify-content:flex-end;
  gap:.3cqw;
  position:relative;
  overflow:hidden;
  isolation:isolate;
  width:100%;
  height:1.74cqw;
  padding:0 .4cqw;
  box-sizing:border-box;
  background:#090b0d;
  border:1px solid color-mix(in srgb,var(--edge-color) 64%,#090b0d);
  border-radius:2px;
  box-shadow:0 1px 0 #000;
  color:#fff;
  font-size:1.23cqw;
  line-height:1;
  white-space:nowrap;
  font-variant-numeric:tabular-nums;
  text-shadow:0 1px 2px #000;
}
.meter.life {
  --tone:#343530;
  --edge-color:#f2f0e6;
  height:2.08cqw;
  justify-content:space-between;
  font-size:1.4cqw;
}
.label { font-size:1.02cqw; font-weight:700; color:#f2f0e6 }
.meter em,.meter i {
  position:absolute;
  inset:0;
  z-index:-1;
  background:var(--tone);
  border-inline-end:2px solid var(--edge-color);
  transform-origin:left;
  transform:scaleX(var(--fill));
  transition:transform var(--slide) ease-out,background-color var(--slide);
}
.meter em { background:var(--primary,#d8b362); transition-delay:calc(var(--slide)*.65) }
.meter strong { font-weight:900; animation:pulse var(--slide) ease-out }
.meter strong small { color:#d1d5d2; font-size:.79em; font-weight:650 }
.meter.weakened { --tone:#681e24; --edge-color:#de7780 }
.meter.boosted { --edge-color:#6fc797 }
.extra {
  position:absolute;
  inset:0;
  z-index:-1;
  transform-origin:right;
  transform:scaleX(var(--extra));
  background:repeating-linear-gradient(115deg,#134b39 0 5px,#195942 5px 8px);
  transition:transform var(--slide) ease-out;
}
.delta {
  margin-inline-end:auto;
  font-size:.87em;
  font-weight:800;
  color:#a3f3bf;
}
@keyframes pulse { from{color:var(--primary-light,#f3d68a)} to{color:#fff} }
</style>
