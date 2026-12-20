<script setup lang="ts">
import { ref } from 'vue'
defineProps<{ label: string }>()
const open = ref(false)
</script>
<template>
  <details @toggle="open=($event.target as HTMLDetailsElement).open">
    <summary>{{ label }}</summary>
    <div v-if="open" class="deck-cards"><slot/></div>
  </details>
</template>
<style scoped>
summary{cursor:pointer;color:#99ded5;padding:6px 0}
.deck-cards{display:flex;flex-wrap:wrap;gap:6px;align-items:center;overflow-wrap:anywhere}
.deck-cards :slotted(*){min-width:0;max-width:100%;white-space:normal}
</style>
