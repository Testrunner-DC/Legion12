import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createHash } from 'node:crypto'
import { fileURLToPath } from 'node:url'
import { createServer } from 'vite'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const output = process.env.L12_QA_OUT || path.resolve(root, '../artifacts/alternate-art-admin-closeout')
assert.ok([undefined, '0', '1'].includes(process.env.L12_QA_RESUME_AFTER_ACCOUNTS), 'invalid account-prefix resume flag')
const resumeAfterAccounts = process.env.L12_QA_RESUME_AFTER_ACCOUNTS === '1'
const require = createRequire(import.meta.url)
const { chromium } = require(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
fs.mkdirSync(output, { recursive: true })

const entry = `
import {createApp,defineComponent,h,ref} from 'vue'
import '/src/style.css'
import AdminAccountPicker from '/src/l12/site/AdminAccountPicker.vue'
import {adminApi,authState,platformState} from '@/l12/platform'
const accounts=[
 {id:'player-0001-unique',username:'桐',role:'player',createdAt:'',publicHistory:false,permissions:[]},
 {id:'player-0002-unique',username:'桐',role:'player',createdAt:'',publicHistory:false,permissions:[]},
 {id:'player-0003-disabled',username:'桐禁用',role:'player',createdAt:'',publicHistory:false,permissions:[],disabled:true},
 {id:'player-0004-deleted',username:'桐删除',role:'player',createdAt:'',publicHistory:false,permissions:[],deleted:true},
 {id:'player-0005-other',username:'青禾',role:'player',createdAt:'',publicHistory:false,permissions:[]},
]
let reads=0
adminApi.accountsPage=async(query={})=>{reads++;const rows=accounts.filter(item=>Boolean(item.deleted)===Boolean(query.deleted)&&(!query.search||item.username.includes(query.search)||item.id.includes(query.search)));return{items:rows.slice(0,20),page:1,pageSize:20,total:rows.length,activeCount:accounts.filter(item=>!item.deleted).length,deletedCount:accounts.filter(item=>item.deleted).length}}
authState.verified=true
platformState.token='qa-token'
platformState.account={id:'admin-a',username:'AdminA',role:'admin',createdAt:'',publicHistory:false,permissions:['admin.accounts.read','admin.content.draft']}
window.__qa={reads:()=>reads,auth:()=>({verified:authState.verified,account:platformState.account})}
const App=defineComponent({setup(){
 const accountId=ref('')
 const secondAccountId=ref('')
 const switchAccount=()=>{platformState.account={...platformState.account,id:'admin-b',username:'AdminB'}}
 return()=>h('main',{class:'qa-altart'},[
  h('h1','异画派发玩家选择'),
  h(AdminAccountPicker,{modelValue:accountId.value,'onUpdate:modelValue':value=>accountId.value=value,label:'玩家账号'}),
  h(AdminAccountPicker,{modelValue:secondAccountId.value,'onUpdate:modelValue':value=>secondAccountId.value=value,label:'第二玩家账号'}),
  h('output',{id:'selected-id'},accountId.value),
  h('button',{id:'switch-account',onClick:switchAccount},'切换管理员账号'),
 ])
}})
createApp(App).mount('#app')
`

const galleryEntry = `
import {createApp} from 'vue'
import '/src/style.css'
import CardArchive from '/src/l12/CardArchive.vue'
import {alternateArtApi,authState,platformState} from '@/l12/platform'
const now=new Date().toISOString()
const product=(id,name)=>({id,name,active:true,createdAt:now,updatedAt:now,source:'catalog',categoryName:'卡牌系列'})
const rarity=(id,code,name)=>({id,code,name,active:true,createdAt:now,updatedAt:now})
alternateArtApi.gallery=async()=>[
 {id:'official-s01-0101b',artCode:'S01-0101b',baseCardId:'S01-0101',displayName:'吕布',artist:'内建画师',collaboration:'内建联动',mediaAssetId:'media-override',imageUrl:'/api/site/media/media-override/desktop/hash.webp',thumbnailUrl:'/api/site/media/media-override/thumbnail/hash.webp',active:true,createdAt:now,updatedAt:now,cardImageId:'S01-0101b',builtIn:true,kind:'alternate-art',products:[product('p1','QA产品甲'),product('p2','QA产品乙')],rarities:[rarity('r1','UR','终极罕贵'),rarity('r2','SP','特别罕贵')]},
 {id:'official-old-fields',artCode:'S01-0104a',baseCardId:'S01-0104',displayName:'韩信',mediaAssetId:'',imageUrl:'',thumbnailUrl:'',active:true,createdAt:now,updatedAt:now,cardImageId:'S01-0104a',builtIn:true,kind:'alternate-art',productName:'旧字段产品'},
 {id:'official-explicit-clear',artCode:'S01-0117a',baseCardId:'S01-0117',displayName:'山河社稷图',mediaAssetId:'',imageUrl:'',thumbnailUrl:'',active:true,createdAt:now,updatedAt:now,cardImageId:'S01-0117a',builtIn:true,kind:'alternate-art',products:[],rarities:[]},
 {id:'custom-alt-metadata',artCode:'ALT-QA-MULTI',baseCardId:'S01-0101',displayName:'吕布',artist:'上传画师',collaboration:'上传联动',mediaAssetId:'qa',imageUrl:'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22500%22 height=%22700%22/%3E',thumbnailUrl:'',active:true,createdAt:now,updatedAt:now,kind:'alternate-art',products:[product('dup-a','同名产品'),product('dup-b','同名产品')],rarities:[rarity('r1','UR','终极罕贵'),rarity('r2','SP','特别罕贵')]},
 {id:'gallery-collab-1',artCode:'COLLAB-QA-001',baseCardId:'',displayName:'联动画廊测试',artist:'联动画师',collaboration:'独立联动',mediaAssetId:'qa',imageUrl:'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22500%22 height=%22700%22%3E%3Crect width=%22500%22 height=%22700%22 fill=%22%232b3850%22/%3E%3Ctext x=%2250%22 y=%22350%22 fill=%22white%22 font-size=%2240%22%3ECOLLAB%3C/text%3E%3C/svg%3E',thumbnailUrl:'',active:true,createdAt:now,updatedAt:now,kind:'gallery-card',effect:'这是独立撰写的联动卡效，但不会接入对局结算。',products:[product('p1','QA产品甲'),product('p2','QA产品乙')],rarities:[rarity('r1','UR','终极罕贵'),rarity('r2','SP','特别罕贵')]}
]
alternateArtApi.presentationCatalog=async()=>({regularCards:[],filterProducts:[product('p1','QA产品甲'),{...product('p2','QA产品乙'),showInGalleryFilter:false}]})
alternateArtApi.mine=async()=>[]
authState.verified=false
platformState.token=''
platformState.account=null
createApp(CardArchive).mount('#app')
`

const adminPanelEntry = `
import {createApp} from 'vue'
import '/src/style.css'
import AdminAlternateArtsPanel from '/src/l12/site/AdminAlternateArtsPanel.vue'
import {adminApi,authState,platformState} from '@/l12/platform'
const now=new Date().toISOString()
let products=[
 {id:'catalog:qa-a',name:'同名产品',active:true,createdAt:now,updatedAt:now,categoryName:'卡牌系列',source:'catalog',status:'active'},
 {id:'legacy:qa-b',name:'同名产品',active:true,createdAt:now,updatedAt:now,categoryName:'联动产品',source:'legacy',status:'active'},
]
const rarities=[
 {id:'rarity-ur',code:'UR',name:'终极罕贵',active:true,createdAt:now,updatedAt:now},
 {id:'rarity-sp',code:'SP',name:'特别罕贵',active:true,createdAt:now,updatedAt:now},
]
let builtIn={id:'catalog-alt:S01-0101b',artCode:'S01-0101b',baseCardId:'S01-0101',baseCardName:'吕布',displayName:'吕布',artist:'原画师',mediaAssetId:'',imageUrl:'/api/site/media/qa-built-in/desktop/builtin.svg',thumbnailUrl:'/api/site/media/qa-built-in/thumbnail/builtin.svg',active:true,createdAt:now,updatedAt:now,cardImageId:'S01-0101b',builtIn:true,kind:'alternate-art',products:[products[0]],rarities:[rarities[0]]}
const wideImageUrl='data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%222400%22 height=%22400%22%3E%3Crect width=%222400%22 height=%22400%22 fill=%22%23714986%22/%3E%3C/svg%3E'
let uploadedAlt={id:'uploaded-alt',artCode:'ALT-QA-UPLOADED',baseCardId:'S01-0101',baseCardName:'吕布',displayName:'吕布',artist:'上传原画师',mediaAssetId:'media-gallery',imageUrl:wideImageUrl,thumbnailUrl:'',active:true,createdAt:now,updatedAt:now,builtIn:false,kind:'alternate-art',products:[products[0]],rarities:[rarities[0]]}
let regularCard={id:'S01-0101',artCode:'S01-0101',baseCardId:'S01-0101',baseCardName:'吕布',displayName:'吕布',artist:'常规卡原画师',mediaAssetId:'',imageUrl:'',thumbnailUrl:'',active:true,createdAt:now,updatedAt:now,cardImageId:'S01-0101',builtIn:true,kind:'regular-card',products:[products[0]],rarities:[rarities[0]],effect:'常规卡规则文本'}
const imageUrl='data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22500%22 height=%22700%22%3E%3Crect width=%22500%22 height=%22700%22 fill=%22%234c6d82%22/%3E%3C/svg%3E'
const media={id:'media-gallery',kind:'card-art',altText:'联动卡图',focalX:.5,focalY:.5,originalFormat:'png',contentHash:'abcdef1234567890',desktopUrl:imageUrl,mobileUrl:imageUrl,thumbnailUrl:imageUrl,desktopWidth:500,desktopHeight:700,mobileWidth:500,mobileHeight:700,thumbnailWidth:250,thumbnailHeight:350,originalBytes:1,deliveryBytes:1,createdBy:'admin',createdAt:now,referenceCount:0,desktopAltText:'',mobileAltText:'',thumbnailAltText:'',independentVariants:false}
const calls={metadata:[],regularMetadata:[],saveArt:[],saveImage:[],saveRegularImage:[],filterVisibility:[],saveArticle:[],saveProduct:[],publishArticle:[],grant:[],saveRarity:[],search:0,regularSearch:0}
let failNextGalleryMetadata=false
let failNextProductsRefresh=false
let delayNextProductSave=false
adminApi.searchAlternateArtGrants=async()=>({items:[],total:0,page:1,pageSize:20})
adminApi.siteMedia=async()=>[media]
adminApi.searchSiteMedia=async()=>({items:[media],page:1,pageSize:24,total:1,hasMore:false})
adminApi.alternateArtAwardRules=async()=>[]
adminApi.alternateArtProducts=async()=>{if(failNextProductsRefresh){failNextProductsRefresh=false;throw new Error('注入：产品列表暂时读取失败')}return products}
adminApi.alternateArtRarities=async()=>rarities
adminApi.siteCategories=async()=>[{id:'product-category',kind:'product',name:'卡牌系列',slug:'card-series',sortOrder:10,active:true,version:1,itemCount:0}]
adminApi.alternateArts=async()=>[builtIn,uploadedAlt]
adminApi.searchAlternateArts=async()=>{calls.search++;return {items:[builtIn,uploadedAlt],total:2,page:1,pageSize:20}}
adminApi.searchRegularGalleryCards=async()=>{calls.regularSearch++;return {items:[regularCard],total:1,page:1,pageSize:20}}
adminApi.saveAlternateArtMetadata=async draft=>{calls.metadata.push(structuredClone(draft));if(draft.alternateArtId==='gallery-new'&&failNextGalleryMetadata){failNextGalleryMetadata=false;throw new Error('注入：元数据暂时保存失败')}const selectedProducts=draft.productIds.map(id=>products.find(item=>item.id===id)).filter(Boolean);const selectedRarities=draft.rarityIds.map(id=>rarities.find(item=>item.id===id)).filter(Boolean);if(draft.alternateArtId===builtIn.id){builtIn={...builtIn,artist:draft.artist,collaboration:draft.collaboration,products:selectedProducts,rarities:selectedRarities};return builtIn}if(draft.alternateArtId===uploadedAlt.id){uploadedAlt={...uploadedAlt,artist:draft.artist,collaboration:draft.collaboration,products:selectedProducts,rarities:selectedRarities};return uploadedAlt}return {...window.__lastSavedArt,artist:draft.artist,collaboration:draft.collaboration,products:selectedProducts,rarities:selectedRarities}}
adminApi.saveAlternateArt=async draft=>{if(!draft.id&&calls.saveArt.some(item=>item.artCode===draft.artCode))throw new Error('异画编号已被使用');calls.saveArt.push(structuredClone(draft));window.__lastSavedArt={...window.__lastSavedArt,...draft,id:draft.id||'gallery-new',imageUrl:'data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%22500%22 height=%22700%22/%3E',thumbnailUrl:'',createdAt:now,updatedAt:now};return window.__lastSavedArt}
adminApi.saveAlternateArtImage=async draft=>{calls.saveImage.push(structuredClone(draft));builtIn={...builtIn,mediaAssetId:draft.mediaAssetId,imageUrl:draft.mediaAssetId?imageUrl:'',thumbnailUrl:draft.mediaAssetId?imageUrl:''};return builtIn}
adminApi.saveRegularGalleryCardMetadata=async draft=>{calls.regularMetadata.push(structuredClone(draft));regularCard={...regularCard,artist:draft.artist,collaboration:draft.collaboration,products:draft.productIds.map(id=>products.find(item=>item.id===id)).filter(Boolean),rarities:draft.rarityIds.map(id=>rarities.find(item=>item.id===id)).filter(Boolean)};return regularCard}
adminApi.saveRegularGalleryCardImage=async draft=>{calls.saveRegularImage.push(structuredClone(draft));regularCard={...regularCard,mediaAssetId:draft.mediaAssetId,imageUrl:draft.mediaAssetId?imageUrl:'',thumbnailUrl:draft.mediaAssetId?imageUrl:''};return regularCard}
adminApi.saveGalleryProductFilterVisibility=async draft=>{calls.filterVisibility.push(structuredClone(draft));const current=products.find(item=>item.id===draft.productId);const saved={...current,showInGalleryFilter:draft.showInGalleryFilter};products=products.map(item=>item.id===draft.productId?saved:item);return saved}
adminApi.saveArticle=async draft=>{calls.saveArticle.push(structuredClone(draft));throw new Error('Gallery cannot create merchandise')}
adminApi.saveAlternateArtProduct=async draft=>{calls.saveProduct.push(structuredClone(draft));if(delayNextProductSave){delayNextProductSave=false;await new Promise(resolve=>setTimeout(resolve,120))}const saved={...draft,id:'legacy:product-new',createdAt:now,updatedAt:now,source:'legacy',status:'active'};products=[...products,saved];return saved}
adminApi.publishArticle=async id=>{calls.publishArticle.push(id);throw new Error('画廊流程不应发布产品')}
adminApi.saveAlternateArtRarity=async draft=>{calls.saveRarity.push(structuredClone(draft));return {...draft,id:'unexpected',createdAt:now,updatedAt:now}}
adminApi.grantAlternateArt=async draft=>{calls.grant.push(structuredClone(draft));throw new Error('gallery card must not grant')}
adminApi.accountsPage=async()=>({items:[],page:1,pageSize:20,total:0,activeCount:0,deletedCount:0})
authState.verified=true
platformState.token='qa-token'
platformState.account={id:'admin-a',username:'AdminA',role:'admin',createdAt:'',publicHistory:false,permissions:['admin.accounts.read','admin.content.draft']}
window.__panelQa={calls,products:()=>products,rarities,builtIn:()=>builtIn,regularCard:()=>regularCard,failNextGalleryMetadata:()=>{failNextGalleryMetadata=true},failNextProductsRefresh:()=>{failNextProductsRefresh=true},delayNextProductSave:()=>{delayNextProductSave=true}}
createApp(AdminAlternateArtsPanel).mount('#app')
`

const inputFiles = [
  'src/l12/CardArchive.vue', 'src/l12/CardDetailContent.vue',
  'src/l12/site/AdminAlternateArtsPanel.vue', 'scripts/verify-alternate-art-admin-closeout.mjs',
]
const sourceHashes = () => Object.fromEntries(inputFiles.map(file => [file,
  createHash('sha256').update(fs.readFileSync(path.join(root, file))).digest('hex')]))
const beforeSourceHashes = sourceHashes()

let browser
let finalPayload
const server = await createServer({
  root, configLoader: 'runner', cacheDir: process.env.L12_QA_CACHE || path.join(output, 'vite-cache'),
  server: { host: '127.0.0.1', port: 0, strictPort: false },
  plugins: [{
    name: 'alternate-art-admin-closeout-fixture',
    resolveId(id) { if (['/__alternate_art_admin_closeout__.js','/__alternate_art_gallery_closeout__.js','/__alternate_art_panel_closeout__.js'].includes(id)) return id },
    load(id) { if (id === '/__alternate_art_admin_closeout__.js') return entry; if (id === '/__alternate_art_gallery_closeout__.js') return galleryEntry; if (id === '/__alternate_art_panel_closeout__.js') return adminPanelEntry },
    configureServer(devServer) {
      devServer.middlewares.use((request, response, next) => {
        if (request.url?.startsWith('/api/site/media/media-override/')) {
          response.setHeader('Content-Type', 'image/svg+xml')
          response.end('<svg xmlns="http://www.w3.org/2000/svg" width="500" height="700"><rect width="500" height="700" fill="#8a4f30"/></svg>')
          return
        }
        if (request.url?.startsWith('/api/site/media/qa-built-in/')) {
          response.setHeader('Content-Type', 'image/svg+xml')
          response.end('<svg xmlns="http://www.w3.org/2000/svg" width="500" height="700"><rect width="500" height="700" fill="#315b72"/></svg>')
          return
        }
        if (request.url?.match(/^\/__alternate_art_admin_closeout__(\?|$)/)) {
          response.setHeader('Content-Type', 'text/html')
          response.end('<style>html,body,#app{margin:0;min-height:100%;background:#080d11;color:#eee}.qa-altart{display:grid;gap:18px;width:min(720px,calc(100% - 32px));margin:auto;padding:24px 0}.qa-altart>button{min-height:44px}</style><div id="app"></div><script type="module" src="/@vite/client"></script><script type="module" src="/__alternate_art_admin_closeout__.js"></script>')
          return
        }
        if (request.url?.match(/^\/__alternate_art_gallery_closeout__(\?|$)/)) {
          response.setHeader('Content-Type', 'text/html')
          response.end('<style>html,body,#app{margin:0;min-height:100%;background:#080d11;color:#eee}</style><div id="app"></div><script type="module" src="/@vite/client"></script><script type="module" src="/__alternate_art_gallery_closeout__.js"></script>')
          return
        }
        if (request.url?.match(/^\/__alternate_art_panel_closeout__(\?|$)/)) {
          response.setHeader('Content-Type', 'text/html')
          response.end('<style>html,body,#app{margin:0;min-height:100%;background:#080d11;color:#eee}</style><div id="app"></div><script type="module" src="/@vite/client"></script><script type="module" src="/__alternate_art_panel_closeout__.js"></script>')
          return
        }
        next()
      })
    },
  }],
})

const viewports = [{ width: 1440, height: 900 }, { width: 390, height: 844 }, { width: 844, height: 390 }]
const suffix = viewport => `${viewport.width}x${viewport.height}`
try {
  await server.listen()
  const port = server.httpServer.address().port
  browser = await chromium.launch({ headless: true, channel: 'msedge' })
  const page = await browser.newPage()
  const pageErrors = []
  const consoleProblems = []
  const failedRequests = []
  const thumbnailEvidence = []
  page.on('pageerror', error => pageErrors.push(error.message))
  page.on('console', message => { if (['warning', 'error'].includes(message.type())) consoleProblems.push(message.text()) })
  page.on('requestfailed', request => failedRequests.push({
    url: request.url(), resourceType: request.resourceType(), errorText: request.failure()?.errorText || 'unknown',
  }))
  await page.route('**/*', route => new URL(route.request().url()).hostname === '127.0.0.1' ? route.continue() : route.abort())
  const report = []
  for (const viewport of resumeAfterAccounts ? [] : viewports) {
    await page.setViewportSize(viewport)
    await page.goto(`http://127.0.0.1:${port}/__alternate_art_admin_closeout__`)
    const input = page.locator('input[role="combobox"]').nth(0)
    const secondInput = page.locator('input[role="combobox"]').nth(1)
    await input.waitFor()
    await page.waitForTimeout(100)
    assert.ok(await page.evaluate(() => window.__qa.reads()) > 0,
      `account candidates were not requested at ${suffix(viewport)}: ${pageErrors.join(' | ')} · ${JSON.stringify(await page.evaluate(() => window.__qa.auth()))} · ${await page.locator('body').innerText()}`)
    const firstControls = await input.getAttribute('aria-controls')
    const secondControls = await secondInput.getAttribute('aria-controls')
    assert.ok(firstControls && secondControls && firstControls !== secondControls, `picker aria-controls ids collided at ${suffix(viewport)}`)
    await input.fill('桐')
    const options = page.getByRole('option')
    await page.waitForFunction(() => document.querySelectorAll('[role="option"]').length === 4)
    assert.equal(await options.count(), 4, `fragment search mismatch at ${suffix(viewport)}`)
    assert.equal(await options.filter({ hasText: 'player-0001-unique' }).count(), 1, `first duplicate id missing at ${suffix(viewport)}`)
    assert.equal(await options.filter({ hasText: 'player-0002-unique' }).count(), 1, `second duplicate id missing at ${suffix(viewport)}`)
    assert.equal(await options.filter({ hasText: '已禁用，不可选择' }).isDisabled(), true, `disabled state missing at ${suffix(viewport)}`)
    assert.equal(await options.filter({ hasText: '已删除，不可选择' }).isDisabled(), true, `deleted state missing at ${suffix(viewport)}`)
    await input.press('Enter')
    assert.equal(await page.locator('#selected-id').textContent(), 'player-0001-unique', `keyboard selection did not submit unique id at ${suffix(viewport)}`)
    await input.fill('不存在的玩家')
    const emptyState = page.getByText('没有匹配的玩家账号', { exact: true })
    await emptyState.waitFor({ state: 'visible', timeout: 2_000 })
    assert.equal(await emptyState.count(), 1, `empty state missing at ${suffix(viewport)}`)
    await input.fill('青禾')
    const qingheOption = options.filter({ hasText: 'player-0005-other' })
    await qingheOption.waitFor({ state: 'visible', timeout: 2_000 })
    assert.equal(await qingheOption.isDisabled(), false, `second matching account was not selectable at ${suffix(viewport)}`)
    await input.press('Enter')
    assert.equal(await page.locator('#selected-id').textContent(), 'player-0005-other', `second selection failed at ${suffix(viewport)}`)
    const readsBeforeSwitch = await page.evaluate(() => window.__qa.reads())
    await page.locator('#switch-account').click()
    await page.waitForFunction(previous => window.__qa.reads() > previous, readsBeforeSwitch)
    assert.equal(await page.locator('#selected-id').textContent(), '', `account switch retained stale player id at ${suffix(viewport)}`)
    await input.fill('桐')
    const box = await page.locator('.admin-account-options').boundingBox()
    assert.ok(box && box.x >= 0 && box.y >= 0 && box.x + box.width <= viewport.width + 1 && box.y + box.height <= viewport.height + 1,
      `candidate layer escaped viewport at ${suffix(viewport)}`)
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1), false, `page overflow at ${suffix(viewport)}`)
    await page.screenshot({ path: path.join(output, `account-picker-${suffix(viewport)}.png`), fullPage: true })
    report.push({ viewport, duplicateCandidates: 2, disabledStates: 2, accountSwitchReloaded: true })
  }
  const panelViewports = [{ width: 1440, height: 900 }, { width: 390, height: 844 }, { width: 844, height: 390 }]
  for (const viewport of panelViewports) {
    await page.setViewportSize(viewport)
    await page.goto(`http://127.0.0.1:${port}/__alternate_art_panel_closeout__`)
    await page.getByRole('heading', { name: '画廊卡片后台' }).waitFor()
    assert.equal(await page.locator('.grant-panel').count(), 0, `rights tools leaked into the default workspace at ${suffix(viewport)}`)
    const builtInRow = page.locator('.gallery-list article').filter({ hasText: 'S01-0101b' })
    const uploadedRow = page.locator('.gallery-list article').filter({ hasText: 'ALT-QA-UPLOADED' })
    const expectedThumbnail = viewport.width <= 760 ? { width: 52, height: 74 } : { width: 64, height: 90 }
    for (const [kind, row] of [['built-in', builtInRow], ['uploaded-wide', uploadedRow]]) {
      const thumbnail = row.locator('.gallery-card-open')
      const image = thumbnail.locator('img').first()
      await image.waitFor()
      await image.evaluate(element => element.complete && element.naturalWidth > 0
        ? element.decode?.()
        : new Promise((resolve, reject) => {
            element.addEventListener('load', () => resolve(element.decode?.()), { once: true })
            element.addEventListener('error', () => reject(new Error(`thumbnail failed to load: ${element.currentSrc || element.src}`)), { once: true })
          }))
      const geometry = await thumbnail.evaluate(element => {
        const image = element.querySelector('img')
        const buttonBox = element.getBoundingClientRect()
        const imageBox = image.getBoundingClientRect()
        return {
          button: { width: buttonBox.width, height: buttonBox.height },
          image: { width: imageBox.width, height: imageBox.height },
          objectFit: getComputedStyle(image).objectFit,
          complete: image.complete,
          natural: { width: image.naturalWidth, height: image.naturalHeight },
          source: image.currentSrc || image.src,
        }
      })
      assert.deepEqual(geometry.button, expectedThumbnail, `${kind} thumbnail button escaped its fixed list slot at ${suffix(viewport)}`)
      assert.deepEqual(geometry.image, expectedThumbnail, `${kind} image escaped its fixed list slot at ${suffix(viewport)}`)
      assert.equal(geometry.objectFit, 'contain', `${kind} image no longer preserves the complete card at ${suffix(viewport)}`)
      assert.equal(geometry.complete, true, `${kind} image did not complete at ${suffix(viewport)}`)
      assert.deepEqual(geometry.natural, kind === 'built-in' ? { width: 500, height: 700 } : { width: 2400, height: 400 },
        `${kind} image decoded the wrong controlled source at ${suffix(viewport)}`)
      assert.match(geometry.source, kind === 'built-in' ? /\/api\/site\/media\/qa-built-in\/thumbnail\/builtin\.svg$/ : /^data:image\/svg\+xml/,
        `${kind} image used an uncontrolled source at ${suffix(viewport)}`)
      thumbnailEvidence.push({ viewport, kind, ...geometry })
    }
    await builtInRow.getByRole('button', { name: '查看吕布详情' }).click()
    await page.locator('.catalog-detail-dialog').waitFor()
    await page.getByRole('button', { name: '关闭卡牌详情' }).click()
    assert.equal(await builtInRow.getByRole('button', { name: '查看吕布详情' }).evaluate(el => document.activeElement === el), true, '关闭详情后没有回到卡图按钮')
    await builtInRow.getByRole('button', { name: '资料详情' }).click()
    await builtInRow.getByRole('button', { name: '编辑资料' }).click()
    const editor = page.locator('.art-editor')
    await editor.getByLabel('画师').fill(`内建画师-${viewport.width}`)
    await editor.getByLabel('联动', { exact: true }).fill(`联动-${viewport.width}`)
    if (viewport.width === 1440) {
      await editor.getByRole('button', { name: '新建产品' }).click()
      const productDialog = page.locator('.product-dialog')
      await productDialog.getByLabel('收录产品名称').fill('新建联动产品')
      assert.equal(await productDialog.getByLabel('产品分类').count(), 0, 'gallery product must not require a merchandise category')
      await page.evaluate(() => { window.__panelQa.failNextProductsRefresh(); window.__panelQa.delayNextProductSave() })
      await productDialog.getByRole('button', { name: '保存并选用' }).click()
      await page.waitForFunction(() => window.__panelQa.calls.saveProduct.length === 1)
      await productDialog.getByRole('button', { name: '关闭' }).click()
      await page.waitForTimeout(160)
      assert.equal(await editor.locator('input[type="checkbox"][value="legacy:product-new"]').count(), 0, 'late product response mutated the closed editor')
      await editor.getByRole('button', { name: '新建产品' }).click()
      await productDialog.getByText(/收录产品已创建/).waitFor()
      await productDialog.getByRole('button', { name: '重试回选已建产品' }).click()
      await productDialog.getByRole('button', { name: '重试回选已建产品' }).click()
      assert.equal(await page.evaluate(() => window.__panelQa.calls.publishArticle.length), 0, 'product draft was published from gallery workflow')
      assert.equal(await page.evaluate(() => window.__panelQa.calls.saveArticle.length), 0, 'gallery workflow created merchandise')
      assert.equal(await page.evaluate(() => window.__panelQa.calls.saveProduct.length), 1, 'product refresh retry created a duplicate gallery product')
      assert.equal(await editor.locator('input[type="checkbox"][value="legacy:product-new"]').isChecked(), true, 'new product draft was not selected by exact site id')
    }
    const secondProduct = editor.locator('input[type="checkbox"][value="legacy:qa-b"]')
    const secondRarity = editor.locator('input[type="checkbox"][value="rarity-sp"]')
    await secondProduct.check()
    await secondRarity.check()
    await editor.getByRole('button', { name: '保存卡片资料' }).click()
    const confirm = page.locator('dialog.admin-risk-dialog')
    await confirm.getByRole('button', { name: '保存并同步画廊' }).click()
    await page.waitForFunction(() => window.__panelQa.calls.metadata.length === 1)
    const metadata = await page.evaluate(() => window.__panelQa.calls.metadata[0])
    assert.deepEqual(metadata, { alternateArtId: 'catalog-alt:S01-0101b', productIds: viewport.width === 1440 ? ['catalog:qa-a', 'legacy:product-new', 'legacy:qa-b'] : ['catalog:qa-a', 'legacy:qa-b'], rarityIds: ['rarity-ur', 'rarity-sp'], artist: `内建画师-${viewport.width}`, collaboration: `联动-${viewport.width}` }, `built-in metadata request mismatch at ${suffix(viewport)}`)
    await builtInRow.getByRole('button', { name: '资料详情' }).click()
    const registryText = await page.getByRole('dialog', { name: '卡片资料' }).innerText()
    await page.keyboard.press('Escape')
    assert.match(registryText, /同名产品[\s\S]*同名产品/, `same-name cross-source products were merged at ${suffix(viewport)}`)
    assert.match(registryText, /UR[\s\S]*SP/, `reused rarities were not re-read at ${suffix(viewport)}`)
    assert.match(registryText, new RegExp(`画师：内建画师-${viewport.width}`), `built-in artist was not re-read at ${suffix(viewport)}`)
    if (viewport.width === 1440) {
      await uploadedRow.getByRole('button', { name: '资料详情' }).click()
      await uploadedRow.getByRole('button', { name: '编辑资料' }).click()
      await editor.getByLabel('画师').fill('上传画师更新')
      await editor.getByRole('button', { name: '保存卡片资料' }).click()
      await confirm.getByRole('button', { name: '保存并同步画廊' }).click()
      await page.waitForFunction(() => window.__panelQa.calls.metadata.length === 2)
      assert.equal(await page.evaluate(() => window.__panelQa.calls.metadata[1].artist), '上传画师更新', 'uploaded alternate-art artist was not submitted')
    }
    await builtInRow.getByRole('button', { name: '资料详情' }).click()
    await builtInRow.getByRole('button', { name: '更换卡图' }).click()
    const imageDialog = page.locator('.image-dialog')
    await imageDialog.locator('.media-choice-trigger').click()
    await page.getByRole('dialog', { name: '选择已上传素材', exact: true }).getByRole('button', { name: /联动卡图/ }).click()
    await imageDialog.getByRole('button', { name: '确认更换' }).click()
    await confirm.getByRole('button', { name: '确认更换卡图' }).click()
    await page.waitForFunction(() => window.__panelQa.calls.saveImage.length === 1)
    assert.deepEqual(await page.evaluate(() => window.__panelQa.calls.saveImage[0]), { alternateArtId: 'catalog-alt:S01-0101b', mediaAssetId: 'media-gallery' })
    if (viewport.width === 1440) {
      await builtInRow.getByRole('button', { name: '资料详情' }).click()
      await builtInRow.getByRole('button', { name: '更换卡图' }).click()
      await imageDialog.getByRole('button', { name: '恢复系统卡图' }).click()
      await confirm.getByRole('button', { name: '恢复系统卡图' }).click()
      await page.waitForFunction(() => window.__panelQa.calls.saveImage.length === 2)
      assert.equal(await page.evaluate(() => window.__panelQa.calls.saveImage[1].mediaAssetId), '', 'catalog image restore did not clear only the override')
    }
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1), false, `admin panel overflow at ${suffix(viewport)}`)
    if (viewport.width === 1440) {
      await page.getByRole('button', { name: '上传新卡 / 异画' }).click()
      await editor.getByLabel('条目类型').selectOption('gallery-card')
      await editor.getByLabel('编号').fill('COLLAB-PANEL-001')
      await editor.getByLabel('联动卡名称').fill('后台联动卡测试')
      await editor.getByLabel('画师').fill('联动画师更新')
      await editor.getByLabel('联动卡卡效').fill('仅展示但不接入结算的联动卡效。')
      await editor.locator('input[type="checkbox"][value="catalog:qa-a"]').check()
      await editor.locator('input[type="checkbox"][value="legacy:qa-b"]').check()
      await editor.locator('input[type="checkbox"][value="rarity-ur"]').check()
      await editor.locator('input[type="checkbox"][value="rarity-sp"]').check()
      await editor.locator('.media-choice-trigger').click()
      await page.getByRole('dialog', { name: '选择已上传素材', exact: true }).getByRole('button', { name: /联动卡图/ }).click()
      await page.evaluate(() => window.__panelQa.failNextGalleryMetadata())
      const callsBeforeGallery = await page.evaluate(() => ({ saveArt: window.__panelQa.calls.saveArt.length, metadata: window.__panelQa.calls.metadata.length }))
      await editor.getByRole('button', { name: '保存卡片资料' }).click()
      const galleryConfirm = page.locator('dialog.admin-risk-dialog')
      await galleryConfirm.getByRole('button', { name: '保存并同步画廊' }).click()
      await page.waitForFunction(before => window.__panelQa.calls.saveArt.length === before.saveArt + 1 && window.__panelQa.calls.metadata.length === before.metadata + 1, callsBeforeGallery)
      await galleryConfirm.getByText('注入：元数据暂时保存失败').waitFor()
      assert.equal(await editor.locator('input[type="checkbox"][value="catalog:qa-a"]').isChecked(), true, 'product selection was lost after metadata failure')
      assert.equal(await editor.locator('input[type="checkbox"][value="legacy:qa-b"]').isChecked(), true, 'second product selection was lost after metadata failure')
      assert.equal(await editor.locator('input[type="checkbox"][value="rarity-ur"]').isChecked(), true, 'rarity selection was lost after metadata failure')
      assert.equal(await editor.locator('input[type="checkbox"][value="rarity-sp"]').isChecked(), true, 'second rarity selection was lost after metadata failure')
      assert.equal(await galleryConfirm.getByRole('button', { name: '保存并同步画廊' }).count(), 0, 'failed review must not allow a second submission')
      await galleryConfirm.getByRole('button', { name: '关闭', exact: true }).click()
      await editor.getByRole('button', { name: '保存卡片资料' }).click()
      await galleryConfirm.getByText('gallery-new', { exact: true }).waitFor()
      await galleryConfirm.getByRole('button', { name: '保存并同步画廊' }).click()
      await page.waitForFunction(before => window.__panelQa.calls.saveArt.length === before.saveArt + 2 && window.__panelQa.calls.metadata.length === before.metadata + 2, callsBeforeGallery)
      const calls = await page.evaluate(() => window.__panelQa.calls)
      const createCalls = calls.saveArt.slice(callsBeforeGallery.saveArt)
      const createMetadata = calls.metadata.slice(callsBeforeGallery.metadata)
      assert.equal(createCalls[0].kind, 'gallery-card')
      assert.equal(createCalls[0].baseCardId, '')
      assert.equal(createCalls[0].effect, '仅展示但不接入结算的联动卡效。')
      assert.equal(createCalls[0].id, undefined, 'first create unexpectedly had an id')
      assert.equal(createCalls[1].id, 'gallery-new', 'retry did not update the stable id returned by the first save')
      assert.deepEqual(createMetadata[0], { alternateArtId: 'gallery-new', productIds: ['catalog:qa-a', 'legacy:qa-b'], rarityIds: ['rarity-ur', 'rarity-sp'], artist: '联动画师更新', collaboration: '' })
      assert.deepEqual(createMetadata[1], createMetadata[0], 'retry lost the original product or rarity selections')
      assert.equal(createMetadata[0].artist, '联动画师更新', 'collaboration artist was not saved through metadata')
      assert.equal(calls.grant.length, 0, 'gallery card unexpectedly called grant API')
      assert.equal(calls.saveRarity.length, 0, 'reusing rarity unexpectedly created a new rarity definition')
      await page.getByRole('button', { name: '常规卡', exact: true }).click()
      await page.getByRole('heading', { name: '常规卡画廊资料' }).waitFor()
      const regularRow = page.locator('.regular-gallery-workspace .gallery-list article').filter({ hasText: 'S01-0101' })
      await regularRow.getByRole('button', { name: '资料详情' }).click()
      await regularRow.getByRole('button', { name: '编辑资料' }).click()
      const regularEditor = page.getByRole('dialog', { name: '编辑常规卡画廊资料' })
      await regularEditor.getByLabel('画师').fill('常规卡画师更新')
      await regularEditor.locator('input[type="checkbox"][value="legacy:qa-b"]').check()
      await regularEditor.locator('input[type="checkbox"][value="rarity-sp"]').check()
      await regularEditor.getByRole('button', { name: '保存画廊资料' }).click()
      await confirm.getByRole('button', { name: '保存画廊资料' }).click()
      await page.waitForFunction(() => window.__panelQa.calls.regularMetadata.length === 1)
      assert.deepEqual(await page.evaluate(() => window.__panelQa.calls.regularMetadata[0]), { cardId: 'S01-0101', productIds: ['catalog:qa-a', 'legacy:qa-b'], rarityIds: ['rarity-ur', 'rarity-sp'], artist: '常规卡画师更新', collaboration: '' })
      assert.equal(await page.evaluate(() => window.__panelQa.calls.metadata.length), callsBeforeGallery.metadata + 2, 'regular-card save leaked into alternate-art metadata API')
      await regularRow.getByRole('button', { name: '资料详情' }).click()
      assert.match(await page.getByRole('dialog', { name: '卡片资料' }).innerText(), /画师：常规卡画师更新/, 'regular-card metadata was not re-read in its separate list')
      await page.keyboard.press('Escape')
      await page.getByRole('button', { name: '管理收录产品' }).click()
      const filterDialog = page.getByRole('dialog', { name: '管理收录产品' })
      await filterDialog.getByRole('checkbox', { name: /同名产品 卡牌系列 · 卡牌目录/ }).uncheck()
      await page.waitForFunction(() => window.__panelQa.calls.filterVisibility.length === 1)
      assert.deepEqual(await page.evaluate(() => window.__panelQa.calls.filterVisibility[0]), { productId: 'catalog:qa-a', showInGalleryFilter: false, releaseOrder: undefined })
      await filterDialog.getByRole('button', { name: '完成' }).click()
      await regularRow.getByRole('button', { name: '资料详情' }).click()
      await regularRow.getByRole('button', { name: '更换画廊卡图' }).click()
      await imageDialog.locator('.media-choice-trigger').click()
      await page.getByRole('dialog', { name: '选择已上传素材', exact: true }).getByRole('button', { name: /联动卡图/ }).click()
      await imageDialog.getByRole('button', { name: '确认更换' }).click()
      await confirm.getByRole('button', { name: '确认更换卡图' }).click()
      await page.waitForFunction(() => window.__panelQa.calls.saveRegularImage.length === 1)
      assert.deepEqual(await page.evaluate(() => window.__panelQa.calls.saveRegularImage[0]), { cardId: 'S01-0101', mediaAssetId: 'media-gallery' })
      await page.screenshot({ path: path.join(output, 'admin-panel-native-flow-1440x900.png'), fullPage: true })
    }
    report.push({ viewport, taskWorkspace: true, productDraftSelectedWithoutPublish: viewport.width === 1440, imageReplacement: true, imageRestore: viewport.width === 1440, builtInMetadataRoundTrip: true, galleryEffectSaved: viewport.width === 1440, metadataFailureRetryStableId: viewport.width === 1440, regularCardSeparateWorkspace: viewport.width === 1440, regularCardMetadataAndImage: viewport.width === 1440, productFilterVisibility: viewport.width === 1440 })
  }
  await page.setViewportSize({ width: 1440, height: 900 })
  await page.goto(`http://127.0.0.1:${port}/__alternate_art_gallery_closeout__`)
  await page.getByRole('tab', { name: '画廊' }).click()
  const productFilter = page.getByLabel('收录产品')
  assert.equal(await productFilter.locator('option', { hasText: 'QA产品甲' }).count(), 1, 'visible product was missing from player filter')
  assert.equal(await productFilter.locator('option', { hasText: 'QA产品乙' }).count(), 0, 'hidden product remained in player filter')
  const search = page.getByPlaceholder('卡名、编号或效果文字')
  await search.fill('联动画廊测试')
  const collaborationCard = page.locator('.archive-gallery-card').filter({ hasText: '联动画廊测试' })
  await collaborationCard.waitFor()
  await collaborationCard.press('Enter')
  const modal = page.locator('.archive-modal')
  await modal.waitFor()
  assert.equal(await modal.locator('[data-gallery-card-effect]').count(), 1, 'standalone collaboration effect was not rendered in the real detail component')
  assert.match(await modal.innerText(), /效果[\s\S]*独立撰写的联动卡效/, 'standalone collaboration effect text was not shown')
  assert.match(await modal.locator('[data-gallery-artist]').innerText(), /画师\s*联动画师/, 'standalone collaboration artist was not shown')
  assert.match(await modal.locator('[data-gallery-collaboration]').innerText(), /联动\s*独立联动/)
  await page.getByRole('button', { name: '关闭卡牌详情' }).click()
  await search.fill('QA产品甲')
  const historicalCard = page.locator('.archive-gallery-card').filter({ hasText: 'S01-0101b' })
  await historicalCard.waitFor()
  assert.match(await historicalCard.locator('img').getAttribute('src'), /\/api\/site\/media\/media-override\//, 'built-in image override was not consumed by the public gallery card')
  await historicalCard.click()
  const detail = page.locator('.archive-detail')
  assert.match(await detail.innerText(), /QA产品甲[\s\S]*QA产品乙/, 'historical built-in product overlay was not consumed by gallery detail')
  assert.match(await detail.innerText(), /终极罕贵[\s\S]*特别罕贵/, 'historical built-in rarity overlay was not consumed by gallery detail')
  assert.match(await detail.locator('[data-gallery-artist]').innerText(), /画师\s*内建画师/, 'historical built-in artist overlay was not consumed by gallery detail')
  assert.match(await detail.locator('[data-gallery-collaboration]').innerText(), /联动\s*内建联动/)
  await search.fill('ALT-QA-MULTI')
  const customCard = page.locator('.archive-gallery-card').filter({ hasText: 'ALT-QA-MULTI' })
  await customCard.waitFor()
  await customCard.click()
  assert.deepEqual(await detail.locator('.archive-decks p').allTextContents(), ['同名产品', '同名产品'], 'same-name product associations were merged or dropped')
  assert.match(await detail.innerText(), /终极罕贵 \/ 特别罕贵/, 'custom alternate-art rarities did not override the base rarity')
  assert.match(await detail.locator('[data-gallery-artist]').innerText(), /画师\s*上传画师/, 'uploaded alternate-art artist was not consumed by gallery detail')
  assert.match(await detail.locator('[data-gallery-collaboration]').innerText(), /联动\s*上传联动/)
  await search.fill('旧字段产品')
  await page.locator('.archive-gallery-card').filter({ hasText: 'S01-0104a' }).click()
  assert.match(await detail.innerText(), /旧字段产品/, 'old single productName fallback was lost')
  assert.match(await detail.innerText(), /\bN\b/, 'missing rarity field incorrectly cleared the static archive rarity')
  await search.fill('S01-0117a')
  await page.locator('.archive-gallery-card').filter({ hasText: 'S01-0117a' }).click()
  assert.equal(await detail.locator('.archive-decks').count(), 0, 'explicit empty products failed to clear static archive products')
  assert.doesNotMatch(await detail.locator('.archive-tags').innerText(), /\bN\b/, 'explicit empty rarities failed to clear static archive rarity')
  await page.screenshot({ path: path.join(output, 'gallery-card-and-built-in-metadata-1440x900.png'), fullPage: true })
  report.push({ viewport: { width: 1440, height: 900 }, standaloneGalleryCard: true, displayOnlyEffect: true, builtInMetadataOverlay: true, customMetadataOverlay: true, oldFieldFallback: true, explicitClear: true, sameNameProductsRetained: true, hiddenProductRemovedOnlyFromFilter: true })
  assert.equal(pageErrors.length, 0, `page errors: ${pageErrors.join(' | ')}`)
  assert.equal(consoleProblems.filter(message => /duplicate keys|same key/i.test(message)).length, 0, `duplicate-key console warnings: ${consoleProblems.join(' | ')}`)
  const cardImageAborts = failedRequests.filter(request => request.resourceType === 'image' && request.errorText === 'net::ERR_ABORTED')
  const cardImageFailures = failedRequests.filter(request => request.resourceType === 'image' && request.errorText !== 'net::ERR_ABORTED')
  assert.equal(cardImageFailures.length, 0, `card image requests failed: ${JSON.stringify(cardImageFailures)}`)
  assert.equal(thumbnailEvidence.length, 6, 'thumbnail evidence must cover two sources across three viewports')
  const afterSourceHashes = sourceHashes()
  assert.deepEqual(afterSourceHashes, beforeSourceHashes, 'verification mutated its source inputs')
  finalPayload = { status: 'passed', resumedAfterAccounts: resumeAfterAccounts, report, thumbnailEvidence, pageErrors, consoleProblems, failedRequests,
    expectedInjectedBusinessFailures: ['product refresh retry', 'gallery metadata retry'], cardImageAborts, cardImageFailures,
    beforeSourceHashes, afterSourceHashes, apiMode: 'in-memory synthetic adminApi methods; no real HTTP persistence' }
} finally {
  await browser?.close()
  await server.close()
}
if (finalPayload) {
  finalPayload.lifecycle = { browserClosed: true, serverClosed: true }
  fs.writeFileSync(path.join(output, 'report.json'), JSON.stringify(finalPayload, null, 2))
  console.log(JSON.stringify({ status: 'passed', output, checks: finalPayload.report.length, lifecycle: finalPayload.lifecycle }, null, 2))
}
