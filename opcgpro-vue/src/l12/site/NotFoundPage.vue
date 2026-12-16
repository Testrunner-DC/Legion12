<template>
  <section class="not-found-page" aria-labelledby="not-found-title">
    <div class="not-found-panel">
      <div class="error-mark" aria-hidden="true">4<span>0</span>4</div>
      <h1 id="not-found-title">页面不存在</h1>
      <p>请检查链接，或返回主页继续浏览。</p>
      <router-link to="/" replace class="ui-button" data-ui-tone="primary">返回主页</router-link>
    </div>
  </section>
</template>

<style scoped>
.not-found-page {
  box-sizing:border-box;
  min-height:100%;
  display:grid;
  place-items:center;
  padding:clamp(20px,6vh,64px) 16px;
  background:radial-gradient(ellipse at 50% 40%,#142d36 0%,transparent 58%),var(--l12-ui-page);
  font-family:'Microsoft YaHei','微软雅黑',system-ui,sans-serif;
  color:var(--l12-ui-text);
  text-align:center;
}
.not-found-panel { max-width:100%;min-width:0 }
.error-mark {
  display:flex;
  align-items:center;
  justify-content:center;
  color:#e5c989;
  font:500 clamp(72px,min(13vw,16vh),138px)/1 Georgia,'Times New Roman',serif;
  text-shadow:0 2px 0 #100c06,0 0 32px #dfba7020;
}
.error-mark::before,.error-mark::after {
  content:'';
  width:clamp(24px,8vw,116px);
  height:1px;
  margin:0 .16em;
  background:linear-gradient(90deg,transparent,#bda46a);
}
.error-mark::after { transform:rotate(180deg) }
.error-mark span { position:relative }
.error-mark span::before {
  content:'';
  position:absolute;
  top:51%;
  left:50%;
  width:.17em;
  height:.32em;
  transform:translate(-50%,-50%);
  background:linear-gradient(#ffefbf,#ad8542);
  clip-path:polygon(50% 0,65% 36%,100% 50%,65% 64%,50% 100%,35% 64%,0 50%,35% 36%);
}
h1 { margin:16px 0 8px;font-size:clamp(26px,3vw,36px);line-height:1.25;letter-spacing:.08em }
p { margin:0 0 26px;color:var(--l12-ui-text-soft);font-size:clamp(14px,2vw,16px);line-height:1.6;text-wrap:balance }
a.ui-button { min-width:164px;letter-spacing:.06em;text-decoration:none }
a:focus-visible { outline:2px solid var(--l12-ui-info);outline-offset:4px }
@media(max-height:420px) {
  .not-found-page { padding-block:12px }
  .error-mark { font-size:54px }
  h1 { margin:6px 0 4px;font-size:24px }
  p { margin-bottom:16px }
}
</style>
