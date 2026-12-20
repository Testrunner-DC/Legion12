<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { loadOfficialPresetDecks, type DeckCard, type OfficialL12PresetDeck } from '@/l12/decks'
import {
  type RankedBroadcast,
  type RankedConfig,
  type SeasonDefinitionDraft,
} from '@/l12/platform'
import ConstructionRuleEditor from './ConstructionRuleEditor.vue'
import DisasterPoolPicker from './DisasterPoolPicker.vue'
import PagedCollection from './PagedCollection.vue'

const props = defineProps<{
  slot: 'current' | 'next'
  section: 'season' | 'ranked' | 'construction'
  cards: DeckCard[]
  broadcasts: RankedBroadcast[]
  original: SeasonDefinitionDraft
  canWrite: boolean
}>()
const emit = defineEmits<{ deleteBroadcast: [id: string] }>()
const draft = defineModel<SeasonDefinitionDraft>({ required: true })
const ranked = computed(() => draft.value.configuration.ranked)
const presetDecks = computed({
  get: () => draft.value.configuration.defaultPresetDeckIds.join('\n'),
  set: value => { draft.value.configuration.defaultPresetDeckIds = lines(value) },
})
const presets = ref<Pick<OfficialL12PresetDeck, 'masterId'|'name'>[]>([])
const presetError = ref('')
const readingPresets = ref(false)
async function loadPresets() {
  if (readingPresets.value || presets.value.length) return
  readingPresets.value = true
  presetError.value = ''
  try {
    presets.value = (await loadOfficialPresetDecks()).map(({ masterId, name }) => ({ masterId, name }))
    if (!presets.value.length) presetError.value = '官方预组目录为空，已保留原选择。'
  } catch { presetError.value = '无法读取官方预组，已保留原选择。' }
  finally { readingPresets.value = false }
}
watch(() => props.section, section => { if (section === 'construction') void loadPresets() }, { immediate: true })
const selectedDecks = computed(() => draft.value.configuration.defaultPresetDeckIds)
const unknownDecks = computed(() => selectedDecks.value.filter(id => !presets.value.some(p => p.masterId === id)))
const officialCount = computed(() => presets.value.filter(p => !selectedDecks.value.length || selectedDecks.value.includes(p.masterId)).length)
const placementMaximumLimit = computed(() => Math.max(0, (ranked.value.factions[0]?.tiers[2]?.minimum ?? 30000) - 1))
const sharedTierFields = [
  { key: 'minimum', label: '七曜门槛' }, { key: 'baseDelta', label: '基础胜负' },
  { key: 'winStreakCap', label: '连胜上限' }, { key: 'lossProtectionCap', label: '连败保护' },
  { key: 'ratingGapCap', label: '差值修正' }, { key: 'streakTerminationReward', label: '终结连胜' },
] as const
type SharedTierKey = typeof sharedTierFields[number]['key']
const tierMismatch = computed(() => {
  const factions = ranked.value.factions
  const base = factions[0]?.tiers ?? []
  return factions.some(faction => faction.tiers.length !== base.length || faction.tiers.some((tier, index) =>
    sharedTierFields.some(field => tier[field.key] !== base[index]?.[field.key])))
})

function lines(value: string) {
  return value.split(/\r?\n/).map(item => item.trim()).filter(Boolean)
}
function updateTier(index: number, key: SharedTierKey, event: Event) {
  const value = (event.target as HTMLInputElement).valueAsNumber
  if (!Number.isSafeInteger(value) || value < 0) return
  for (const faction of ranked.value.factions) if (faction.tiers[index]) faction.tiers[index]![key] = value
}
function normalizeTiers(sourceIndex: number) {
  const source = ranked.value.factions[sourceIndex]?.tiers
  if (!source || ranked.value.factions.some(faction => faction.tiers.length !== source.length)) return
  for (const faction of ranked.value.factions) faction.tiers.forEach((tier, index) => {
    for (const field of sharedTierFields) tier[field.key] = source[index]![field.key]
  })
}
function toggleSeasonEnd(event: Event) {
  draft.value.endsAt = (event.target as HTMLInputElement).checked
    ? undefined
    : new Date(Date.now() + 90 * 24 * 60 * 60 * 1000).toISOString().slice(0, 16)
}
function rankedTimeError(config: RankedConfig) {
  const timing = config.timeControl
  if (Object.values(timing).some(value => !Number.isSafeInteger(value))) return '排位时限必须填写整数秒数'
  if (timing.totalTimeSeconds < 300 || timing.totalTimeSeconds > 7200) return '总操作时限需为 300–7200 秒'
  if (timing.operationTimeSeconds < 15 || timing.operationTimeSeconds > 900 || timing.operationTimeSeconds > timing.totalTimeSeconds) return '单次操作时限需为 15–900 秒，且不得超过总操作时限'
  if (timing.reconnectGraceSeconds < 15 || timing.reconnectGraceSeconds > 900) return '断线重连宽限需为 15–900 秒'
  if ([timing.disasterDecisionSeconds, timing.mulliganDecisionSeconds].some(value => value < 10 || value > 300)) return '天灾选择与手牌调度时限均需为 10–300 秒'
  return ''
}
const timingError = computed(() => rankedTimeError(ranked.value))
</script>

<template>
  <div class="season-editor" :data-ui-contract="slot === 'current' ? 'current-season' : 'next-season'" data-current-contract="current-season" data-next-contract="next-season">
    <template v-if="section === 'season'">
      <fieldset>
        <legend>{{ slot === 'current' ? '当前赛季' : '下赛季草稿' }}</legend>
        <label>赛季 ID<input v-model="draft.seasonId" :readonly="slot === 'current'"/></label>
        <label>名称<input v-model="draft.name"/></label>
        <label>开始时间<input v-model="draft.startsAt" type="datetime-local" :readonly="slot === 'current'"/></label>
        <label>结束时间<input v-model="draft.endsAt" type="datetime-local" :disabled="!draft.endsAt"/></label>
        <label class="toggle-row wide"><span><b>不设置结束时间</b><small>赛季持续有效，直到管理员设置结束时间。</small></span><input type="checkbox" :checked="!draft.endsAt" @change="toggleSeasonEnd"/></label>
      </fieldset>
      <fieldset><legend>赛季天灾池</legend><DisasterPoolPicker v-model="draft.configuration.disasterPool.cardIds" class="wide" :cards="cards" locked-id="S01-DS10"/><span class="locked-note wide">湮灭固定公开并锁定在最后一张。</span></fieldset>
    </template>

    <template v-else-if="section === 'construction'">
      <fieldset class="wide"><legend>构筑规则 · {{ draft.seasonId }} · {{ draft.configuration.cardRestrictions.length }} 项</legend><p class="wide field-help">选择卡牌后可勾选通用规则的例外，或为多位主宰设置相同上限。专属规则优先。</p><ConstructionRuleEditor :key="slot" v-model="draft.configuration.cardRestrictions" class="wide" :cards="cards"/></fieldset>
      <fieldset class="wide"><legend>新账号默认预组</legend>
        <p v-if="readingPresets" role="status">正在读取官方预组…</p>
        <p v-else-if="presetError" role="alert">{{ presetError }} <button type="button" @click="loadPresets">重试</button></p>
        <template v-else>
          <p class="wide field-help">新账号初始化 · {{ selectedDecks.length ? '匹配 ' + officialCount + ' 套' : '未指定，加载全部 ' + officialCount + ' 套' }} · 已有牌库保持不变。</p>
          <div class="wide presets">
            <label v-for="item in presets" :key="item.masterId + item.name" class="toggle-row">
              <input v-model="draft.configuration.defaultPresetDeckIds" type="checkbox" :value="item.masterId"/>
              <span>{{ item.name }} · {{ item.masterId }}</span>
            </label>
          </div>
          <p v-if="unknownDecks.length" role="alert">目录外的原编号仍保留 · {{ unknownDecks.join('、') }}</p>
        </template>
        <details class="wide"><summary>高级 · 批量编辑编号</summary>
          <label>每行一个官方预组的主宰卡号<textarea v-model="presetDecks" rows="4"/></label>
        </details>
      </fieldset>
    </template>

    <template v-else>
      <p class="wide field-help">{{ slot === 'current' ? '当前赛季保存后，新开对局使用更新后的配置。' : '只修改下赛季草稿，切季后生效。' }} 数值下方显示变更前的值。</p>
      <fieldset class="wide"><legend>五段位共同规则</legend><p v-if="tierMismatch" class="wide notice" role="alert">历史配置存在不同派系的段位数值差异。请确认来源后统一，系统不会静默覆盖。</p><div v-if="tierMismatch" class="wide"><button v-for="(faction,index) in ranked.factions" :key="faction.id" type="button" @click="normalizeTiers(index)">以{{ faction.name }}的数值统一</button></div>
        <div class="wide tiers" tabindex="0" aria-label="五段位七曜参数横向对照">
          <table><thead><tr><th>参数</th><th v-for="(tier,i) in ranked.factions[0]?.tiers" :key="i">第 {{ i + 1 }} 段位</th></tr></thead>
            <tbody><tr v-for="faction in ranked.factions" :key="faction.id">
              <th>{{ faction.name }}名称</th><td v-for="(tier,i) in faction.tiers" :key="i">
                <input :aria-label="faction.name+'第'+(i+1)+'段位名称'" v-model="tier.name"/>
              </td>
            </tr><tr v-for="field in sharedTierFields" :key="field.key">
              <th>{{ field.label }}</th><td v-for="(tier,i) in ranked.factions[0]?.tiers" :key="i">
                <input :value="tier[field.key]" type="number" min="0" :aria-label="'第'+(i+1)+'段位'+field.label" :disabled="tierMismatch || Boolean(ranked.pendingGradient)" @input="updateTier(i,field.key,$event)"/>
                <small v-if="original.configuration.ranked.factions[0]?.tiers[i]?.[field.key] !== tier[field.key]">原 {{ original.configuration.ranked.factions[0]?.tiers[i]?.[field.key] ?? '—' }}</small>
              </td>
            </tr></tbody>
          </table>
        </div>
        <p v-if="tierMismatch" class="wide">上表展示首个派系数值。按下方各派系参数核对后再统一。</p>
        <div v-if="tierMismatch" class="wide"><p v-for="faction in ranked.factions" :key="faction.id">{{ faction.name }} · {{ faction.tiers.map(tier => sharedTierFields.map(field => tier[field.key]).join('/')).join(' · ') }}</p></div>
      </fieldset>
      <fieldset v-if="ranked.pendingGradient" class="wide" data-ui-contract="pending-ranked-gradient"><legend>下赛季待生效梯度</legend><p class="wide field-help">离开赛季 {{ ranked.pendingGradient.afterSeasonId }} 时一次性生效；隐藏匹配分不会重置。</p></fieldset>
      <fieldset><legend>定级与广播</legend><label>定级场次<input v-model.number="ranked.placementMatches" type="number" min="1" max="20"/></label><label>定级七曜上限<input v-model.number="ranked.placementMaximum" type="number" min="0" :max="placementMaximumLimit"/><small>须低于第三段门槛，当前最多 {{ placementMaximumLimit }}</small></label><label class="toggle-row wide"><span><b>启用排位快讯</b><small>总开关关闭后不再生成新的排位广播。</small></span><input v-model="ranked.broadcastEnabled" type="checkbox"/></label></fieldset>
      <fieldset class="wide ranked-time-control" data-ui-contract="ranked-time-control-config"><legend>排位用时</legend><p class="wide field-help">单位均为秒；当前槽保存后只影响新对局，下赛季槽仅保存草稿。</p><label>总操作时限<input v-model.number="ranked.timeControl.totalTimeSeconds" type="number" min="300" max="7200"/></label><label>单次操作时限<input v-model.number="ranked.timeControl.operationTimeSeconds" type="number" min="15" max="900"/></label><label>断线重连宽限<input v-model.number="ranked.timeControl.reconnectGraceSeconds" type="number" min="15" max="900"/></label><label>天灾禁选／选择<input v-model.number="ranked.timeControl.disasterDecisionSeconds" type="number" min="10" max="300"/></label><label>手牌调度<input v-model.number="ranked.timeControl.mulliganDecisionSeconds" type="number" min="10" max="300"/></label><p v-if="timingError" class="wide notice" role="alert">{{ timingError }}</p></fieldset>
      <details class="wide"><summary>派系与称号</summary>
      <fieldset v-for="faction in ranked.factions" :key="faction.id" class="wide"><legend>{{ faction.name }}派系</legend><label>显示名称<input v-model="faction.name"/></label><label>主题色<input v-model="faction.color" type="color"/></label><label>最高段位第一名称号<input v-model="faction.firstTitle"/></label><label>最高段位第二至五名称号<input v-model="faction.topFiveTitle"/></label></fieldset>
      <fieldset class="wide"><legend>主宰最强玩家称号</legend><div class="wide ranked-master-title-grid"><PagedCollection :items="ranked.masterTitles" v-slot="{items}"><label v-for="master in items" :key="master.masterId"><span>{{ master.masterName }}<small>{{ master.masterId }}</small></span><input v-model="master.title" :aria-label="`${master.masterName}最强玩家称号`"/></label></PagedCollection></div></fieldset>
      </details>
      <details class="wide"><summary>广播规则</summary>
      <fieldset class="wide" data-ui-contract="ranked-broadcast-config"><legend>排位广播规则</legend><p class="wide field-help">设置只影响下一条广播；当前正在播放的广播不会被中断。</p><label>单条显示时长（秒）<input v-model.number="ranked.broadcast.displaySeconds" type="number" min="5" max="120"/></label><label>进入大厅后延迟（秒）<input v-model.number="ranked.broadcast.lobbyDelaySeconds" type="number" min="0" max="120"/></label><label>两条广播间隔（秒）<input v-model.number="ranked.broadcast.intervalSeconds" type="number" min="3" max="600"/></label><label>连胜广播门槛<input v-model.number="ranked.broadcast.winStreakThreshold" type="number" min="2" max="100"/></label><label>终结连胜门槛<input v-model.number="ranked.broadcast.streakEndedThreshold" type="number" min="2" max="100"/></label><label>最低段位<select v-model.number="ranked.broadcast.minimumTierIndex"><option v-for="(tier,index) in ranked.factions[0]?.tiers" :key="index" :value="index">第 {{ index + 1 }} 段 · {{ tier.name }}</option></select></label><label class="toggle-row"><span><b>连胜</b></span><input v-model="ranked.broadcast.winStreakEnabled" type="checkbox"/></label><label class="toggle-row"><span><b>终结连胜</b></span><input v-model="ranked.broadcast.streakEndedEnabled" type="checkbox"/></label><label class="toggle-row"><span><b>最高段位晋升</b></span><input v-model="ranked.broadcast.highestTierEnabled" type="checkbox"/></label><label class="toggle-row"><span><b>派名称号</b></span><input v-model="ranked.broadcast.factionTitleEnabled" type="checkbox"/></label><label class="toggle-row"><span><b>最强主宰称号</b></span><input v-model="ranked.broadcast.masterTitleEnabled" type="checkbox"/></label></fieldset>
      </details>
      <details v-if="slot === 'current'" class="wide"><summary>当前运行快讯 · {{ broadcasts.length }} 条</summary>
      <fieldset v-if="slot === 'current'" class="wide runtime-broadcasts"><legend>近期排位快讯</legend><p class="wide field-help">这是当前运行态数据，不属于赛季定义草稿。</p><PagedCollection :items="broadcasts" v-slot="{items}"><article v-for="item in items" :key="item.id" class="broadcast-row"><span>{{ item.message }}<small>{{ new Date(item.createdAt).toLocaleString() }}</small></span><button v-if="canWrite" @click="emit('deleteBroadcast',item.id)">删除</button></article></PagedCollection><span v-if="!broadcasts.length">暂无排位快讯</span></fieldset>
      </details>
    </template>
  </div>
</template>

<style scoped>
.season-editor summary{cursor:pointer;padding:10px;background:#16222b;color:#e3ca84}
.season-editor .tiers{overflow:auto;max-width:100%;min-width:0}
.tiers table{width:100%;min-width:660px;border-collapse:collapse;table-layout:fixed}
.tiers th,.tiers td{padding:4px;border:1px solid #36434a;font-variant-numeric:tabular-nums}
.tiers th{color:#c5d3d7;background:#15212a}.tiers th:first-child{position:sticky;left:0;z-index:1}
.tiers small{display:block;color:#f3d287}
.presets{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(220px,100%),1fr));gap:8px}
.presets .toggle-row{justify-content:flex-start;overflow-wrap:anywhere}
.season-editor{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px;min-width:0;max-width:100%}.season-editor fieldset{box-sizing:border-box;display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;align-content:start;min-width:0;max-width:100%;border:1px solid #334049;padding:14px}.season-editor legend{max-width:100%;padding:0 6px;color:#e0c36e;font-weight:900;white-space:normal;overflow-wrap:anywhere}.season-editor label{display:flex;min-width:0;flex-direction:column;gap:6px;color:#b5bfc3;font-size:14px}.season-editor input,.season-editor select,.season-editor textarea,.season-editor button{box-sizing:border-box;max-width:100%;min-height:44px;border:1px solid #4c5961;background:#080e13;color:#fff;font:700 14px 'Microsoft YaHei';padding:9px}.season-editor input,.season-editor select,.season-editor textarea{width:100%;min-width:0}.wide{grid-column:1/-1}.field-help{margin:0;color:#8f9da3!important;overflow-wrap:anywhere}.locked-note{color:#e3c76e!important}.toggle-row{display:flex!important;min-width:0;flex-direction:row!important;align-items:center;justify-content:space-between;padding:8px;border:1px solid #2f3b42}.toggle-row span{display:flex;min-width:0;flex-direction:column}.toggle-row input{width:auto}.notice{color:#ffc8ce!important}.ranked-shared-tiers{display:grid;grid-template-columns:1fr;gap:16px}.ranked-shared-tiers article{min-width:0;padding:18px;border:1px solid #44515b;background:#0a1117}.ranked-shared-tiers h3{margin:0 0 14px}.tier-name-fields,.tier-number-fields{display:grid;grid-template-columns:repeat(auto-fit,minmax(160px,1fr));gap:12px;margin-top:12px}.ranked-master-title-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px}.ranked-master-title-grid label{display:grid;grid-template-columns:minmax(0,1fr) minmax(150px,1fr);align-items:center;gap:8px;padding:9px;border:1px solid #303c43;background:#0a1117}.ranked-master-title-grid small{display:block;overflow-wrap:anywhere}.broadcast-row{display:grid;grid-template-columns:minmax(0,1fr) auto;align-items:center;gap:8px;padding:8px;border-bottom:1px solid #303c43}.broadcast-row span,.broadcast-row small{display:block;min-width:0;overflow-wrap:anywhere}
@media(max-width:1100px){.season-editor{grid-template-columns:1fr}.ranked-master-title-grid{grid-template-columns:1fr 1fr}}@media(max-width:650px){.season-editor,.season-editor fieldset{grid-template-columns:1fr}.wide{grid-column:auto}.season-editor fieldset{padding:10px}.ranked-master-title-grid{grid-template-columns:1fr}.ranked-master-title-grid label,.broadcast-row{grid-template-columns:1fr}.toggle-row{align-items:flex-start;gap:8px}}
@media(max-width:650px){.season-editor :deep(.pool-picker){box-sizing:border-box;width:100%;min-width:0;max-width:100%}.season-editor :deep(.pool-picker>header){min-width:0;max-width:100%;flex-wrap:wrap}.season-editor :deep(.pool-picker>header input){width:100%;min-width:0;flex-basis:100%}.season-editor :deep(.pool-picker>header span){max-width:100%;white-space:normal;overflow-wrap:anywhere}.season-editor :deep(.pool-grid){min-width:0;max-width:100%;grid-template-columns:repeat(auto-fill,minmax(min(100%,132px),1fr))}}
</style>
