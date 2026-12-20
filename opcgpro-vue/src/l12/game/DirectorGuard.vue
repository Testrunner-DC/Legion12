<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref } from 'vue'
const props=defineProps<{target:string;portrait?:boolean}>()
const mark=ref<HTMLElement>()
let observer:ResizeObserver|undefined
onMounted(()=>{
  const el=mark.value, board=el?.parentElement
  if(!board || !el)return
  if(props.portrait){
    Object.assign(el.style,{top:"50%",left:"50%",visibility:"visible",width:"65%"})
    return
  }
  const slot=board.querySelector<HTMLElement>('[data-tutorial-card-instance="'+CSS.escape(props.target)+'"]')
  if(!slot)return
  function align(){
    const r=board!.getBoundingClientRect(), s=slot!.getBoundingClientRect()
    if(!r.width || !r.height || !s.width)return
    el!.style.left=((s.left+s.width/2-r.left)*100/r.width)+'%'
    el!.style.top=((s.top+s.height/2-r.top)*100/r.height)+'%'
    el!.style.visibility='visible'
  }
  align()
  observer=new ResizeObserver(align)
  observer.observe(board)
})
onBeforeUnmount(()=>observer?.disconnect())
</script>
<template>
  <div class="guard" ref="mark" :data-protected="target" aria-label="抵挡成功">
    <svg viewBox="0 0 64 72" aria-hidden="true">
      <path d="M32 3 59 13V32Q58 54 32 68Q6 54 5 32V13Z" fill="#12242bee" stroke="#f5d18b" stroke-width="3"/>
      <path d="M32 11 51 18V32Q50 48 32 59Z" fill="#f4d294"/>
      <path d="M32 11 13 18V32Q14 48 32 59Z" fill="#826345"/>
    </svg>
  </div>
</template>
<style scoped>
.guard{position:absolute;visibility:hidden;translate:-50% -50%;z-index:10;width:6cqw;pointer-events:none;filter:drop-shadow(0 0 .7cqw #e2b76899)}
@supports not (translate:1px) { .guard{transform:translate(-50%,-50%)} }
.guard svg{display:block;width:100%}
@media(prefers-reduced-motion:no-preference){
.guard{animation:block .92s ease-out both}
.guard::before{content:"";position:absolute;inset:0;border-radius:50%;border:.15cqw solid #ffdf98;animation:ring .62s ease-out both}
}
@keyframes block{0%{scale:1.22;opacity:0}18%{scale:.93;opacity:1}35%,72%{scale:1;opacity:1}100%{scale:1.06;opacity:0}}
@keyframes ring{from{scale:.45}to{scale:1.8;opacity:0}}
</style>
