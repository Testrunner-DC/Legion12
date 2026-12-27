<script setup lang="ts">
import { computed, nextTick, onMounted, provide, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import AdminSampleSwitch from './AdminSampleSwitch.vue'
import { usesSharedGallery } from '@/l12/deploymentBase'
import { adminSample, authState, canAccessAdmin, hasPermission, platformState, refreshCurrentAccount, type AdminAccountListPosition } from '@/l12/platform'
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
  void nextTick(() => {
    if (window.matchMedia('(max-height:460px)').matches) mobile.value?.scrollIntoView({ block: 'start' })
    search.value?.focus()
  })
}
function escapeNavigation() {
  if (open.value) toggleMobile()
  else { resetNavigation(); search.value?.focus() }
}
watch([() => route.fullPath, () => current.value?.domain, () => platformState.account?.id,
  () => platformState.account?.permissionVersion], resetNavigation, { immediate: true })
// Keep only return coordinates, never an account record or a search term in the URL.
const position: { saved?: AdminAccountListPosition } = {}
provide('account-list-position', position)
watch([() => current.value?.id === 'accounts', () => platformState.account?.id,
  () => platformState.token, () => platformState.account?.permissionVersion, () => platformState.account?.permissions?.join()],
() => { delete position.saved }, { flush: 'sync' })
const notice = ref('')
const sampleSections = new Set(['overview','global-data','card-analytics','matches','accounts','username-requests',
  'match-governance','bugs','audit','alternate-arts','content','tournaments'])
watch(() => adminSample.revision, () => { delete position.saved; notice.value = ''; resetNavigation() }, { flush: 'sync' })
const cachedAdminSections = ['AdminCardAnalyticsPage']
watch([() => route.fullPath, () => platformState.account?.id, () => platformState.account?.permissionVersion], () => { notice.value = '' })
useSectionScroll(() => platformState.account?.id ?? 'guest')

onMounted(() => { void refreshCurrentAccount() })
</script>

<template>
  <div class="admin-page" :class="{
    'admin-support': ['overview', 'accounts', 'username-requests', 'bugs'].includes(currentSection),
    'admin-system': ['releases', 'security', 'storage', 'commands', 'audit'].includes(currentSection),
    'admin-insights': ['global-data', 'card-analytics', 'integrity', 'operations', 'tournaments'].includes(currentSection),
    'admin-tools': ['content', 'rules', 'effects', 'alternate-arts', 'matches', 'match-governance'].includes(currentSection),
  }">
    <header>
      <h1>管理后台</h1>
      <AdminSampleSwitch v-if="usesSharedGallery && canAccessAdmin && hasPermission('admin.analytics.read')" :key="platformState.account?.id + '/' + platformState.account?.permissionVersion"/>
      <router-link to="/me">← 返回我的</router-link>
    </header>
    <section v-if="!authState.initialized || authState.refreshing" class="denied" role="status" aria-busy="true"><b class="l12-waiting">正在验证管理员权限</b><span>管理数据只会在服务端身份确认后加载。</span></section>
    <section v-else-if="!canAccessAdmin" class="denied" role="alert"><b>需要管理员权限</b><span>请先在“我的”页面登录管理员账号。</span></section>
    <div v-else class="admin-shell">
      <button ref="mobile" type="button" class="admin-mobile-navigation" aria-controls="admin-tasks" :aria-expanded="open" @click="toggleMobile">
        <span>{{ current?.label || '后台任务' }}</span><span>{{ open ? '收起' : '切换任务' }}<i class="task-arrow" aria-hidden="true"></i></span>
      </button>
      <aside id="admin-tasks" class="admin-sidebar" :class="{ open }" aria-label="后台主导航" @keydown.esc.prevent="escapeNavigation">
        <div class="task-search"><input ref="search" v-model="query" type="search" aria-label="搜索后台任务" placeholder="搜索分区或任务" autocomplete="off" maxlength="48"></div>
        <p v-if="term" class="task-count" role="status">{{ visibleDomains.length ? '匹配 ' + visibleDomains.reduce((sum, group) => sum + group.items.length, 0) + ' 项任务' : '未找到可用任务' }}</p>
        <nav v-for="domain in visibleDomains" :key="domain.id" :aria-label="domain.label">
          <button v-if="!domain.direct && !term" type="button" :aria-expanded="expanded.includes(domain.id)"
            :aria-controls="'tasks-' + domain.id" :class="{ active: current?.domain === domain.id }" @click="toggle(domain.id)">
            {{ domain.label }} <i class="task-arrow" aria-hidden="true"></i>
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
      <main class="admin-content" :key="adminSample.revision" :aria-label="current?.label || '后台任务'"><p v-if="!current" class="denied" role="alert">当前账号无权查看此任务，请从导航选择其他任务。</p><p v-else-if="adminSample.revision && !sampleSections.has(current.id)" class="denied" role="status">此页面保留真实状态，请切换到「真实测试」查看。</p><template v-else><p v-if="adminSample.revision" class="sample-note" role="status">验收样本 · 截至 {{ adminSample.until }} UTC · 可演练改名审核，其余业务只读</p><router-view v-slot="{ Component }"><KeepAlive :include="cachedAdminSections"><component :is="Component" @notice="notice = $event"/></KeepAlive></router-view></template><p v-if="notice" class="admin-notice" role="status">{{ notice }}</p></main>
    </div>
  </div>
</template>

<style scoped>
.admin-page>header{flex-wrap:wrap}.admin-page .sample-note{color:#ffda97;padding:8px 12px;margin:0 0 12px;background:#2a2419;border-inline-start:3px solid #d7ad66;overflow-wrap:anywhere}
.admin-page{box-sizing:border-box;width:100%;max-width:2000px;min-height:100%;margin:0 auto;padding:19px clamp(18px,3vw,46px) 70px;font-family:var(--l12-font-sans);font-weight:400;background:#0b1118;color:#e9eef2;color-scheme:dark;font-variant-numeric:tabular-nums}.admin-page>header{display:flex;align-items:center;justify-content:space-between;gap:20px;padding-bottom:13px;border-bottom:1px solid #283743}.admin-page h1{margin:0;font-size:17px;font-weight:600;color:#c6d3dc}.admin-page p{color:#bbc9d1;font-size:14px;line-height:1.7}.admin-page>header a{color:#e1c36e;text-decoration:none;font-size:14px;font-weight:600}.admin-shell{display:grid;grid-template-columns:224px minmax(0,1fr);gap:18px;margin-top:14px}.admin-shell>*{min-width:0}
.admin-sidebar {
  align-self:start;position:sticky;top:16px;max-height:calc(100dvh - 32px);
  overflow:auto;overscroll-behavior:contain;scrollbar-width:thin;scrollbar-color:#4b636b #0c161e;
  box-sizing:border-box;scroll-padding-top:58px;padding-bottom:6px;
  background:linear-gradient(125deg,#12212b,#0c161e 75%);
}
.task-search { position:sticky;top:0;z-index:1;padding:6px 8px;background:#12212b }
.admin-sidebar input,.admin-mobile-navigation {
  box-sizing:border-box;width:100%;min-width:0;padding:10px;border:0;
  color:#edf2f3;font:inherit;font-size:14px;background:#09131a;
}
.admin-sidebar input { min-height:40px;border-bottom:1px solid #42555e }
.admin-sidebar input::placeholder { color:#9eb1b9 }
.admin-sidebar .task-count { color:#9acbc9;margin:4px 12px;font-size:13px }
.admin-sidebar button,.admin-sidebar a,.admin-sidebar small,.admin-mobile-navigation {
  display:flex;align-items:center;justify-content:space-between;box-sizing:border-box;
  width:100%;min-height:40px;padding:8px 14px;color:#d3dde3;
  text-decoration:none;font:inherit;font-size:14px;font-weight:700;
}
.admin-sidebar button { background:none;border:0;cursor:pointer }
.admin-sidebar a:not(.direct) { font-weight:500;padding-left:30px;color:#b6c8ce }
.admin-sidebar :is(.active,small,button[aria-expanded=true]) { color:#e8ca86 }
.admin-sidebar small { min-height:28px;font-size:13px;padding-block:4px }
.admin-sidebar nav>div:has(a:not(.direct)) { background:#08131a85 }
.admin-sidebar a[aria-current="page"],.admin-sidebar a:not(.direct)[aria-current="page"] {
  box-shadow:inset 3px 0 #e3c367;background:linear-gradient(90deg,#52442a,#292a2466);
  color:#ffe4a5;font-weight:700;
}
.task-arrow {
  display:inline-block;width:7px;height:7px;border:solid currentColor;border-width:0 1.5px 1.5px 0;
  margin:0 3px 3px 10px;transform:rotate(45deg);opacity:.85;
}
button[aria-expanded=true] .task-arrow { transform:translateY(3px) rotate(225deg) }
.admin-sidebar :focus-visible,.admin-mobile-navigation:focus-visible { outline:2px solid #edd584;outline-offset:-2px }
@media(hover:hover) {
  .admin-sidebar :is(a:not([aria-current=page]),button):hover { background:#213642;color:#e0f5f5 }
}
@media(prefers-reduced-motion:no-preference) {
  .task-arrow { transition:transform var(--l12-dur-2,180ms) var(--l12-ease-standard,ease-out) }
}
.admin-content{container-type:inline-size;min-width:0;max-width:100%;overflow-wrap:anywhere}.admin-notice{margin-top:12px;padding:10px 12px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584}.admin-mobile-navigation{display:none}.denied{display:flex;flex-direction:column;gap:7px;margin-top:22px;padding:20px;border:1px solid #35424a;background:#101821}.denied span{color:#7e8a90}
@media(max-width:850px){.admin-page{padding:18px max(12px,env(safe-area-inset-left)) 46px;padding-right:max(12px,env(safe-area-inset-right))}.admin-shell{display:block}.admin-sidebar{display:none}.admin-mobile-navigation{display:flex;margin-bottom:12px;min-height:44px;color:#f0d579;background:linear-gradient(110deg,#1e3440,#11212c);box-shadow:inset 2px 0 #d9b76a}.admin-sidebar input{font-size:16px;min-height:44px}.admin-sidebar.open{display:block;position:static;margin-bottom:12px;max-height:min(65dvh,100dvh - var(--mobile-head-h,58px) - 56px)}.admin-sidebar :is(button,a){min-height:44px}}
@media(max-width:560px){.admin-page>header{align-items:center;gap:8px}.admin-page>header a{align-self:center}.admin-page h1{font-size:16px}}
</style>

<style>
/* Confine the opaque reading surface to the mounted admin shell. */
body:has(.admin-page)::before{display:none}
.admin-page .admin-content{color:#e7edf2;font-weight:400;line-height:1.45}
.admin-page .admin-content :is(button,input,textarea,select){font-family:inherit;font-variant-numeric:tabular-nums}
.admin-page :is(a,button,summary,input,textarea,select,[tabindex]):focus-visible{outline:2px solid #ffdc89;outline-offset:2px}
.admin-page .admin-content :is(button,select):not(:disabled){cursor:pointer}
.admin-page .admin-content :is(button,select){font-weight:600}
.admin-page .admin-content :is(b,strong,th){font-weight:600}
.admin-page .admin-content>*>header>div>small:first-child:has(+ :is(h2,h3)){display:none}
.admin-page .admin-content>*>header :is(h1,h2,h3){font-size:21px;line-height:1.35;font-weight:650;color:#f0f4f7;margin:0 0 5px}
.admin-page .admin-content>*>header>div>p{font-size:14px;line-height:1.55;color:#b7c6cf;margin:4px 0 0}
.admin-page .admin-content :is(th,.headings,.integrity-head){color:#c3d3dd;font-weight:600}
.admin-page .admin-content :is(.metrics,.metric-grid,.coverage) article>small{color:#b5c4ce}
.admin-page .admin-content :is(.empty,.state.empty,[data-read-state]){box-sizing:border-box;min-width:0;max-width:100%;padding:14px 12px;line-height:1.5;font-size:14px;color:#bfced7;overflow-wrap:anywhere}
.admin-page .admin-content :is([data-read-state],.notice[role=alert],.failure,.load-error,.state.error,.stale,.denied){
  display:flex;align-items:center;flex-wrap:wrap;gap:8px;margin:10px 0;padding:10px 12px;
  border:1px solid #394b58;border-left:3px solid #88acc3;background:#14212d;color:#d7e8f1;text-align:left
}
.admin-page .admin-content :is([data-read-state=error],.notice[role=alert],.failure,.load-error,.state.error,.denied){border-color:#794e46;border-left-color:#f49b85;background:#271b1b;color:#ffcebf!important}
.admin-page .admin-content :is([data-read-state=stale],.stale){background:#282312;color:#f1d894;border-color:#8e7334}
.admin-page .admin-content [data-read-state=error] button{margin-left:auto}
.admin-page .admin-content [data-read-state=loading]{color:#c1d7e5}
.admin-page .admin-content :is(.admin-grid time,.admin-grid code,.admin-grid small,.integrity-row small){font-weight:400}
@media(max-width:600px){.admin-page .admin-content>*>header :is(h1,h2,h3){font-size:19px}}
</style>

<style src="./adminWorkspace.css"></style>
<style src="./adminWorkspace.mobile.css"></style>
<style src="./adminTools.css"></style>
<style src="./adminTools.mobile.css"></style>
<style src="./adminInsights.css"></style>
<style src="./adminInsights.mobile.css"></style>
<style src="./adminSystem.css"></style>
<style src="./adminSystem.mobile.css"></style>
<style src="./adminPublishing.css"></style>
<style src="./adminPublishing.mobile.css"></style>
