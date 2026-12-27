<script setup lang="ts">
import { ref } from 'vue'
import { l12State } from '../net'
import { checkpoints, checkpointName } from './g01Plan'
import { canRun, startRun } from './g01Start'
import G03Panel from './G03Panel.vue'

defineProps<{ busy: boolean }>()
const target = ref('response-defend')
</script>

<template>
  <section v-if="canRun()" class="sample" data-l12-tool aria-label="标准样局">
    <div><strong>标准样局 · G01</strong>　暗度陈仓与聂隐娘</div>
    <small>使用固定牌组，不需要选牌库。跳转会从开局逐步执行，到达后交给你操作。</small>
    <fieldset :disabled="busy || l12State.pendingAction || l12State.status !== 'online' || !l12State.tutorialAvailable">
      <button @click="startRun('manual')">从头手动</button>
      <button @click="startRun('demo')">自动演示</button>
      <select v-model="target" aria-label="目标检查点">
        <option v-for="[id] in checkpoints" :key="id" :value="id">{{ checkpointName(id) }}</option>
      </select>
      <button @click="startRun(target)">跳到检查点</button>
    </fieldset>
    <small v-if="l12State.status !== 'online' || !l12State.tutorialAvailable">等待服务器连接并开放教学</small>
    <small v-else-if="l12State.notice" role="status">{{ l12State.notice }}</small>
    <G03Panel />
  </section>
</template>

<style scoped>
.sample{grid-column:1/-1;display:grid;gap:6px;margin:10px 0;padding:12px 14px;background:#11262e;border-left:3px solid #cfb77c;color:#edf3f0}
.sample strong{color:#e8ce93}
.sample small{color:#bad0d4;line-height:1.45}
fieldset{display:flex;flex-wrap:wrap;gap:8px;border:0;padding:0;margin:2px 0 0;min-width:0}
button,select{font:inherit;font-size:14px;min-height:40px;padding:6px 12px;border:1px solid #5c7d82;color:#f4f6f0;background:#193840;cursor:pointer}
button:hover,button:focus-visible{border-color:#efd592}
fieldset:disabled{opacity:.55}
</style>
