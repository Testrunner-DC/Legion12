<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'
import { adminApi, hasPermission, platformState, type PlatformAccount } from '@/l12/platform'
import type { AdminRiskAction } from './useAdminRiskAction'

const props = defineProps<{
  account: PlatformAccount
  request: (action: AdminRiskAction) => void
  inDrawer?: boolean
}>()
const emit = defineEmits<{ saved: [message: string] }>()
const role = defineModel<string>('role', { required: true })
const reason = defineModel<string>('reason', { default: '' })
const validation = ref('')
const changed = computed(() => role.value !== props.account.role)
const protectedAccount = computed(() => props.account.username === 'Admin' || props.account.id === platformState.account?.id)
const canRole = computed(() => hasPermission('admin.accounts.roles.write'))
const canStatus = computed(() => hasPermission('admin.accounts.status.write'))
let disposed = false
onBeforeUnmount(() => { disposed = true })

function submit(identity: boolean) {
  const account = props.account
  const { id, username, permissionVersion: version, disabled } = account
  const next = role.value
  const comment = reason.value.trim()
  const disable = !disabled
  const allowed = () => !disposed && props.account === account && !protectedAccount.value &&
    (identity ? canRole.value && changed.value && !reason.value && (next === 'player' || next === 'admin')
      : canStatus.value && !changed.value)
  if (!allowed()) return
  if (!identity && !comment) { validation.value = '请填写状态变更理由'; return }
  validation.value = ''
  props.request({
    review: { id, reason: identity ? undefined : comment }, allowed,
    inputs: () => [props.account, props.account.id, props.account.username, props.account.permissionVersion,
      props.account.role, props.account.disabled, role.value, reason.value],
    title: identity ? '确认账号身份变更' : disable ? '禁用账号' : '启用账号', target: username, targetLabel: '账号',
    impact: identity ? next === 'admin' ? '账号会立即获得全部管理员权限。' : '账号会立即失去管理员权限。'
      : disable ? '账号将停止登录，全部有效会话立即失效。' : '账号将恢复登录资格，旧会话不会恢复。',
    confirmLabel: identity ? '确认变更' : disable ? '确认禁用' : '确认启用',
    severity: !identity && disable ? 'danger' : 'warning',
    run: async () => {
      if (!allowed()) return
      if (identity) {
        await adminApi.setRole(id, next as 'player' | 'admin', version)
        if (allowed()) emit('saved', '身份已更新并写入审计')
      } else {
        const result = await adminApi.setAccountStatus(id, disable, comment, version)
        if (allowed()) {
          reason.value = ''
          emit('saved', '账号状态已更新并写入审计' + (result?.revokedSessions ? '，撤销 ' + result.revokedSessions + ' 个会话' : ''))
        }
      }
    },
  })
}
</script>

<template>
  <div class="access" :class="{ drawer: inDrawer }">
    <div class="identity">
      <label v-if="canRole">长期身份<select v-model="role" :disabled="protectedAccount || !!reason">
        <option value="player">玩家</option><option value="admin">管理员</option>
      </select></label>
      <span v-else>长期身份 · {{ account.role === 'admin' ? '管理员' : '玩家' }}</span>
      <button v-if="canRole" :disabled="protectedAccount || !changed" @click="submit(true)">保存身份</button>
    </div>
    <small v-if="protectedAccount">根管理员和本人账号受保护，不能在此更改身份或状态。</small>
    <small v-else-if="changed">请先保存身份或恢复原身份，再执行其他操作。</small>
    <small v-else-if="reason">清空理由后可编辑身份。</small>
    <div class="actions">
      <label v-if="canStatus || (inDrawer && (canRole || hasPermission('tournaments.manage')))">操作理由
        <input v-model="reason" :disabled="changed" maxlength="500" :placeholder="inDrawer ? canRole && account.role === 'player' ? '导播变更必填，最多 500 字' : '操作理由，最多 500 字' : '状态变更会写入审计'" @input="validation = ''"/>
      </label>
      <span v-if="validation" role="alert">{{ validation }}</span>
      <slot name="qualifications"/>
      <button v-if="canStatus" :disabled="protectedAccount || changed" @click="submit(false)">{{ account.disabled ? '启用' : '禁用' }}{{ inDrawer ? '' : '账号' }}</button>
      <slot/>
    </div>
  </div>
</template>

<style scoped>
.access,.identity,.actions,label{display:grid;gap:10px;min-width:0}
.identity,.actions{grid-template-columns:repeat(2,minmax(0,1fr));align-items:end}
.actions label,.actions span{grid-column:1/-1}
label,small{color:#b6cad8}small{font-size:14px}
button,select,input{min-height:40px;box-sizing:border-box;min-width:0;width:100%;padding:8px 10px;border:1px solid #526675;background:#101b26;color:#f3f5f7;font:inherit}
button:disabled,select:disabled,input:disabled{opacity:.55}
[role=alert]{color:#ffbdae}
@media(max-width:420px){.access:not(.drawer) .identity,.access:not(.drawer) .actions{grid-template-columns:minmax(0,1fr)}}
</style>
