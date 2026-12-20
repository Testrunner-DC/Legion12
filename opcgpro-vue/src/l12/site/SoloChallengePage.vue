<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { findObjectives, type SoloObjective } from '@/l12/tutorial/soloChallenges'
import { authState, platformState } from '@/l12/platform'
import { loadGuidedTutorialProgress, tutorialSceneSequence } from '@/l12/tutorial/tutorialProgress'
import { tutorialRepeated } from '@/l12/tutorial/tutorialPractice'

const route = useRoute()
const router = useRouter()
const filter = ref(typeof route.query.q === 'string' ? route.query.q : '')
const visible = computed(() => findObjectives(filter.value))
const selected = computed(() => visible.value.find(item => item.id === route.query.entry) ?? visible.value[0])
const account = computed(() => authState.verified && platformState.account?.id || '')
const done = computed(() => loadGuidedTutorialProgress(account.value).done)
const locked = computed(() => !!account.value && !!selected.value && tutorialSceneSequence.indexOf(selected.value.lesson) > done.value)
const repeated = computed(() => selected.value ? tutorialRepeated(account.value, selected.value.lesson) : null)
function choose(item: SoloObjective) {
  void router.replace({ query: { entry: item.id, q: filter.value.trim() || undefined } })
}
function link(item: SoloObjective, preview: boolean, challenge = false) {
  return { path: preview ? '/tutorial/preview' : '/battle/tutorial',
    query: { from: 'solo', entry: item.id, ...(challenge && { mode: 'challenge' }), q: filter.value.trim() || undefined } }
}
</script>

<template>
  <main class="solo-page">
    <header><h1>单人挑战</h1><router-link to="/battle/tutorial">返回教学</router-link></header>
    <div class="modes">
      <p><strong>自由练习</strong>沿用教学场景，不计挑战成绩。</p>
      <p><strong>重看示例</strong>只看步骤，不计复练。</p>
      <p><strong>正式挑战</strong>固定预组，每局一题，记录达成情况。</p>
    </div>
    <section aria-label="练习题目">
      <div class="search">
        <input v-model="filter" type="search" aria-label="搜索练习" placeholder="搜索题号、军团或操作" />
        <span role="status">{{ visible.length }} 题</span>
      </div>
      <div v-if="!visible.length" class="empty">没有匹配的题目。<button @click="filter = ''">清空搜索</button></div>
      <article v-for="item in visible" :key="item.id" :class="{ current: selected === item }">
        <button class="topic" :data-objective="item.id" :aria-expanded="selected === item" @click="choose(item)">
          <span>{{ item.id }}</span><b>{{ item.title }}</b><span aria-hidden="true">{{ selected === item ? '▾' : '›' }}</span>
        </button>
        <div v-if="selected === item" class="goal">
          <p class="intro">{{ item.start }}</p>
          <h2>{{ item.goal }}</h2>
          <p>{{ item.evidence }}</p>
          <p class="tip">{{ item.retry }}</p>
          <div class="actions">
            <router-link v-if="locked" class="primary" to="/battle/tutorial">继续教学主线</router-link>
            <router-link v-if="account && !locked" class="primary formal" :to="link(item, false, true)">正式挑战　→</router-link>
            <router-link v-if="!locked" :class="account ? 'practice' : 'primary'" :to="link(item, false)">{{ account ? '自由练习' : '预览并登录　→' }}</router-link>
            <router-link class="example" :to="link(item, true)">重看示例</router-link>
          </div>
          <p class="hint">
            {{ locked ? '完成前面的教学后可以自由练习。' : '只练本题目标，无须赢得对局。' }}
            <span v-if="repeated !== null">本机本教学段{{ repeated ? '已复练' : '未复练' }}</span>
          </p>
        </div>
      </article>
    </section>
  </main>
</template>

<style scoped>
.solo-page{max-width:990px;margin:clamp(12px,3vw,32px) auto;padding-inline:clamp(10px,3vw,28px);color:#e9eff1}
header,.search,.actions,.empty{display:flex;align-items:center;justify-content:space-between;gap:10px}
h1{font-size:clamp(24px,3vw,32px);margin:0}
a{color:#f1d28b;text-decoration:none;display:inline-flex;align-items:center;min-height:44px}
p{margin:0;line-height:1.6}
.modes{display:grid;grid-template-columns:repeat(3,1fr);margin:10px 0 16px;background:#10202a;border-block:1px solid #365460}
.modes p{color:#bdd0d9;font-size:14px;padding:12px 16px}
.modes strong{display:block;color:#f2e4bd;font-size:16px}
.search{margin-bottom:10px;color:#afc5ca;font-size:14px;white-space:nowrap}
input,button{font:inherit;min-height:44px;box-sizing:border-box;border-radius:0;background:#0d1920;border:1px solid #415862;color:inherit;padding:6px 12px}
input{width:min(100%,440px);min-width:0;font-size:16px}
button{cursor:pointer}
.topic{width:100%;display:grid;grid-template-columns:40px 1fr 24px;align-items:center;min-height:52px;text-align:left;padding:6px 16px;border:0;border-bottom:1px solid #304651;background:#101b23;font-size:16px}
.topic span{color:#72d3cd;font-weight:700}
.topic span:last-child{font-size:22px;text-align:right}
.topic:hover,.current .topic{background:#203740}
.current .topic span,.current .topic b{color:#f2d58e}
.current{border-left:3px solid #e2bb6b}
.goal{padding:16px clamp(14px,4vw,42px);background:linear-gradient(110deg,#142b33,#101a23);border-bottom:1px solid #44636b;font-size:15px}
h2{margin:6px 0;font-size:clamp(17px,2vw,20px);line-height:1.5}
.intro,.hint,.tip{color:#b4cbd2;font-size:14px}
.tip{margin-top:5px}
.actions{justify-content:flex-start;flex-wrap:wrap;margin:14px 0 6px}
.actions a{padding-inline:18px;border:1px solid #88784e;font-weight:700}
.primary{background:#eccc83;color:#152127}
.hint span{display:inline-block;color:#90d5d3}
:is(a,button,input):focus-visible{outline:2px solid #77e4e2;outline-offset:-2px}
@media(max-width:740px),(max-height:450px){
  .modes{display:block;padding:7px 10px;margin:4px 0 10px}
  .modes p{padding:2px 0;font-size:13px}
  .modes strong{display:inline-block;font-size:14px;margin-right:9px}
  .topic{min-height:46px;grid-template-columns:32px 1fr 18px;padding:5px 10px;font-size:15px}
  .goal{padding:12px;font-size:14px}
  .actions a{padding-inline:10px;font-size:14px}
  .actions{gap:6px}
  .actions a.formal{flex:1 0 auto;justify-content:center}
  @media(max-width:380px){.actions a.formal{flex-basis:100%}.actions a:not(.formal){flex:auto;justify-content:center}}
}
</style>
