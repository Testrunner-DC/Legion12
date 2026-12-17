<script setup lang="ts">
defineProps<{ name: string }>()
</script>

<template>
  <svg class="site-icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
    <g v-if="name === 'home'">
      <path class="facet" d="M1 11 12 1l11 10-4-1-7-6-7 6z"/>
      <path d="M5 11v8l2 2h10l2-2v-8"/>
      <path class="facet" d="m12 8 1.4 3.8L17 13l-3.6 1.2L12 18l-1.4-3.8L7 13l3.6-1.2z"/>
    </g>
    <g v-else-if="name === 'news'">
      <path d="M4 3h16l-2 4v12l-2 2H4l2-4V7zM9 12h6m-6 4h4"/>
      <path class="facet" d="M8 6h9l-2 3H8z"/>
    </g>
    <g v-else-if="name === 'battle'">
      <path class="facet" d="m2 2 5 1 10 12-2 2L3 7zm20 0-5 1-5 6 2 2 7-4zM8 13l-3 3 2 2 3-4z"/>
      <path d="m13 19 6-6m-2 4 4 4M5 13l6 6m-4-2-4 4"/>
    </g>
    <g v-else-if="name === 'tournament'">
      <path d="M7 3h10v5c0 4-2 6-5 7-3-1-5-3-5-7zM7 5H2l1 4 5 3m9-7h5l-1 4-5 3m-4 3v4"/>
      <path class="facet" d="m12 5 2 3-2 4-2-4zm-4 14h8l2 3H6z"/>
    </g>
    <g v-else-if="name === 'decks'">
      <path d="M8 2h11l2 2v14H10l-2-2zM4 6v13l2 3h11"/>
      <path class="facet" d="m14.5 4 1.4 4.5L19 10l-3.1 1.5-1.4 4.5-1.4-4.5L10 10l3.1-1.5z"/>
    </g>
    <g v-else-if="name === 'friends'">
      <path class="facet" d="m8 3 4 2v3l-4 4-4-4V5zm9 2 3 1.5V9l-3 3-3-3V6.5z"/>
      <path d="M2 20v-3l4-3 2 2 2-2 4 3v3H2zm13-6 2 1 1-1 4 3v3h-5"/>
    </g>
    <g v-else-if="name === 'archive'">
      <path d="M3 5l3-2h14v15H6l-3 2V5zm0 15 3 2h13M7 4v13"/>
      <path class="facet" fill-rule="evenodd" d="m13.5 5 4.5 5.5-4.5 5.5L9 10.5zm0 3L12 10.5l1.5 2.5 1.5-2.5z"/>
    </g>
    <g v-else-if="name === 'rules'">
      <path d="M2 4h4l6 3 6-3h4v14h-4l-6 3-6-3H2zM12 7v14M5 9l4 2m-4 2 4 2m6-4 4-2m-4 6 4-2"/>
    </g>
    <g v-else-if="name === 'ranking'">
      <path d="m2 7 5 4 5-8 5 8 5-4-3 10H5zM6 21h12"/>
      <path class="facet" d="m12 8 2.5 4-2.5 3-2.5-3z"/>
    </g>
    <g v-else-if="name === 'profile'">
      <path d="m12 2 4 2v5l-4 3-4-3V4zM3 20l1-4 4-2 4 5 4-5 4 2 1 4-9 2z"/>
      <path class="facet" d="m12 12 1.5 2.5L12 17l-1.5-2.5z"/>
    </g>
    <g v-else-if="name === 'records'">
      <path d="M3 10a9 9 0 1 1 1 7M2 5l1 6 5-2m4-2v5l4 3"/>
      <path class="facet" d="m12 9 2.5 3-2.5 3-2.5-3z"/>
    </g>
    <g v-else-if="name === 'settings'">
      <path d="m9 2 1 2h4l1-2 4 3-1 2 2 3 2 1v3l-3 1-1 3 1 2-4 2-2-2h-2l-2 2-4-2 1-2-1-3-3-1v-3l2-1 2-3-1-2z"/>
      <path class="facet" fill-rule="evenodd" d="m12 6 5 6-5 6-5-6zm0 3-2.4 3 2.4 3 2.4-3z"/>
    </g>
    <g v-else-if="name === 'updates'">
      <path d="M5 2h10l5 5v13l-2 2H5zM14 2v6h6M8 18h8"/>
      <path class="facet" d="m11 6 1.2 3.8L16 11l-3.8 1.2L11 16l-1.2-3.8L6 11l3.8-1.2z"/>
    </g>
    <g v-else-if="name === 'online'">
      <path d="M3 19v-2l5-4 5 4v2H3zM6 5l2-1 3 1v4l-3 2-3-2V6zm9 5 2-2 3 2v3l-3 2-2-2m1 6h6l-3-3"/>
    </g>
    <g v-else-if="name === 'connection'">
      <path d="M2 9a15 15 0 0 1 20 0M5 12a11 11 0 0 1 14 0M8 15a7 7 0 0 1 8 0"/>
      <path class="facet" d="m12 15 2.6 3-2.6 4-2.6-4z"/>
    </g>
    <g v-else-if="name === 'bug'">
      <path d="M8 7l-2-4m10 4 2-4M5 10l3-3h8l3 3v7l-4 4H9l-4-4zm7-3v14M2 10l3 2m14 0 3-2M2 18l3-2m14 0 3 2"/>
    </g>
  </svg>
</template>

<style scoped>
.site-icon { width:21px;height:21px;fill:none;stroke:currentColor;stroke-width:1.65;stroke-linejoin:bevel;stroke-linecap:square }
.facet { fill:currentColor;stroke:none }
</style>
