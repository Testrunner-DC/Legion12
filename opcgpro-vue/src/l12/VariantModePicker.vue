<template>
  <section class="variant-picker" aria-label="变体模式">
    <div class="modes" role="group" aria-label="选择变体模式">
      <button
        v-for="m in modes"
        :key="m.value"
        type="button"
        class="mode"
        :class="{ selected: modelValue === m.value }"
        :aria-pressed="modelValue === m.value"
        :disabled="isBlocked(m)"
        :title="titleOf(m)"
        @click="select(m)"
      >
        {{ m.label }}
      </button>
    </div>
    <p v-if="!wide" class="hint" role="status">变体对战需要宽屏，请横屏或换用更大的屏幕。</p>
    <p v-if="activeRule" class="rule">{{ activeRule }}</p>
  </section>
</template>

<script setup lang="ts">
import { computed } from 'vue'

type ModeValue = 'standard' | 'fury' | 'doubleDragon' | 'deity'

interface ModeOption {
  value: ModeValue
  label: string
  required: number
  rule?: string
}

const props = defineProps<{
  modelValue: ModeValue
  wide: boolean
  occupied?: number
  disabled?: boolean
}>()

const emit = defineEmits<{ (e: 'update:modelValue', value: ModeValue): void }>()

const modes: ModeOption[] = [
  { value: 'standard', label: '标准1v1', required: 2 },
  { value: 'fury', label: '狂暴1v1', required: 2, rule: '各加入本阵营的主城，开局额外获得 2 张活跃士气，城甲可逐点承伤。' },
  { value: 'doubleDragon', label: '双头龙2v2', required: 4, rule: '每队共享战场和至多 16 点血量，同名通用卡合计最多 3 张。' },
  { value: 'deity', label: '主神1v2', required: 3, rule: '主神按狂暴规则先攻。挑战者各减 1 张士气上限，另有 1 张共用士气。' },
]

const activeRule = computed(() => modes.find((m) => m.value === props.modelValue)?.rule ?? '')

function isBlocked(m: ModeOption) {
  if (props.disabled) return true
  if (!props.wide && m.value !== 'standard') return true
  return props.occupied !== undefined && props.occupied > m.required
}

function titleOf(m: ModeOption) {
  if (props.disabled) return '当前不可切换变体'
  const reasons: string[] = []
  if (!props.wide && m.value !== 'standard') reasons.push('变体对战需要宽屏，请横屏或换用更大的屏幕。')
  if (props.occupied !== undefined && props.occupied > m.required) {
    reasons.push(`当前人数过多，最多${m.required}人，当前${props.occupied}人`)
  }
  return reasons.join('；') || undefined
}

function select(m: ModeOption) {
  if (isBlocked(m) || m.value === props.modelValue) return
  emit('update:modelValue', m.value)
}
</script>

<style scoped>
.variant-picker { box-sizing: border-box; width: 100%; max-width: 100%; padding: 10px; background: #0c2424; border: 1px solid #b9964e; border-radius: 4px; color: #e6f0ea; font-size: 13px; }
.modes { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; }
.mode { min-width: 0; padding: 8px 6px; border: 1px solid #b9964e; border-radius: 0; background: #123332; color: #f0dfb8; font: inherit; line-height: 1.3; overflow-wrap: anywhere; cursor: pointer; transition: background-color .15s, border-color .15s, color .15s; }
.mode:hover:not(:disabled):not(.selected) { background: #1a4542; border-color: #e4c477; }
.mode:focus-visible { outline: 2px solid #f2d27e; outline-offset: 2px; }
.mode.selected { background: #c9a45c; border-color: #f0d18a; color: #102220; font-weight: 700; }
.mode:disabled { opacity: .45; cursor: not-allowed; }
.hint, .rule { margin: 8px 0 0; line-height: 1.5; overflow-wrap: anywhere; }
.hint { color: #ffd58a; }
.rule { color: #b9d6cf; }
@media (max-width: 560px) {
  .variant-picker { padding: 8px; }
  .modes { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px; }
  .mode { padding: 7px 4px; }
}
@media (prefers-reduced-motion: reduce) { .mode { transition: none; } }
</style>
