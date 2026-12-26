<script setup lang="ts">
import { useDirectorAccess } from '../directorAccess'

defineProps<{ variant: boolean }>()
const { wide } = useDirectorAccess()
</script>

<template>
  <section v-if="variant && !wide" class="variant-width-note" role="status">
    变体对战需要桌面宽屏，窗口至少 1280 × 720，宽高比至少 16∶10。放大窗口或换用更大的屏幕后可继续操作。
  </section>
  <slot v-else />
</template>

<style scoped>
.variant-width-note{position:fixed;inset:0;display:grid;place-items:center;padding:28px;background:#0d171c;color:#f4d388;text-align:center}
</style>
