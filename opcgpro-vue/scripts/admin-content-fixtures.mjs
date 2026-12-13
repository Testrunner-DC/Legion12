import assert from 'node:assert/strict'
export const siteFixture = `
import Content from '/src/l12/site/AdminSiteContentPanel.vue'
import Effects from '/src/l12/site/AdminEffectsPage.vue'
import { defaultHomeComposition, defaultSiteLegal } from '/src/l12/site/homeContent.ts'
import { platformState, authState } from '/src/l12/platform.ts'
platformState.account={id:'editor',role:'admin',permissionVersion:1,permissions:['admin.content.read','admin.content.draft','admin.content.publish','admin.content.rollback','admin.effects.review']}
authState.initialized=authState.verified=true
platformState.token='fixture'
const effects = ['QA-01','QA-02'].map(cardId=>({cardId,abilities:[],reviewStatus:'confirmed',name:'合成卡牌 '+cardId,effectText:'示例卡文',cardType:'legion'}))
adminApi.effectAtoms=async()=>{window.calls.push('atoms');return []}
adminApi.effects=async()=>({items:effects,total:2})
adminApi.effect=async id=>effects.find(c=>c.cardId===id)
adminApi.effectWorkbenchStyles=async()=>[]
adminApi.effectWorkbench=async id=>({sourceStructureHash:'abc123',version:1,status:'validated',history:[],
 draft:{effectText:'示例卡文 '+id,publicLevel:'public',includedProducts:[],scenes:[],abilities:[],errata:[]},
 previews:[{channel:'archive',label:'图鉴'}],validation:{valid:true,errors:[],warnings:[]}})
const draft = k=> k==='home.composition'?JSON.stringify(defaultHomeComposition()):k==='site.footer'?JSON.stringify(defaultSiteLegal()):'合成公告'
adminApi.getContent=async key=>({key,draftValue:draft(key),publishedValue:'',version:3})
adminApi.articles=async ({kind})=>Array.from({length:12},(_,i)=>({id:'doc-'+i,kind,title:'稿件示例 '+(i+1),body:'示例内容',categoryId:'A',category:'测试类别',status:'draft',revision:2,updatedAt:'2026-09-01T12:00:00Z'}))
adminApi.siteCategories=async()=>['A','B'].map(id=>({id,name:'分类 '+id,kind:'news',active:true,itemCount:3,version:1,slug:id}))
adminApi.searchSiteMedia=async()=>({items:[{id:'m',kind:'hero',thumbnailUrl:'data:image/svg+xml,%3Csvg xmlns="http://www.w3.org/2000/svg" width="100" height="40"/%3E',originalFormat:'webp',altText:'已引用素材',desktopWidth:1280,desktopHeight:720,referenceCount:2,originalBytes:10240,deliveryBytes:3200,focalX:.5,focalY:.5}],page:1,total:1,hasMore:false})
adminApi.contentBatches=async()=>{window.calls.push('history');return [{id:'publish-1',items:[{key:'home.composition',previousValue:'{}',publishedValue:draft('home.composition')}],actorName:'测试编辑',action:'publish',status:'published',createdAt:'2026-12-01T12:00:00Z'}]}
adminApi.saveContentDraftBatch=async list=>list.map(row=>({key:row.key,draftValue:row.value,version:4}))
adminApi.previewContent=async keys=>{window.calls.push(keys);return {items:keys.map(key=>({key,draftValue:draft(key),publishedValue:'',wouldChange:true,entryVersion:4}))}}
adminApi.articleRevisions=async id=>{window.calls.push(id);return [{title:'测试旧稿',revision:1,actor:'测试编辑',createdAt:'2026-08-20T12:00:00Z'}]}
`

export async function checkSite(page,origin,fit,width) {
  const button=name=>page.getByRole('button',{name,exact:true}).first()
  const click=async name=>button(name).click()
  const close=async()=>{await page.keyboard.press('Escape');await page.locator('dialog[open]').waitFor({state:'hidden'})}
  await page.goto(origin+'/admin/content/effects')
  await page.locator('.card-row').first().click()
  await button('卡文设计').waitFor()
  assert.deepEqual(await page.evaluate(()=>window.calls),[])
  await click('技术结构')
  await close()
  await click('场景预演')
  assert.equal(await page.locator('.effects-page .list').isVisible(),false)
  await page.locator('.preview-grid').waitFor()
  await fit('effect-preview-'+width)
  await click('卡文设计')
  await page.locator('.effect-text-field textarea').fill('未保存的卡文')
  assert.ok(await button('确认人工复核').isDisabled())
  await page.locator('.card-row').last().click()
  await click('继续编辑')
  assert.equal(await page.locator('.effect-text-field textarea').inputValue(),'未保存的卡文')
  await page.locator('.card-row').last().click()
  await click('放弃并离开')
  await page.waitForFunction(()=>document.querySelector('.effect-text-field textarea')?.value==='示例卡文 QA-02')
  await page.goto(origin+'/content')
  await click('查看版本与引用')
  assert.equal(await button('被引用，禁止删除').isDisabled(), true)
  await close()
  await click('分类')
  await click('管理')
  await page.locator('dialog summary').click()
  assert.ok(await button('迁移后删除').isDisabled())
  await page.locator('dialog select').selectOption('B')
  assert.ok(await button('迁移后删除').isEnabled())
  await close()
  await click('首页编排')
  assert.equal(await page.locator('nav.content-parts button').count(),5)
  assert.deepEqual(await page.evaluate(()=>window.calls),[])
  await click('发布与回滚批次')
  await page.getByText(/publish-1/).first().waitFor()
  await close()
  await click('页尾与法务')
  await click('预览')
  await page.getByText(/规则公告 · v4/).waitFor()
  await close()
  await click('稿件')
  await page.locator('.article-list-row').first().waitFor()
  assert.equal(await page.locator('.article-list-row').count(),10)
  await fit('articles-'+width)
  await page.locator('.article-list-row').first().click()
  assert.deepEqual(await page.evaluate(()=>window.calls),['history',['site.footer','rules.notice']])
  await click('历史版本与恢复')
  await page.getByText(/测试旧稿/).waitFor()
  await close()
  await page.locator('.editor-grid input').first().fill('本地未保存改动')
  assert.ok(await button('发布 / 安排发布').isDisabled())
  await click('视频稿件')
  await click('继续编辑')
  assert.equal(await page.locator('.editor-grid input').first().inputValue(),'本地未保存改动')
  await click('返回稿件列表')
  await click('放弃修改')
  await click('导入项目更新')
  await page.getByText(/绝不自动发布/).waitFor()
  await fit('content-import-'+width)
  await close()
  assert.deepEqual(await page.evaluate(()=>window.calls),['history',['site.footer','rules.notice'],'doc-0'])
}
