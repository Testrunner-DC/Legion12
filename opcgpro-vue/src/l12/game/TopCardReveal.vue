<script setup lang="ts">
import CardImage from '../CardImage.vue'
import { isHorizontalCardType } from '../cardPresentation'

defineProps<{
  face: { cardId: string; name: string; imageUrl?: string; cardType: string }
  source: string
  actions: { id: string; text: string }[]
  mobile: boolean
  busy: boolean
}>()
const emit = defineEmits<{ minimize: []; choose: [choice: string] }>()
</script>

<template>
  <section class="reveal-stage" :class="{ phone: mobile }" tabindex="-1" role="dialog"
    @keydown.esc.stop.prevent="emit('minimize')"
    :aria-label="source ? source + ' · 展示牌库顶' : '展示牌库顶'">
    <div class="reveal-layout">
      <header>
        <h2><template v-if="source">{{ source }}　·　</template>展示牌库顶</h2>
        <button class="reveal-fold" type="button" aria-label="最小化查看战场" @click="emit('minimize')">最小化 −</button>
      </header>
      <div class="reveal-face" :class="{ horizontal: isHorizontalCardType(face.cardType) }">
        <CardImage :key="face.cardId" :card-id="face.cardId" :legacy-url="face.imageUrl"
          :alt="face.name" intent="detail" fit="contain" eager />
        <span>{{ face.name }}</span>
      </div>
      <div class="reveal-actions" :aria-busy="busy">
        <button v-for="item in actions" :key="item.id" type="button" :disabled="busy"
          :data-tutorial-choice="item.id" @click="emit('choose', item.id)">{{ item.text }}</button>
      </div>
    </div>
  </section>
</template>

<style scoped>
.reveal-stage {
  container-type:size;width:100%;height:100%;outline:none;display:grid;place-items:center;
  color:#fbf4e5;font-variant-numeric:tabular-nums
}
.reveal-layout {
  display:grid;justify-items:center;align-items:center;gap:2.7cqh;
  width:min(94cqw,82cqh);max-height:100%;box-sizing:border-box
}
.reveal-stage header {
  display:flex;align-items:center;position:relative;justify-content:center;width:100%;min-height:44px
}
.reveal-stage h2 {
  display:flex;align-items:center;justify-content:center;gap:1em;max-width:65%;margin:0;
  color:#f6d79f;line-height:1.35;text-align:center;font-size:clamp(16px,2.25cqh,26px);font-weight:600
}
.reveal-stage h2::before,.reveal-stage h2::after {
  content:'';height:1px;width:12cqh;background:linear-gradient(90deg,transparent,#c1a16c)
}
.reveal-stage h2::after {transform:scaleX(-1)}
.reveal-face {
  position:relative;width:min(55cqw,39.5cqh);aspect-ratio:5/7;
  filter:drop-shadow(0 8px 15px #000b)
}
.reveal-face.horizontal {width:min(78cqw,68cqh);aspect-ratio:7/5}
.reveal-face :deep(.l12-card-image),.reveal-face :deep(img) {
  display:block;width:100%;height:100%;border-radius:5% / 3.6%;object-fit:contain
}
.reveal-face.horizontal :deep(img) {border-radius:3.6% / 5%}
.reveal-face span {
  display:none;position:absolute;inset:auto 0 8%;text-align:center;background:#101c20ed;
  padding:6px;color:#fbe4aa;font-weight:700
}
.reveal-face:has([data-source="placeholder"]) span {display:block}
.reveal-actions {display:flex;gap:2cqh;width:100%;justify-content:center}
.reveal-stage button {
  box-sizing:border-box;min-width:0;min-height:44px;padding:6px 12px;cursor:pointer;
  border:1px solid #6a8085;border-radius:0;background:#0e1b20;color:#f4f1eb;
  font-size:clamp(16px,2.15cqh,26px);font-weight:700;line-height:1.25
}
.reveal-stage .reveal-fold {
  position:absolute;right:0;padding-inline:1em;min-height:42px;
  color:#bfdada;border-color:#587074;font-size:clamp(14px,1.8cqh,20px);font-weight:500
}
.reveal-actions button {flex:0 1 22cqh;min-height:clamp(48px,6.3cqh,72px)}
.reveal-actions button:last-child {
  background:linear-gradient(#88e2dc,#62c3c6);border-color:#75d9d7;color:#091b20
}
.reveal-actions button:is([data-tutorial-choice="recruit"],[data-tutorial-choice="play"]) {flex-basis:34cqh}
.reveal-stage button:focus-visible {outline:2px solid #fff4c9;outline-offset:3px}
.reveal-stage button:hover:enabled {filter:brightness(1.16);border-color:#b3efea}
.reveal-stage button:disabled {opacity:.55;cursor:default}
.phone .reveal-layout {width:min(96cqw,144cqh);gap:1.5cqh}
.phone header {min-height:44px;gap:2cqw}
.phone .reveal-fold {position:static;flex:none}
@container (width < 690px) {
  .phone h2::before,.phone h2::after {display:none}
  .phone h2 {max-width:calc(100cqw - 305px)}
}
.phone h2 {font-size:clamp(14px,4cqh,21px);gap:.55em}
.phone .reveal-face {width:min(45cqw,43cqh)}
.phone .reveal-face.horizontal {width:min(80cqw,84cqh)}
.phone button {padding:4px 6px;min-height:44px;font-size:clamp(13px,3.45cqh,19px)}
.phone .reveal-fold {font-size:clamp(12px,3.25cqh,16px)}
.phone .reveal-actions button {flex-basis:27%}
.phone .reveal-actions button:is([data-tutorial-choice="recruit"],[data-tutorial-choice="play"]) {flex-basis:43%}
@container (height < 290px) {
  .phone .reveal-face {width:calc((94cqh - 90px) * 5 / 7)}
  .phone .reveal-face.horizontal {width:calc((94cqh - 90px) * 7 / 5)}
}
</style>
