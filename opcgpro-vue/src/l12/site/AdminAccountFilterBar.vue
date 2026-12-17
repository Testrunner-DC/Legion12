<script setup lang="ts">
import { computed, ref } from 'vue'
import type { AdminAccountFilters } from '@/l12/platform'
import AdminDrawer from './AdminDrawer.vue'
import { permissionLabel } from './adminAccountPermissions'

const props = defineProps<{ filters: AdminAccountFilters; permissionKeys: string[] }>()
const emit = defineEmits<{ apply: [filters: AdminAccountFilters] }>()
const roles = { admin: '管理员', player: '玩家' }
const qualifications = { tournament: '赛事资质', director: '完全导播', organizer: '仅本人赛事' }
const sources = { admin: '管理员自带', granted: '独立授权', organizer: '赛事主办者' }
const statuses = { active: '正常', disabled: '已禁用' }
const draft = ref<AdminAccountFilters>()
const keyword = ref('')
const matchingKeys = computed(() => {
  const text = keyword.value.trim().toLowerCase()
  return props.permissionKeys.filter(key => (permissionLabel(key) + ' ' + key).toLowerCase().includes(text))
})
const otherFilters = computed(() => {
  const { role, source, status, permission } = props.filters
  return {
    role: role === 'player' ? roles.player : '',
    source: source && '来源 · ' + sources[source],
    status: status && statuses[status],
    permission: permission && permissionLabel(permission),
  }
})
function edit() {
  keyword.value = ''
  draft.value = { ...props.filters }
}
function apply(filters: AdminAccountFilters) {
  draft.value = undefined
  emit('apply', Object.fromEntries(Object.entries(filters).filter(([, value]) => value)))
}
function quick(qualification?: AdminAccountFilters['qualification']) {
  const { role, ...rest } = props.filters
  if (qualification) apply({ ...rest, role: role === 'player' ? role : undefined, qualification: rest.qualification === qualification ? undefined : qualification })
  else apply({ ...rest, role: role === 'admin' ? undefined : 'admin', qualification: undefined })
}
</script>

<template>
  <div class="filter-bar" role="group" aria-label="账号筛选">
    <button type="button" :aria-pressed="filters.role === 'admin'" @click="quick()">管理员</button>
    <button v-for="(label, key) in qualifications" :key="key" type="button"
      :aria-pressed="filters.qualification === key" @click="quick(key)">{{ label }}</button>
    <button type="button" class="more" @click="edit">更多筛选</button>
    <template v-for="(label, key) in otherFilters" :key="key">
      <button v-if="label" type="button" aria-pressed="true" @click="apply({ ...filters, [key]: undefined })">{{ label }} ×</button>
    </template>
    <button v-if="Object.keys(filters).length" type="button" @click="apply({})">清空筛选</button>
  </div>
  <AdminDrawer v-if="draft" title="筛选账号" @close="draft = undefined">
    <form class="filter-form" @submit.prevent="apply(draft)">
      <p>同时满足所选条件和列表关键词。已删除账号只按关键词查询。</p>
      <label>长期身份<select v-model="draft.role">
        <option :value="undefined">全部身份</option>
        <option v-for="(label, key) in roles" :key="key" :value="key">{{ label }}</option>
      </select></label>
      <label>账号状态<select v-model="draft.status">
        <option :value="undefined">全部状态</option>
        <option v-for="(label, key) in statuses" :key="key" :value="key">{{ label }}</option>
      </select></label>
      <label>资质与范围<select v-model="draft.qualification">
        <option :value="undefined">全部资质</option>
        <option v-for="(label, key) in qualifications" :key="key" :value="key">{{ label }}</option>
      </select></label>
      <label>导播来源<select v-model="draft.source">
        <option :value="undefined">全部来源</option>
        <option v-for="(label, key) in sources" :key="key" :value="key">{{ label }}</option>
      </select></label>
      <p>「仅本人赛事」含有赛事资质但尚未办赛的玩家。实际导播仅限本人主办的可观战桌次。</p>
      <label class="full">查找身份权限<input v-model="keyword" type="search" placeholder="输入权限名称或标识" @input="draft.permission = undefined"></label>
      <label class="full">身份权限（匹配 {{ matchingKeys.length }} 项）
        <select v-model="draft.permission" :disabled="!matchingKeys.length" :size="Math.min(6, Math.max(2, matchingKeys.length + 1))">
          <option :value="undefined">{{ matchingKeys.length ? '不限权限' : '无匹配权限' }}</option>
          <option v-for="key in matchingKeys" :key="key" :value="key" :title="key">{{ permissionLabel(key) }}</option>
        </select>
      </label>
      <small v-if="draft.permission" class="full">{{ draft.permission }}</small>
      <small v-else-if="keyword.trim()" class="full">请选择一项权限，或清空权限关键词。</small>
      <button type="button" @click="draft = {}; keyword = ''">重置条件</button>
      <button type="submit" class="apply" :disabled="!!keyword.trim() && !draft.permission">应用筛选</button>
    </form>
  </AdminDrawer>
</template>

<style scoped>
.filter-bar{display:flex;flex-wrap:wrap;gap:6px;margin-top:10px}
.filter-bar button,.filter-form button,.filter-form input,.filter-form select,.filter-form option{
  font:inherit;color:#d4e1e8;border:1px solid #405765;background:#111e29;box-sizing:border-box;
  min-width:0;max-width:100%;padding:7px 10px;min-height:36px;color-scheme:dark
}
.filter-form option{border:0}
.filter-form select[size]{height:auto}
.filter-bar button,.filter-form button{cursor:pointer;overflow-wrap:anywhere}
.filter-bar button[aria-pressed=true],.filter-form .apply,.filter-form option:checked{border-color:#b1995a;background:#332c19;color:#ffdf8f}
.filter-bar .more{border-color:#66828e}
.filter-form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px;padding-top:14px}
.filter-form label{display:grid;gap:5px;color:#d5e1ea;min-width:0}
.filter-form p,.filter-form .full{grid-column:1/-1}
.filter-form p,.filter-form small{margin:0;color:#b5c7d4;line-height:1.5}
.filter-bar :focus-visible,.filter-form :focus-visible{outline:2px solid #ebcf85;outline-offset:1px}
.filter-form button:disabled{opacity:.55;cursor:default}
@media(max-width:420px){.filter-form{gap:10px}.filter-form select{padding-inline:6px}}
</style>
