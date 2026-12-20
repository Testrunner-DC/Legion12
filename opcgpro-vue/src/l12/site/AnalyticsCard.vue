<script setup lang="ts">
import CardImage from '../CardImage.vue'
defineProps<{ id: string; name?: string; url?: string; landscape?: boolean }>()
</script>

<template>
  <span class="analytics-card" :title="name && name!==id ? name+' · '+id : id" :data-card="id">
    <span v-if="id" class="thumb" :class="{wide:landscape}" aria-hidden="true">
      <CardImage :card-id="id" :legacy-url="url" alt="" intent="thumb" fit="contain" native-orientation/>
    </span>
    <span class="caption">{{ name || id }}<small v-if="name && name!==id">{{ id }}</small></span>
  </span>
</template>

<style scoped>
.analytics-card{display:inline-flex;align-items:center;max-width:100%;vertical-align:middle;gap:6px;line-height:1.4;text-align:left}
.analytics-card .thumb{display:block;width:30px;height:42px;flex:none}
.analytics-card .wide,.analytics-card .thumb:has([data-orientation=landscape]){width:48px;height:32px}
.analytics-card .caption{min-width:0;overflow-wrap:anywhere;white-space:normal;color:inherit;font:inherit}
.analytics-card .caption small{display:none}
.analytics-card:has([data-source=placeholder]) .caption small{display:block;color:#9db3c1;font-size:11px}
</style>
