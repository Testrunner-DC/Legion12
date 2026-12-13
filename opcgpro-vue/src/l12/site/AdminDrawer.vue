<script setup lang="ts">
import { onMounted, ref } from 'vue'
defineProps<{ title: string }>()
defineEmits<{ close: [] }>()
const panel = ref<HTMLDialogElement>()
onMounted(() => panel.value?.showModal())
</script>

<template>
  <dialog ref="panel" :aria-label="title" @click.self="panel?.close()" @close="$emit('close')">
    <section>
      <header><strong>{{ title }}</strong><button type="button" autofocus @click="panel?.close()">关闭</button></header>
      <slot/>
    </section>
  </dialog>
</template>

<style scoped>
dialog{position:fixed;inset:0 0 0 auto;margin:0;padding:0;box-sizing:border-box;width:min(520px,100%);max-width:100%;height:100dvh;max-height:100dvh;border:0;border-left:1px solid #46545d;background:#101a23;color:#ebeff1;overflow-wrap:anywhere;overscroll-behavior:contain}
dialog::backdrop{background:#03080db5}
section{padding:0 18px 22px;min-height:100%;box-sizing:border-box}
header{position:sticky;top:0;background:#101a23;display:flex;align-items:center;justify-content:space-between;gap:12px;padding:14px 0;border-bottom:1px solid #35424a;z-index:1}
button{padding:8px 15px;border:1px solid #566670;background:#172832;color:#f2daa1;cursor:pointer;white-space:nowrap;font:inherit}
</style>
