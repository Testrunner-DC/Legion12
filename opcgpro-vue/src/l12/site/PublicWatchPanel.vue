<script setup lang="ts">
import { directorRanked } from '../game/directorMode'
import { useDirectorAccess } from '../directorAccess'
const { wide, canDirectPublic, mayDirectPublic, screenHint } = useDirectorAccess()
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { l12State, listSpectatableRooms, spectatePublicRoom, spectateRoom, type WatchGame, type WatchMode } from '@/l12/net'
import { authState, isAdmin, platformState } from '@/l12/platform'
import WatchMatchup from './WatchMatchup.vue'

const props = defineProps<{ catalogById?: ReadonlyMap<string, { faction?: string }>; maintenance: boolean; ensureConnected: () => Promise<boolean> }>()
const labels = { all: '全部', ranked: '排位', casual: '休闲', friendly: '好友房' }
const mode = ref<WatchMode | 'all'>('all')
const rows = ref<WatchGame[]>([])
const total = ref(0)
const page = ref(1)
const pages = computed(() => Math.max(1, Math.ceil(total.value / 4)))
const loading = ref(false)
const error = ref('')
const dialog = ref<HTMLDialogElement>()
const code = ref('')
const entering = ref(false)
let entryTimer: number | undefined

function clearEntry() {
  window.clearTimeout(entryTimer)
  entryTimer = undefined
  entering.value = false
}
const loggedIn = computed(() => !!platformState.account && !!platformState.token)
const blocked = computed(() => props.maintenance || !loggedIn.value)
let request: AbortController | undefined

function reset() {
  request?.abort()
  dialog.value?.close()
  clearEntry()
  code.value = ''
  rows.value = []
  total.value = 0
  error.value = ''
  loading.value = false
}

async function load(target = 1, filter = mode.value) {
  reset()
  if (blocked.value) return
  request = new AbortController()
  const { signal } = request
  mode.value = filter
  loading.value = true
  try {
    if (!await props.ensureConnected() || signal.aborted) return
    const result = await listSpectatableRooms(filter, target, signal)
    if (!result || signal.aborted) return
    rows.value = result.rows
    total.value = result.total
    page.value = result.page
    loading.value = false
  } catch {
    // The connection notice is owned by the lobby. Keep the retry control available.
  } finally {
    if (!signal.aborted && loading.value) {
      error.value = '暂时无法获取公开对局，请刷新重试。'
      loading.value = false
    }
  }
}

const relayAllowed = computed(() => wide.value && authState.verified && isAdmin.value && !platformState.account?.disabled && !platformState.account?.deleted)
function startRankedRelay() {
  if (!relayAllowed.value || blocked.value || entering.value || l12State.room) return
  request?.abort()
  directorRanked.value = true
}

async function openCode() {
  code.value = ''
  await nextTick()
  dialog.value?.showModal()
}

async function enter(game?: WatchGame, director = false) {
  const roomCode = code.value.trim().toUpperCase()
  const signal = request?.signal
  if (entering.value || blocked.value || (!game && !/^[A-Z0-9]{6}$/.test(roomCode))) return
  if (!game) dialog.value?.close()
  entering.value = true
  try {
    if (!await props.ensureConnected() || signal?.aborted || blocked.value || l12State.room) return
    // Room state unmounts this panel. On rejection or a lost reply, allow retry.
    entryTimer = window.setTimeout(clearEntry, 8000)
    if (director && (!game || !canDirectPublic(game.mode))) { clearEntry(); return }
    if (game) spectatePublicRoom(game.ticket, director)
    else spectateRoom(roomCode)
  } catch {
    if (!signal?.aborted) error.value = '连接已中断，请刷新重试。'
  } finally {
    if (!signal?.aborted && entryTimer === undefined) clearEntry()
  }
}

watch(() => l12State.notice, notice => { if (notice) clearEntry() })
watch([() => platformState.token, () => platformState.account?.id, () => props.maintenance],
  () => { void load() }, { immediate: true })
onBeforeUnmount(reset)
</script>

<template>
  <section class="watchmain panel" aria-labelledby="watch-title">
    <div class="watchbar">
      <h2 id="watch-title">公开对局</h2>
      <div class="filters" role="group" aria-label="按模式筛选">
        <button v-for="(label, key) in labels" :key="key" :aria-pressed="mode === key"
          :disabled="blocked || entering" @click="load(1, key)">{{ label }}</button>
        <i class="hr"></i>
        <button class="refresh" aria-label="刷新列表" title="刷新列表" :disabled="blocked || entering || loading" @click="load(page)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M21 3v6h-6M21 9a9 9 0 1 0-1 8"/></svg>
        </button>
      </div>
      <button v-if="relayAllowed" class="codekey relay" :disabled="blocked || entering" @click="startRankedRelay"
        title="优先转播本赛季排名最高的选手，结束后自动接入下一桌">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m3 6 8 6-8 6Zm10 0 8 6-8 6Z"/></svg>排位连播
      </button>
      <button class="codekey" :disabled="blocked || entering" @click="openCode">
        <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="7" cy="7" r="4.5"/><path d="m10 10 11 11m-7-7 3-3m0 6 3-3"/></svg>凭码观战
      </button>
    </div>
    <div v-if="blocked || loading || error || !rows.length" class="message" role="status">
      <template v-if="!loggedIn">登录后可查看公开对局或凭码观战。<router-link to="/me">前往登录</router-link></template>
      <template v-else-if="maintenance">维护期间暂停观战。</template>
      <template v-else-if="loading">正在获取公开对局…</template>
      <template v-else-if="error">{{ error }}<button @click="load(page)">重试</button></template>
      <template v-else>暂无{{ mode === 'all' ? '' : labels[mode] }}公开对局</template>
    </div>
    <template v-else>
      <p v-if="screenHint && rows.some(game => mayDirectPublic(game.mode))" class="director-hint">{{ screenHint }}</p>
      <article v-for="game in rows" :key="game.ticket" class="w-row">
        <WatchMatchup :game="game" :catalog-by-id="catalogById" />
        <div class="w-meta">
          <strong :class="game.mode">{{ labels[game.mode] }}</strong>
          <span>第 {{ game.round }} 回合</span>
          <small title="观战人数" :aria-label="game.spectators + ' 人观战'">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M1 12Q12 -4 23 12Q12 28 1 12Z"/><circle cx="12" cy="12" r="3"/></svg>
            {{ game.spectators }}
          </small>
        </div>
        <div class="watch-actions">
        <button class="watchbtn" :aria-label="'观战 ' + game.players[0].name + ' 对阵 ' + game.players[1].name" :disabled="entering" @click="enter(game)">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M1 12Q12 -4 23 12Q12 28 1 12Z"/><circle cx="12" cy="12" r="3"/></svg>观战
        </button>
        <button v-if="canDirectPublic(game.mode)" class="watchbtn" :disabled="entering" @click="enter(game,true)">导播</button>
        </div>
      </article>
      <div class="pag">
        <span aria-live="polite">共 {{ total }} 场公开对局</span>
        <div class="page-group">
          <button class="icon" aria-label="上一页" :disabled="entering || page === 1" @click="load(page - 1)">‹</button>
          <b>{{ page }} / {{ pages }}</b>
          <button class="icon" aria-label="下一页" :disabled="entering || page >= pages" @click="load(page + 1)">›</button>
        </div>
      </div>
    </template>

    <dialog ref="dialog" aria-labelledby="watch-dialog-title" @click.self="dialog?.close()">
      <form @submit.prevent="enter()">
        <h3 id="watch-dialog-title">凭码观战</h3>
        <label class="codeform">房间码
          <input v-model.trim="code" placeholder="输入 6 位房间码" minlength="6" maxlength="6" pattern="[a-zA-Z0-9]{6}"
            required autofocus autocomplete="off" autocapitalize="characters" spellcheck="false" />
        </label>
        <div class="actions">
          <button type="button" @click="dialog?.close()">取消</button>
          <button class="watchbtn" :disabled="blocked || entering || !/^[A-Za-z0-9]{6}$/.test(code)">进入观战</button>
        </div>
      </form>
    </dialog>
  </section>
</template>

<style scoped>
.director-hint{margin:10px 0 0;color:#bfced8;line-height:1.5;font-size:14px}
.watchmain{--gold:#eaca7d;--line:#2a3943;color:#f2f0e8;padding:0 22px;border-radius:4px;background:linear-gradient(#111c25,#0d151c)}
.watchmain button,.actions button{display:inline-flex;align-items:center;justify-content:center;cursor:pointer;min-height:40px;padding:0 12px;border:1px solid #334551;border-radius:2px;background:none;color:#aabcc7;font:inherit;font-size:14px}
.watchmain button:hover:not(:disabled),.actions button:hover:not(:disabled){color:#fff;background:#ffffff0e}
.watchmain button:focus-visible,.actions button:focus-visible{outline:2px solid #55cbd2}
.watchmain button:disabled{opacity:.48;cursor:default}
.watchmain svg{fill:none;stroke:currentColor;stroke-linecap:round;stroke-linejoin:round;stroke-width:1.65;width:18px;height:18px}
.watchbar h2{margin:0;font-size:20px}
.watchbar .filters button{position:relative;border:0}
.watchbar .filters button[aria-pressed=true]{color:var(--gold);font-weight:700;box-shadow:inset 0 -2px currentColor}
.filters .hr{height:18px;border-left:1px solid #344553;margin:0 6px}
.watch-actions{display:grid;gap:4px}.watchmain .watchbtn{border-color:#96773f;background:#28241d;color:var(--gold);font-weight:700}
.ranked{color:var(--gold)}
.casual{color:#61d1d6}
.friendly{color:#ceb0ea}
.pag,.page-group,.actions{display:flex;align-items:center;gap:12px}
.pag{min-height:55px;justify-content:space-between;color:#a6bac6;font-size:12px}
.page-group b{color:#e4e2d9;font-size:14px}
.page-group .icon{width:36px;min-height:36px;font-size:23px}
.message{display:flex;gap:10px;align-items:center;justify-content:center;flex-wrap:wrap;min-height:180px;color:#acbcc5;font-size:14px}
.message a{color:var(--gold)}
dialog{width:min(410px,94vw);background:#111c25;color:#f2f0e8;border:1px solid #41505b;border-radius:8px;padding:0;margin:auto;max-height:calc(100dvh - 20px);overflow:auto}
dialog::backdrop{background:#03080dbd}
form{padding:20px 18px max(20px,env(safe-area-inset-bottom))}
form h3{font-size:19px;margin:0 0 16px}
.codeform{display:grid;gap:8px;color:#adbdc8;font-size:14px}
.codeform input{width:100%;background:#091119;color:#fff;font-size:17px;border:1px solid #41505b;border-radius:3px;padding:12px;text-transform:uppercase}
.actions{margin-top:20px;justify-content:flex-end}
.actions button{min-width:86px;min-height:44px}
@media(max-width:940px){.watchmain{padding-inline:12px}}
@media(max-width:359px){.watchmain{padding-inline:8px}}
.watchmain{box-sizing:border-box;display:block;width:100%;min-width:0}
.watchbar{display:flex;gap:15px;align-items:center;min-height:68px;border-bottom:1px solid var(--line)}
.watchbar h2{margin-right:auto;white-space:nowrap}
.watchbar .codekey{border:1px solid #776240;color:var(--gold);height:40px;min-height:40px;padding-inline:14px;gap:7px;font-size:14px;white-space:nowrap;background:#2b271e}
.watchbar .codekey svg{width:16px}
.watchbar .relay{font-weight:700;border-color:var(--gold)}
.watchbar .filters{display:flex;align-items:center;gap:4px}
.watchbar .filters .refresh{border:0;min-width:40px;min-height:40px;padding-inline:8px}
.w-row{display:grid;grid-template-columns:minmax(0,1fr) minmax(228px,25%) 94px;align-items:center;gap:22px;padding:14px 0;border-bottom:1px solid #293740}
.w-meta{display:grid;grid-template-columns:1fr 1.32fr .9fr;align-items:center;font-variant-numeric:tabular-nums;white-space:nowrap;gap:6px}
.w-meta strong{font-weight:600;font-size:14px}
.w-meta span,.w-meta small{font-size:14px;color:#b6c4cf}
.w-meta small{display:inline-flex;gap:6px;align-items:center;justify-content:flex-end}
.w-meta svg{width:16px;height:16px}
.w-row .watchbtn{min-height:44px;padding:0 12px;gap:7px;white-space:nowrap}
.watchbtn svg{width:16px}
@media(max-height:825px) and (min-width:761px){
 .watchbar{min-height:59px}
.w-row{padding:12px 0}
}
@media(max-width:1110px){
 .w-row{grid-template-columns:minmax(0,1fr) 193px 80px;gap:16px}
 .w-meta strong,.w-meta small,.w-meta span{font-size:13px}
 .w-row .watchbtn{padding-inline:7px}
}
@media(min-width:711px) and (max-width:940px){
 .w-row{grid-template-columns:minmax(0,1fr) 96px 73px;gap:12px}
 .w-meta{display:flex;flex-wrap:wrap;gap:2px 7px}
 .w-meta strong{width:100%}
.w-meta span,.w-meta small{font-size:12px}
 .watchbar{gap:8px;min-height:55px}
.watchbar .filters{width:auto;margin:0}
 .watchbar .codekey{padding-inline:9px}
 .watchbar .filters button{padding-inline:6px;min-width:40px}
}
@media(max-width:710px){
 .watchbar{display:grid;grid-template-columns:1fr auto;gap:1px 8px;padding-top:7px;align-items:center}
 .watchbar h2{font-size:17px}
 .watchbar .codekey{grid-area:1/2;min-height:40px;height:40px;padding-inline:10px;font-size:13px}
 .watchbar .filters{grid-column:1/-1;width:100%;margin:0;gap:3px}
 .watchbar .filters button{min-width:39px;min-height:43px;padding-inline:7px;font-size:13px}
 .watchbar .filters .hr{display:none}
 .watchbar .filters .refresh{margin-left:auto;justify-self:end}
 .w-row{grid-template-columns:minmax(0,1fr) 71px;gap:6px 8px;padding:10px 0}
 .w-meta{display:flex;align-items:center;gap:15px}
 .w-meta strong,.w-meta span,.w-meta small{font-size:12px}
 .w-row .watchbtn{min-height:40px;font-size:13px;padding:0 6px;gap:5px}
 .watchmain .pag{height:56px}
 .watchmain .page-group{gap:8px}
 .watchmain .page-group .icon{height:40px;width:40px}
 dialog[open]:has(.codeform){width:100%;max-width:none;margin:auto 0 0;border-radius:13px 13px 0 0}
}
@media(max-width:359px){
.w-meta{gap:9px}
.w-row{grid-template-columns:minmax(0,1fr) 64px}
.watchmain .page-group{gap:4px}
.watchmain .page-group b{font-size:12px}}
@media(max-height:560px) and (min-width:711px){
 .w-row{padding:6px 0}
.watchbar{min-height:48px}
 .watchbar .filters{width:auto;gap:4px}
.w-meta{font-size:12px}
}
@media(max-width:390px){.w-row{padding-block:8px}
.w-row .watchbtn{min-height:44px}
.watchbar .codekey{min-height:44px}}
@media(max-width:710px){dialog[open]:has(.codeform){bottom:0;top:auto}}
</style>
