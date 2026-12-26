<script setup lang="ts">
defineProps<{ source:string; constraint:string; payment:string; folded:boolean; cancelLabel:string; busy:boolean; mobile:boolean }>()
const emit = defineEmits<{ choose:[id: 'mode:none'|'skip']; fold:[]; restore:[] }>()
</script>

<template>
  <aside class="no-target" :class="{ compact:mobile, folded }" aria-label="没有可选军团">
    <button v-if="folded" class="resume" @click="emit('restore')">继续结算</button>
    <template v-else>
      <header><b>{{ source }}</b><button type="button" aria-label="最小化" @click="emit('fold')">−</button></header>
      <div role="status"><strong>没有可选军团</strong><p v-if="constraint">{{ constraint }}</p></div>
      <div class="actions">
        <button v-if="cancelLabel" :disabled="busy" @click="emit('choose','skip')">{{ cancelLabel }}</button>
        <button class="continue" :disabled="busy" @click="emit('choose','mode:none')">继续<span v-if="payment">{{ payment }}</span></button>
      </div>
    </template>
  </aside>
</template>

<style scoped>
.no-target {position:absolute;inset:auto 0 0;z-index:5;background:linear-gradient(140deg,#2c2618,#101718 75%);border:1px solid #ceaa68;border-top:3px solid #ebcf8e;color:#f8f6ee;padding:.65em;box-sizing:border-box;font-size:var(--l12-board-copy,16px);line-height:1.35}
header,.actions {display:flex;gap:5px;align-items:center;justify-content:space-between}
header b{color:#eccd8b;overflow-wrap:anywhere}
button{font:inherit;font-weight:700;color:inherit;background:#171e21;border:1px solid #6e8180;min-height:42px;cursor:pointer}
button:focus-visible,button:hover {outline:2px solid #f0d7a2;outline-offset:1px}
button:disabled {opacity:.52;cursor:default}
.continue span{display:block;font-size:.94em}
header button{width:36px;min-height:34px;flex:none;line-height:1}
strong{display:block;font-size:1.14em;margin:.35em 0}
p{color:#bccac8;margin:0;font-size:.94em}
.actions{margin-top:.6em}
.actions button,.resume{flex:1;min-width:0;padding:0 .12em}
.actions button {font-size:.9em}
.actions button:first-child:not(.continue){flex-grow:1.55}
.continue {background:linear-gradient(#97e5df,#64c7c6);color:#0c292c;border-color:#a6ece7}
.no-target.compact{position:relative;inset:auto;align-self:stretch;font-size:13px;padding:5px 6px;width:100%;max-height:100%;overflow:auto;flex:none}
.compact .actions{flex-wrap:wrap;margin-top:4px}
.compact .actions button{flex-basis:70px;min-height:34px;font-size:12px}
.compact strong{font-size:14px;margin:3px 0}
.compact p{font-size:12px}
.no-target.folded {padding:0}
.resume{width:100%}
</style>
