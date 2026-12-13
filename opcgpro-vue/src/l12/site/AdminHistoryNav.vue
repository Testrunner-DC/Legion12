<script setup lang="ts">
defineProps<{
  state: { loading: boolean; error: string; ready: boolean; page: number; next: string; previous: boolean }
  allowed: boolean; count: number; batch?: boolean
}>()
defineEmits<{ move: [direction: 'first' | 'previous' | 'next' | 'retry'] }>()
</script>

<template>
  <nav aria-label="历史查询范围" class="history-nav">
    <span v-if="!allowed" role="alert" data-read-state="error">当前账号没有读取权限</span>
    <span v-else-if="state.loading" role="status" data-read-state="loading">正在读取记录…</span>
    <template v-else-if="state.error">
      <span role="alert" data-read-state="error">{{ state.error }}</span>
      <button type="button" @click="$emit('move','retry')">重试</button>
      <button type="button" @click="$emit('move','first')">从首页查询</button>
    </template>
    <template v-else-if="state.ready">
      <span role="status">第 {{ state.page }} {{ batch ? '批' : '页' }} · 本{{ batch ? '批' : '页' }}已加载 {{ count }} 条 · {{ state.next ? '还有更多' : '已到末尾' }}</span>
      <button v-if="state.page > 1" type="button" @click="$emit('move','first')">{{ batch ? '首批' : '首页' }}</button>
      <button v-if="state.previous" type="button" @click="$emit('move','previous')">上一{{ batch ? '批' : '页' }}</button>
      <button v-if="state.next" type="button" @click="$emit('move','next')">下一{{ batch ? '批' : '页' }}</button>
    </template>
    <span v-else role="status">筛选已更改，请查询</span>
  </nav>
</template>

<style scoped>
.history-nav{display:flex;align-items:center;flex-wrap:wrap;gap:8px;padding:12px 0;color:#c5d2d8;font-size:14px}
.history-nav span{margin-right:auto;overflow-wrap:anywhere}
.history-nav button{background:#15232d;border:1px solid #596973;color:#edd48c;padding:8px 12px;font:inherit;cursor:pointer}
.history-nav [role=alert]{color:#ffbc9e}
</style>
