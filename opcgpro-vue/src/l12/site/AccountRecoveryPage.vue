<script setup lang="ts">
import { onMounted } from 'vue'

// Old mail links remain safe to open: discard their fragment, never consume a
// token, contact the recovery API, or change the current login/session.
onMounted(() => {
  if (location.hash) history.replaceState(null, '', `${location.pathname}${location.search}`)
})
</script>

<template>
  <main class="recovery-page">
    <section class="recovery-card">
      <small>账号与安全</small>
      <h1>邮箱功能已停用</h1>
      <p>此链接已失效。邮箱绑定、验证和密码找回均已停用，当前登录状态不受影响。</p>
      <router-link to="/me">返回登录 / 我的 →</router-link>
    </section>
  </main>
</template>

<style scoped>
.recovery-page{display:grid;min-height:calc(100vh - 90px);place-items:center;padding:30px 16px;font-family:var(--l12-font-family,'Microsoft YaHei','微软雅黑',sans-serif)}
.recovery-card{box-sizing:border-box;width:min(520px,100%);padding:28px;border-top:1px solid #55878c;background:linear-gradient(125deg,#192e39ef,#0d1921f0)}
.recovery-card h1{margin:0 0 12px;font-size:24px}
.recovery-card p{color:#a8b4b9;font-size:14px;line-height:1.7}
.recovery-card a{display:inline-flex;min-height:38px;align-items:center;margin-top:14px;padding:0 8px;color:#72cbd2;font-size:14px;text-decoration:none}
@media(max-width:520px){.recovery-page{min-height:calc(100vh - 64px);padding:16px 10px}.recovery-card{padding:18px}.recovery-card h1{font-size:22px}.recovery-card p,.recovery-card a{font-size:13px}}
.recovery-card small{display:block;margin-bottom:9px;color:#81cbce;font-weight:700}
.recovery-card p{color:#bfd0d8;line-height:1.8}
.recovery-page .recovery-card a{padding-inline:18px;min-height:44px;color:#29200f;background:linear-gradient(#f1d492,#ddb86e);font-weight:800}
.recovery-card a:focus-visible{outline:2px solid #76dbe2;outline-offset:4px}
@media(max-height:460px){.recovery-page{min-height:0;padding:12px}.recovery-card{padding:15px}.recovery-card a{margin-top:0}}
</style>
<style src="./vaultSurfaces.css"></style>
<style src="./recoverySurfaces.css"></style>
<style src="./recoverySurfaces.mobile.css"></style>
