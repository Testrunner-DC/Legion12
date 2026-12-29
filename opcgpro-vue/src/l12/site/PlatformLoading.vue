<script setup lang="ts">
import { onBeforeUnmount, shallowReactive, watch } from 'vue'
import { useRoute } from 'vue-router'
import { observePlatformRequests, platformState } from '../platform'

const route = useRoute()
const pending = shallowReactive(new Set<Promise<void>>())
const stop = observePlatformRequests(done => {
  if (pending.has(done)) return
  pending.add(done)
  void done.then(() => pending.delete(done))
})
// An old page can finish in the background without keeping the new page busy.
watch([() => route.fullPath, () => platformState.token], () => pending.clear(), { flush: 'sync' })
onBeforeUnmount(stop)
</script>

<template>
  <div v-if="pending.size" class="platform-loading" role="status" aria-live="polite">
    <span aria-hidden="true"></span>加载中
  </div>
</template>

<style scoped>
.platform-loading {
  position:fixed;z-index:10000;top:calc(env(safe-area-inset-top, 0px) + 12px);
  left:50%;transform:translateX(-50%);display:flex;align-items:center;gap:9px;
  padding:8px 15px;border:1px solid #bca36388;border-radius:24px;
  background:#101a1df5;color:#fff3d1;box-shadow:0 3px 14px #0006;
  font-size:14px;line-height:20px;letter-spacing:.04em;white-space:nowrap;
  pointer-events:none;user-select:none;
  animation:show-pending 1ms 200ms both;
}
.platform-loading span {
  box-sizing:border-box;width:16px;height:16px;border-radius:50%;
  border:2px solid #bca36355;border-top-color:#ffe5a8;border-right-color:#e0bc72;
}
@keyframes show-pending { from { visibility:hidden } to { visibility:visible } }
@media (prefers-reduced-motion:no-preference) {
  .platform-loading span { animation:pending-spin .85s linear infinite }
}
@keyframes pending-spin { to { transform:rotate(1turn) } }
</style>
