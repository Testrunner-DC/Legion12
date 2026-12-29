<script setup lang="ts">
import { ui } from "../i18n/language"
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import CardImage from '@/l12/CardImage.vue'
import { authState, platformState } from '@/l12/platform'
import { tutorialChapters } from '@/l12/tutorial/tutorialCourse'
import { practiceFrom } from '@/l12/tutorial/tutorialPractice'
import { masterProfileUrl } from '@/l12/specialAssets'

const route = useRoute()
const router = useRouter()
const practice = computed(() => practiceFrom(route.query))
const chapter = computed(() => tutorialChapters[practice.value?.chapter ?? 0]!)
const lesson = computed(() => practice.value?.lesson ?? 'breach')
const walkthrough = {
  breach: [
    ['看清目标', '迦具土还剩 2 点血。我方有两张可以进攻的食铁兽。'],
    ['第一次进攻', '选择一张食铁兽，点击进攻，再选择对方主宰。迦具土还剩 1 点血。'],
    ['第二次进攻', '用另一张食铁兽进攻迦具土。对方主宰的血量归零，你赢得这场战斗。'],
  ],
  deploy: [
    ['查看手牌', '选择食铁兽，查看打出费用和可用的士气。'],
    ['选择位置', '点击打出，再从高亮的空格中选定登场位置。'],
    ['核对费用', '支付费用的士气变为休整状态。食铁兽登场后，查看还剩多少活跃士气。'],
  ],
  move: [
    ['找到军团', '选择后排的食铁兽，查看可以移动到的空格。'],
    ['移动到前排', '选择移动，点击正前方的空格。这次移动消耗 1 张士气。'],
    ['确认位置', '食铁兽抵达前排。横移也能改变位置，但无法完成这次练习。'],
  ],
  ambush: [
    ['确认进攻目标', '野猪王进攻嫦娥。先看嫦娥还剩多少血。'],
    ['决定是否抵挡', '选择聂隐娘抵挡，或让这次进攻继续。'],
    ['判断反击时机', '反击要等进攻结束。若嫦娥只剩 1 点血，就不能靠进攻后的反击救下她。'],
  ],
  response: [
    ['检索与覆盖', '用山河社稷图检索聂隐娘。将暗度陈仓覆盖到后排，休整 2 张士气。'],
    ['承受伤害', '这次练习中选择不抵挡。嫦娥受到 1 点伤害，还剩 9 点血。进攻结束后再发动暗度陈仓。'],
    ['返还与登场', '选定要返还的 1 张士气，再选聂隐娘和登场位置。结算时返还士气，聂隐娘活跃登场，嫦娥受到的伤害保留。'],
  ],
  command: [
    ['准备开局', '确认先后手，按提示处理天灾和起手调度。'],
    ['安排军团', '观察手牌、士气和战场，决定这一回合如何派兵。'],
    ['再次行动', '等对手行动后，再根据场面指挥军团。完成练习时对局可能还没有分出胜负。'],
  ],
} as const
const step = ref(0)
watch(practice, () => { step.value = 0 })
const steps = computed(() => walkthrough[lesson.value])
const current = computed(() => steps.value[step.value]!)
const signedIn = computed(() => authState.verified && !!platformState.account && !!platformState.token)
const destination = computed(() => {
  const source = practice.value?.destination.query
  const target = router.resolve({ path: '/battle/tutorial',
    query: source ? { from: practice.value?.origin, entry: source.entry, q: source.q } : {} }).fullPath
  return signedIn.value ? target : { path: '/me', query: { redirect: target } }
})
</script>

<template>
  <main class="preview" aria-label="教学预览">
    <header><strong>{{ practice?.origin === 'solo' ? '重看示例' : '教学预览' }}</strong><router-link :to="practice?.destination ?? '/rules'">{{ practice?.label ?? '返回规则中心' }}</router-link></header>
    <section>
      <div class="art" aria-hidden="true">
        <img v-if="chapter.first === 'command'" :src="masterProfileUrl(chapter.card)" alt="" />
        <CardImage v-else :key="chapter.card" :card-id="chapter.card" intent="detail" alt="" eager native-orientation />
      </div>
      <div class="copy">
        <small>{{ ui('第' + '一二三四五'[practice?.chapter ?? 0] + '幕') }}　/　{{ chapter.title }}</small>
        <h1>{{ practice?.title ?? '进攻主宰' }}</h1>
        <div aria-live="polite" aria-atomic="true">
          <h2><span>0{{ step + 1 }}　</span>{{ current[0] }}</h2>
          <p>{{ current[1] }}</p>
        </div>
        <nav aria-label="预览步骤">
          <button v-for="(part,i) in steps" :key="part[0]" :aria-current="step === i ? 'step' : undefined"
            :aria-label="part[0]" @click="step = i">{{ i + 1 }}</button>
          <button class="advance" @click="step = (step + 1) % steps.length">{{ step + 1 === steps.length ? '重新预览' : '下一步　→' }}</button>
        </nav>
      </div>
    </section>
    <footer>
      <p v-if="practice?.origin === 'solo'">重看示例不计复练，也不计挑战成绩。</p>
      <p v-else>预览不创建对局，也不记录进度。实操按账号的教学进度开放。</p>
      <router-link class="login" :to="destination">{{ signedIn ? practice?.origin === 'solo' ? '自由练习' : '进入教学' : '登录后练习' }}　→</router-link>
    </footer>
  </main>
</template>

<style scoped>
.preview{margin:clamp(12px,4vw,48px) auto;max-width:960px;color:#edf2f2;background:#101c24;border:1px solid #38505b}
header,footer,nav{display:flex;align-items:center;gap:8px;flex-wrap:wrap}
header,footer{padding:8px clamp(14px,3vw,32px);justify-content:space-between;background:#0c151c}
section{display:grid;grid-template-columns:minmax(0,1fr) 29%;gap:6%;align-items:center;padding:clamp(18px,4vw,44px);border-block:1px solid #344d58;background:linear-gradient(110deg,#172c35,#0d1820)}
.art{grid-column:2;grid-row:1;max-width:216px;justify-self:center}
.art :deep(img){display:block;max-width:100%;height:auto}
.copy{grid-column:1;grid-row:1;min-width:0}
small,span,a{color:#edca83}
h1{text-wrap:balance;margin:4px 0 20px;font-size:clamp(23px,3.4vw,36px);line-height:1.3}
h2{font-size:18px;margin:0}
p{font-size:16px;line-height:1.7;color:#d5e1e5;margin:8px 0}
.copy p{min-height:5.1em}
footer p{font-size:14px;color:#b9ccd2}
button,a{display:inline-flex;min-height:44px;min-width:44px;align-items:center;justify-content:center;box-sizing:border-box;font:inherit;cursor:pointer;border-radius:0}
button{border:1px solid #507380;background:#10222c;color:#eff3ef}
button[aria-current],.login{background:#eecb80;color:#152127;border-color:#eecb80;font-weight:700}
.login,.advance{padding-inline:16px;text-decoration:none}
.advance{margin-left:auto}
:is(a,button):focus-visible{outline:2px solid #70d4d1;outline-offset:2px}
@media(max-width:640px){
  section{display:block;padding:16px}
  .art{float:right;width:24%;margin:0 0 10px 12px}
  h1{margin:5px 0 12px;font-size:clamp(19px,6vw,23px)}
  .copy p{min-height:6.8em;font-size:15px}
  nav{clear:both;gap:5px}
  .advance{padding-inline:10px}
  .login{width:100%}
}
@media(orientation:landscape) and (max-height:450px){
  .preview{margin:0 auto}
  header,footer{padding:2px 16px}
  section{display:grid;grid-template-columns:minmax(0,1fr) 21%;padding:10px 16px;gap:18px}
  .art{float:none;margin:0;width:100%;max-width:135px}
  h1{font-size:22px;margin:3px 0 7px}
  .copy p{font-size:14px;min-height:4.5em;margin:5px 0;line-height:1.5}
  .login{width:auto}
  footer p{flex:1;min-width:160px;font-size:13px}
}
</style>
