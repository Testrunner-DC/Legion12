<template>
  <div class="site-loading" role="status" aria-live="polite">
    <div class="load-sigil" aria-hidden="true"><i/></div>
    <slot/>
  </div>
</template>

<style scoped>
.site-loading {
  display:grid;justify-items:center;align-content:center;
  gap:12px;min-height:148px;grid-column:1/-1;
  color:#b6c9cc;font-size:14px;letter-spacing:.06em;
}
.load-sigil { display:flex;align-items:center;gap:12px }
.load-sigil::before,.load-sigil::after {
  content:'';width:clamp(48px,10vw,120px);height:1px;
  background:linear-gradient(90deg,transparent,#bca363);
}
.load-sigil::after { transform:rotate(180deg) }
.load-sigil i {
  width:24px;height:32px;
  background:linear-gradient(#fff4bf,#b5883c);
  clip-path:polygon(50% 0,63% 35%,100% 50%,63% 65%,50% 100%,37% 65%,0 50%,37% 35%);
}
@media(max-height:420px) {
  .site-loading:not(.official-home-loading) {
    display:flex;align-items:center;justify-content:center;
    min-height:56px;gap:10px;
  }
  .site-loading:not(.official-home-loading) .load-sigil::before,
  .site-loading:not(.official-home-loading) .load-sigil::after { display:none }
  .site-loading:not(.official-home-loading) .load-sigil i { width:16px;height:22px }
}
@media(prefers-reduced-motion:no-preference) {
  .load-sigil i { animation:signal-pulse calc(1.4s * var(--l12-animation-scale,1)) ease-in-out infinite alternate }
}
@keyframes signal-pulse { from { opacity:.55 } to { opacity:1 } }
</style>
