<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { authState, canAccessAdmin, hasPermission, platformState, refreshCurrentAccount } from '@/l12/platform'
import { adminDomains, visibleAdminSections } from './adminSections'
import { useSectionScroll } from './useSectionScroll'

const route = useRoute()
const sections = computed(() => visibleAdminSections(hasPermission))
const currentSection = computed(() => typeof route.meta.adminSection === 'string' ? route.meta.adminSection : 'overview')
const current = computed(() => sections.value.find(item => item.id === currentSection.value))
const mobile = ref<HTMLButtonElement>()
const search = ref<HTMLInputElement>()
const open = ref(false)
const expanded = ref<string[]>([])
const query = ref('')
const term = computed(() => query.value.trim().toLowerCase())
const visibleDomains = computed(() => adminDomains.map(domain => {
  const items = sections.value.filter(item => item.domain === domain.id)
  const direct = items.length === 1 && items[0]?.label === domain.label
  return { ...domain, direct, items: items.filter(item =>
    !term.value || (domain.label + ' ' + item.label).toLowerCase().includes(term.value)) }
}).filter(domain => domain.items.length))
function toggle(id: string) {
  expanded.value = expanded.value.includes(id) ? expanded.value.filter(value => value !== id) : [...expanded.value, id]
}
function resetNavigation() {
  expanded.value = current.value ? [current.value.domain] : []
  query.value = ''
  open.value = false
}
function toggleMobile() {
  if (open.value) { resetNavigation(); mobile.value?.focus(); return }
  open.value = true
  void nextTick(() => search.value?.focus())
}
function escapeNavigation() {
  if (open.value) toggleMobile()
  else { resetNavigation(); search.value?.focus() }
}
watch([() => route.fullPath, () => current.value?.domain, () => platformState.account?.id,
  () => platformState.account?.permissionVersion], resetNavigation, { immediate: true })
const notice = ref('')
const cachedAdminSections = ['AdminCardAnalyticsPage']
watch(() => route.fullPath, () => { notice.value = '' })
useSectionScroll(() => platformState.account?.id ?? 'guest')

onMounted(() => { void refreshCurrentAccount() })
</script>

<template>
  <div class="admin-page">
    <header>
      <div><h1>管理后台</h1></div>
      <router-link to="/me">← 返回我的</router-link>
    </header>
    <section v-if="!authState.initialized || authState.refreshing" class="denied"><b>正在验证管理员权限</b><span>管理数据只会在服务端身份确认后加载。</span></section>
    <section v-else-if="!canAccessAdmin" class="denied"><b>需要管理员权限</b><span>请先在“我的”页面登录管理员账号。</span></section>
    <div v-else class="admin-shell">
      <button ref="mobile" type="button" class="admin-mobile-navigation" aria-controls="admin-tasks" :aria-expanded="open" @click="toggleMobile">
        <span>{{ current?.label || '后台任务' }}</span><span>{{ open ? '收起' : '切换任务' }} {{ open ? '⌃' : '⌄' }}</span>
      </button>
      <aside id="admin-tasks" class="admin-sidebar" :class="{ open }" aria-label="后台主导航" @keydown.esc.prevent="escapeNavigation">
        <input ref="search" v-model="query" type="search" aria-label="搜索后台任务" placeholder="搜索分区或任务" autocomplete="off" maxlength="48">
        <p v-if="!visibleDomains.length" role="status">未找到可用任务</p>
        <nav v-for="domain in visibleDomains" :key="domain.id" :aria-label="domain.label">
          <button v-if="!domain.direct && !term" type="button" :aria-expanded="expanded.includes(domain.id)"
            :aria-controls="'tasks-' + domain.id" :class="{ active: current?.domain === domain.id }" @click="toggle(domain.id)">
            {{ domain.label }} <span aria-hidden="true">{{ expanded.includes(domain.id) ? '−' : '＋' }}</span>
          </button>
          <small v-if="!domain.direct && term">{{ domain.label }}</small>
          <div v-show="domain.direct || term || expanded.includes(domain.id)" :id="'tasks-' + domain.id">
            <router-link v-for="item in domain.items" :key="item.id" :to="item.path" :class="{ direct: domain.direct }"
              :aria-current="currentSection === item.id ? 'page' : undefined" @click="resetNavigation">
              {{ item.label }}
            </router-link>
          </div>
        </nav>
      </aside>
      <main class="admin-content"><p v-if="!current" class="denied" role="status">当前账号无权查看此任务，请从导航选择其他任务。</p><template v-else><router-view v-slot="{ Component }"><KeepAlive :include="cachedAdminSections"><component :is="Component" @notice="notice = $event"/></KeepAlive></router-view></template><p v-if="notice" class="admin-notice" role="status">{{ notice }}</p></main>
    </div>
  </div>
</template>

<style scoped>
.admin-page{box-sizing:border-box;width:100%;max-width:2000px;min-height:100%;margin:0 auto;padding:30px clamp(18px,3vw,46px) 70px;font-family:'Microsoft YaHei','微软雅黑',sans-serif}.admin-page>header{display:flex;align-items:flex-start;justify-content:space-between;gap:20px}.admin-page h1{margin:5px 0;font-size:25px}.admin-page p{color:#7d898e;font-size:14px;line-height:1.7}.admin-page>header a{color:#e1c36e;text-decoration:none;font-size:14px;font-weight:900}.admin-shell{display:grid;grid-template-columns:224px minmax(0,1fr);gap:18px;margin-top:14px}.admin-shell>*{min-width:0}
.admin-sidebar{align-self:start;position:sticky;top:16px;max-height:calc(100dvh - 32px);overflow:auto;padding:10px;border:1px solid #35424a;background:#0b1218;box-sizing:border-box}
.admin-sidebar input,.admin-mobile-navigation{box-sizing:border-box;width:100%;min-width:0;border:1px solid #46545d;background:#101b24;color:#edf2f3;padding:10px;font:inherit;font-size:14px}
.admin-sidebar input{margin-bottom:8px}
.admin-sidebar input::placeholder{color:#9aaab5}
.admin-sidebar nav+nav{border-top:1px solid #23303a}
.admin-sidebar button,.admin-sidebar a,.admin-sidebar small,.admin-mobile-navigation{display:flex;align-items:center;justify-content:space-between;box-sizing:border-box;width:100%;padding:10px;color:#d3dde3;text-decoration:none;font:inherit;font-size:14px;font-weight:700}
.admin-sidebar button{background:none;border:0;cursor:pointer}
.admin-sidebar a:not(.direct){font-weight:500;padding-left:24px;color:#b6c4cd}
.admin-sidebar .active,.admin-sidebar small{color:#e2c573}
.admin-sidebar :is(a,button):hover{background:#182632}
.admin-sidebar a[aria-current="page"],.admin-sidebar a:not(.direct)[aria-current="page"]{box-shadow:inset 3px 0 #e3c367;background:#292519;color:#ffe09a;font-weight:700}
.admin-sidebar :focus-visible,.admin-mobile-navigation:focus-visible{outline:2px solid #edd584;outline-offset:-2px}
.admin-content{container-type:inline-size;min-width:0;max-width:100%;overflow-wrap:anywhere}.admin-notice{margin-top:12px;padding:10px 12px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584}.admin-mobile-navigation{display:none}.denied{display:flex;flex-direction:column;gap:7px;margin-top:22px;padding:20px;border:1px solid #35424a;background:#101821}.denied span{color:#7e8a90}
@media(max-width:850px){.admin-page{padding:18px max(12px,env(safe-area-inset-left)) 46px;padding-right:max(12px,env(safe-area-inset-right))}.admin-shell{display:block}.admin-sidebar{display:none}.admin-mobile-navigation{display:flex;margin-bottom:12px;min-height:44px;color:#f0d579}.admin-sidebar.open{display:block;position:static;margin-bottom:12px;max-height:65dvh}.admin-sidebar :is(button,a){min-height:44px}}
@media(max-width:560px){.admin-page>header{align-items:center;gap:8px}.admin-page>header a{align-self:center}.admin-page h1{font-size:21px}}
</style>
