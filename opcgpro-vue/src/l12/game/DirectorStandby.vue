<script setup lang="ts">
import { siteBrandIconUrl } from '../specialAssets'
defineProps<{label:string}>()
</script>
<template>
  <section class="standby">
    <div class="crest"><img :src="siteBrandIconUrl" alt=""></div>
    <strong>十二军团</strong>
    <span>{{ label }}</span>
  </section>
</template>
<style scoped>
.standby{display:grid;justify-items:center;align-content:center;position:relative;height:100%;overflow:hidden;container-type:inline-size;
  background:radial-gradient(ellipse at 0% 25%,#17525573,transparent 62%),radial-gradient(ellipse at 100% 85%,#77363a66,transparent 62%),#080e12}
.standby::before{content:"";position:absolute;inset:-40%;background:repeating-linear-gradient(115deg,#faf2da07 0 1px,transparent 1px 16px);animation:drift 18s linear infinite alternate}
.crest{position:relative;display:grid;place-items:center;width:15cqw;aspect-ratio:1;margin-bottom:2.8cqw}
.crest::before,.crest::after{content:"";position:absolute;inset:0;border:1px solid #d5b6746b;border-radius:50%}
.crest::after{inset:4%;border-color:#e1c992 transparent;animation:rotate 16s linear infinite}
img{width:62%;filter:drop-shadow(0 0 2.2cqw #deb26661)}
strong{font-size:3.5cqw;letter-spacing:.22em;padding-left:.22em;color:#f7edd8}
span{display:flex;align-items:center;gap:1.1cqw;color:#e7cb8b;font-weight:600;font-size:1.5cqw;letter-spacing:.12em;margin-top:1cqw;max-width:80%;text-align:center}
span::before,span::after{content:"";height:1px;width:7cqw;background:linear-gradient(90deg,transparent,#d0ad6b)}
span::after{transform:scaleX(-1)}
@keyframes rotate{to{rotate:360deg}}
@keyframes drift{to{translate:6% 0}}
@media(prefers-reduced-motion:reduce){.crest::after,.standby::before{animation:none}}
</style>
