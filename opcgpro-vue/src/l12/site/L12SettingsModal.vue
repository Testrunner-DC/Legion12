<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { battleCardMode, cardModeSessionOnly, setBattleCardMode } from '@/l12/game/battleCardDisplay'
import { battleOrientation } from '@/l12/mobileViewport'
import { audioPreferences } from '@/l12/audioPreferences'
import {
  browserNotificationState,
  refreshBrowserNotificationState,
  toggleBrowserNotificationsFromUserGesture,
} from '@/l12/notifications/browserNotifications'
import { focusDialog, handleDialogKeydown } from './bugFeedbackEntry'

const emit = defineEmits<{ close: []; feedback: [] }>()
const modal = ref<HTMLElement | null>(null)
const notificationActive = computed(() => browserNotificationState.enabled && browserNotificationState.permission === 'granted')
const notificationActionDisabled = computed(() => browserNotificationState.requesting
  || (!browserNotificationState.enabled && (browserNotificationState.status === 'unsupported'
    || browserNotificationState.status === 'insecure'
    || browserNotificationState.status === 'denied')))
const notificationPermissionLabel = computed(() => ({
  unsupported: '浏览器不支持',
  insecure: '需要安全连接',
  default: '尚未请求',
  denied: '已被浏览器拒绝',
  granted: '已获授权',
})[browserNotificationState.status])
const notificationActionLabel = computed(() => {
  if (browserNotificationState.requesting) return '等待浏览器确认'
  if (browserNotificationState.enabled) return '关闭此浏览器通知'
  if (browserNotificationState.status === 'denied') return '请在浏览器设置中授权'
  if (browserNotificationState.status === 'unsupported') return '当前浏览器不支持'
  if (browserNotificationState.status === 'insecure') return '当前连接不可用'
  return '开启此浏览器通知'
})

function onKeydown(event: KeyboardEvent) {
  handleDialogKeydown(event, modal.value, () => emit('close'))
}

onMounted(() => {
  refreshBrowserNotificationState()
  focusDialog(modal.value)
})
</script>

<template>
  <section ref="modal" class="l12-settings-modal" data-ui-contract="l12-settings-all-features" role="dialog" aria-modal="true" aria-labelledby="l12-settings-title" @keydown="onKeydown">
    <header><div><h2 id="l12-settings-title">设置</h2><small aria-hidden="true">SETTINGS</small></div><button aria-label="关闭设置" @click="emit('close')">×</button></header>
    <div class="settings-grid">
      <label class="setting-row"><span><b>卡牌显示</b><small>图鉴、牌库和对战共用</small></span><select v-model="audioPreferences.cardSize" aria-label="卡牌显示"><option value="auto">自动</option><option value="small">小</option><option value="medium">中</option><option value="large">大</option></select></label>
      <div class="setting-row card-mode-setting">
        <span><b>对战卡图</b><small id="card-mode-hint">跟随布局时，移动布局用短卡图，宽屏用完整卡图。详情始终显示完整卡图。</small>
          <small v-if="cardModeSessionOnly" role="status">浏览器无法保存，本次选择仅在当前页面生效。</small>
        </span>
        <div class="card-mode-controls">
          <select v-model="battleCardMode" aria-label="对战卡图" aria-describedby="card-mode-hint">
            <option value="auto">跟随布局</option>
            <option value="full">完整卡图</option>
            <option value="short">短卡图</option>
          </select>
          <button type="button" class="card-mode-reset" aria-label="恢复完整卡图" @click="setBattleCardMode('full')">重置</button>
        </div>
      </div>
      <label class="setting-row"><span><b>正文文字</b><small>卡牌、询问及对局记录正文，不改变卡图</small></span><select v-model="audioPreferences.fontSize" aria-label="正文文字"><option value="standard">标准</option><option value="large">较大</option><option value="extra-large">更大</option></select></label>
      <label class="setting-row"><span><b>移动布局</b><small>自动适配可用空间</small></span><select v-model="audioPreferences.mobileLayout" aria-label="移动布局"><option value="auto">自动适配</option><option value="on">始终启用</option><option value="off">使用宽屏布局</option></select></label>
      <label class="setting-row">
        <span><b>对战方向</b><small>{{ audioPreferences.mobileLayout === 'off' ? '启用移动布局后生效' : '移动布局专用，仅本机' }}</small></span>
        <select v-model="battleOrientation" aria-label="对战方向" :disabled="audioPreferences.mobileLayout === 'off'">
          <option value="landscape">横屏</option>
          <option value="portrait">竖屏</option>
          <option value="auto">跟随屏幕</option>
        </select>
      </label>
      <label class="setting-row"><span><b>对局动画</b><small>保留公开与结算信息</small></span><select v-model="audioPreferences.animation" aria-label="对局动画"><option value="off">关闭</option><option value="fast">快速</option><option value="standard">标准</option></select></label>
      <div class="setting-row"><span><b>游戏音乐</b><small>官网与对局音乐平滑切换</small></span><div class="audio-setting"><label class="volume-control"><span class="sr-only">音乐音量</span><input v-model.number="audioPreferences.musicVolume" aria-label="音乐音量" :aria-valuetext="Math.round(audioPreferences.musicVolume * 100) + '%'" :disabled="!audioPreferences.musicEnabled" type="range" min="0" max="1" step="0.01"/><output>{{ Math.round(audioPreferences.musicVolume * 100) }}%</output></label><button type="button" class="toggle" aria-label="游戏音乐" :aria-pressed="audioPreferences.musicEnabled" :class="{ on: audioPreferences.musicEnabled }" @click="audioPreferences.musicEnabled = !audioPreferences.musicEnabled">{{ audioPreferences.musicEnabled ? '已开启' : '已关闭' }}</button></div></div>
      <div class="setting-row"><span><b>游戏音效</b><small>卡牌、战斗、回合与系统提示</small></span><div class="audio-setting"><label class="volume-control"><span class="sr-only">音效音量</span><input v-model.number="audioPreferences.sfxVolume" aria-label="音效音量" :aria-valuetext="Math.round(audioPreferences.sfxVolume * 100) + '%'" :disabled="!audioPreferences.sfxEnabled" type="range" min="0" max="1" step="0.05"/><output>{{ Math.round(audioPreferences.sfxVolume * 100) }}%</output></label><button type="button" class="toggle" aria-label="游戏音效" :aria-pressed="audioPreferences.sfxEnabled" :class="{ on: audioPreferences.sfxEnabled }" @click="audioPreferences.sfxEnabled = !audioPreferences.sfxEnabled">{{ audioPreferences.sfxEnabled ? '已开启' : '已关闭' }}</button></div></div>
      <div class="setting-row"><span><b>网页通知</b><small>仅限此浏览器。只在页面仍打开且隐藏或失焦时显示；页面关闭后普通网页不能继续提醒，也不会显示聊天正文等私人内容。</small></span><div class="notification-setting"><small>权限：{{ notificationPermissionLabel }}</small><button type="button" class="toggle" :class="{ on: notificationActive }" :disabled="notificationActionDisabled" @click="toggleBrowserNotificationsFromUserGesture()">{{ notificationActionLabel }}</button></div></div>
      <div class="setting-row feedback-setting"><span><b>问题反馈</b><small>附带当前页面和对局诊断信息</small></span><button type="button" class="feedback-entry" @click="emit('feedback')">反馈 Bug</button></div>
      <slot name="actions" />
    </div>
    <p class="setting-note">设置即时生效。对战卡图、对战方向和网页通知不会跨设备同步。登录后，其他偏好随账号保存。</p>
  </section>
</template>

<style scoped>
.l12-settings-modal {
  --settings-pad:clamp(14px,3vw,24px);
  box-sizing:border-box;
  width:min(610px,94vw);
  max-height:min(720px,90vh);
  max-height:min(720px,90dvh);
  overflow:auto;
  overscroll-behavior:contain;
  scroll-padding-block:70px 12px;
  padding:0 var(--settings-pad) max(16px,env(safe-area-inset-bottom));
  border:1px solid #74989e45;
  border-top-color:#95c8c878;
  background:linear-gradient(110deg,#142129,#0c141b 72%);
  box-shadow:0 24px 70px #000a;
  color:#f2f0e9;
  font-family:'Microsoft YaHei','微软雅黑',system-ui,sans-serif;
}
.l12-settings-modal>header {
  position:sticky;top:0;z-index:2;
  display:flex;align-items:center;justify-content:space-between;
  padding-block:9px;
  background:linear-gradient(110deg,#142129,#0d171e);
  border-bottom:1px solid #87c9c85c;
}
header>div { display:flex;gap:12px;align-items:baseline }
header small { color:#76caca;font:700 11px monospace;letter-spacing:.16em }
h2 { margin:0;font-size:22px;line-height:1.3 }
header button {
  width:34px;height:34px;padding:0;
  color:#d0dedd;background:transparent;border:0;
  font-size:24px;line-height:1;
}
header button:hover { color:#fff;background:#c4e4e412 }
.settings-grid { display:grid;grid-template-columns:minmax(0,1fr);container-type:inline-size }
.setting-row {
  display:grid;grid-template-columns:minmax(0,1fr) minmax(196px,44%);
  align-items:center;gap:16px;min-width:0;
  padding:7px 0;border:0;border-bottom:1px solid #b2d8d817;
  color:inherit;font-size:15px;line-height:1.45;
}
.setting-row>span,.setting-row>span b,.setting-row>span small { display:block }
.setting-row>span small,.setting-note,.notification-setting>small { font-size:13px;line-height:1.5;color:#a2b3bb }
.setting-row>span small { margin-top:3px;text-wrap:pretty }
.setting-row:has(+ .setting-row .audio-setting):not(:has(.audio-setting)),
.setting-row:has(+ .setting-row .notification-setting) { border-bottom-color:#76caca50 }
.setting-row select,.toggle,.card-mode-reset,.feedback-entry {
  box-sizing:border-box;
  min-width:0;max-width:100%;min-height:42px;
  padding:7px 10px;
  font:inherit;font-size:14px;font-weight:700;
  border:1px solid #4c646f;
  background:#0a1219;color:#f0f4f2;
}
.setting-row select { width:100%;color-scheme:dark }
.card-mode-controls { display:grid;grid-template-columns:minmax(0,1fr) auto;gap:8px }
.card-mode-setting [role=status] { color:#f0d292 }
.setting-row :is(button,select):enabled:hover { border-color:#85babc }
.l12-settings-modal :is(button,input,select):focus-visible { outline:2px solid #72dcde;outline-offset:2px }
.toggle.on { border-color:#538b85;color:#96e5d4;background:#142e30 }
.setting-row :disabled { opacity:.6;cursor:not-allowed }
.feedback-entry { color:#f0d292;border-color:#8c7953;background:#241f14 }
.audio-setting{display:grid;min-width:0;grid-template-columns:minmax(0,1fr) 92px;align-items:center;gap:12px}
.volume-control{display:grid;min-width:0;grid-template-rows:auto auto;gap:1px}
.volume-control input { display:block;min-width:0;width:100%;height:28px;accent-color:#6dd2cc;margin:0;cursor:pointer }
.volume-control output { color:#cedede;font:700 13px/1.2 monospace;text-align:center }
.audio-setting .toggle { width:100% }
.notification-setting { display:grid;min-width:0;gap:6px }
.notification-setting .toggle { width:100% }
.setting-note { margin:12px 0 0;text-wrap:pretty }
.sr-only { position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%) }
@container (max-width:465px) {
  .settings-grid .setting-row { grid-template-columns:minmax(0,1fr);gap:7px;padding:10px 0 }
  .settings-grid label.setting-row,.settings-grid .feedback-setting {
    grid-template-columns:minmax(0,1fr) minmax(118px,38%);gap:10px;
  }
  .setting-row select { padding-inline:6px }
  .setting-row>span small { font-size:12px }
  .notification-setting { grid-template-columns:minmax(0,1fr) minmax(146px,54%);align-items:center }
}
@media(max-width:620px),(max-height:640px) and (pointer:coarse) {
  .l12-settings-modal>header { padding-block:5px }
  .l12-settings-modal>header button { width:44px;height:44px }
  h2 { font-size:19px }
  .setting-row :is(button,select) { min-height:44px }
}
</style>
