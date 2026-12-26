import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { createPublicRevealPresentationTracker, findLinkedPublicContinuationParent, canShareRevealCaption, publicRevealSummary } from '../src/l12/game/publicRevealPresentation.ts'
import { effectResultPresentationText } from '../src/l12/game/effectResultPresentation.ts'

const publicCard = { instanceId:'focused-oiran-public-card', cardId:'S01-0212', name:'合成公开高天原军团',
  cardType:'legion', faction:'gaotianyuan', cost:1, baseTroops:2000, troops:2000, disasterLevel:0, tapped:false, summonRound:0 }
const abilityId = 'S01-0419:ability:play:97db2728de7886de'
const event = (sequence, type, overrides = {}) => ({
  sequence, type, playerIndex:0, text:type === 'reveal' ? '展示并加入手牌' : '加入手牌结果',
  effectAbilityId:abilityId, effectSceneId:`${abilityId}:presentation:${type === 'reveal' ? 'reveal-add' : 'search-add'}`,
  cards:[publicCard], ...overrides,
})
{
  const caption = (sequence, overrides, text = '天灾值 +1') => ({
    event: event(sequence, 'effect-result', overrides), text,
  })
  const a = caption(1), b = caption(2)
  assert.equal(publicRevealSummary([a, a]), '天灾值 +1')
  assert.equal(publicRevealSummary([a, b, a, caption(3), b]), '天灾值 +1 ×3')
  const distinct = '〈合成公开高天原军团〉：天灾值 +1'
  assert.equal(publicRevealSummary([a, caption(2, {}, '抽牌'), caption(3)]),
    [distinct, '抽牌', distinct].join('\n'))
  for (const other of [{ playerIndex: 1 }, { effectSegmentIndex: 2 }, { effectBranchId: 'second' },
    { cards: [{ ...publicCard, instanceId: 'second-copy' }] }]) {
    assert.equal(publicRevealSummary([a, caption(2, other)]), [distinct, distinct].join('\n'))
  }
  const hidden = { ...publicCard, instanceId: 'secret', name: '秘密卡', hidden: true }
  const semantic = { sourceInstanceId: publicCard.instanceId, targetName: hidden.name, targetInstanceId: hidden.instanceId }
  const redacted = caption(2, { cards: [publicCard, hidden], playerLogSemantic: semantic })
  assert.equal(publicRevealSummary([a, redacted]), [distinct, distinct].join('\n'))
  assert.equal(publicRevealSummary([a, caption(2, { cards: [hidden], playerLogSemantic: semantic })]),
    [distinct, '天灾值 +1'].join('\n'))
  assert.equal(publicRevealSummary([a, caption(2, { playerLogSemantic: { ...semantic, sourceInstanceId: 'mismatch' } })]),
    '天灾值 +1 ×2')
}
console.log('Public reveal captions: sequence, count, order, source, segment and privacy passed.')
{
  const source = { ...publicCard, instanceId:'master-0', name:'天照大神', cardId:'S01-04M1' }
  const receipt = (index, extra={}, paid='消耗1士气') => {
    const e = event(index === 1 ? 17 : 29, 'effect-result', {
      cards:[source], playerLogGroupId:'stack-1', effectAbilityId:'S01-04M1:ability:static:2c285709f5669922',
      effectText:index===1?'天照大神：令已声明的对方军团本回合费用-1':'天照大神：随后击杀已声明的费用为0军团',
      effectSegmentIndex:index, effectSegmentCount:2, effectResultStatus:index===1?'resolved':'skipped',
      playerLogSemantic:{sourceInstanceId:'master-0', outcomeLabel:
        (index===1?'':'原因：费用降低结算后没有费用为0的合法军团；') + '已支付费用：' + paid}, ...extra,
    })
    return {event:e, text:effectResultPresentationText(e,e.cards[0])}
  }
  const a = receipt(1), b = receipt(2)
  const restricted = publicRevealSummary([receipt(2,{effectText:'选择对方最多2张休整的军团，在下个对方重置阶段无法转为活跃'})])
  assert.match(restricted,/跳过限制重置/)
  assert.doesNotMatch(restricted,/跳过转为活跃/)
  const history = new Map()
  const combined = publicRevealSummary([a,b,b], history)
  assert.equal(combined, '天照大神：1/2 令对方军团本回合费用-1 · 消耗1士气\n2/2 跳过击杀 · 降费后没有可选的0费军团')
  assert.equal(publicRevealSummary([a,b],history), combined, 'stable when the live banner is rebuilt')
  assert.doesNotMatch(publicRevealSummary([b],history), /消耗1士气/)
  assert.match(publicRevealSummary([b]), /消耗1士气/, 'a new view may not assume it has shown the cost')
  for (const change of [{playerIndex:1},{playerLogGroupId:'stack-2'},{playerLogGroupId:undefined},
    {effectAbilityId:'other'},{effectSegmentIndex:1},{effectSegmentCount:undefined}]) {
    assert.equal(publicRevealSummary([a,receipt(2,change)]).split('消耗1士气').length,3)
  }
  const other = {...source,instanceId:'master-1'}
  assert.equal(publicRevealSummary([a,receipt(2,{cards:[other],playerLogSemantic:{sourceInstanceId:'master-1',
    outcomeLabel:'已支付费用：消耗1士气'}})]).split('消耗1士气').length,3)
  assert.match(publicRevealSummary([a,receipt(2,{},'消耗1士气；弃置1张手牌')]),/弃置1张手牌/)
  assert.match(publicRevealSummary([a,receipt(2,{},'消耗2士气')]), /消耗2士气/)
  assert.doesNotMatch(publicRevealSummary([receipt(2,{cards:[{...source,hidden:true}]})]), /消耗1士气/)
  assert.match(publicRevealSummary([receipt(1,{effectText:'我方 回合1次 可消耗1士气：抽取1张牌。'})]), /抽取1张牌 · 消耗1士气$/)
  assert.equal(publicRevealSummary([{...a,text:'1张神力翻为士气'}]), '1张神力翻为士气')
  assert.equal(publicRevealSummary([receipt(1,{effectText:'我方 回合1次 可消耗2士气：抽取1张牌。'},'消耗2神力')]), '1/2 抽取1张牌 · 消耗2神力')
  assert.match(publicRevealSummary([receipt(1,{effectText:'若对方场上有军团，可消耗1士气：抽取1张牌。'})]), /若对方场上有军团/)
  assert.equal(publicRevealSummary([receipt(1,{effectText:'主动休整 抽取1张牌。'},'休整〈天照大神〉')]), '1/2 抽取1张牌 · 休整〈天照大神〉')
  assert(!canShareRevealCaption([a],receipt(2,{playerPresentationFactSequences:[19]})))
  assert.match(publicRevealSummary([receipt(2,{effectText:'随后击杀1张当前费用为0的军团',
    playerLogSemantic:{sourceInstanceId:'master-0',outcomeLabel:'原因：开始处理该段时没有合法对象'}})]), /跳过击杀 · 没有可选目标/)
  assert.match(publicRevealSummary([receipt(2,{effectText:'登场时 查看下1张天灾卡。随后，可选择将天灾值增加或减少1点',
    effectResultStatus:'declined'})]), /调整天灾值未发动/)
}


{
  const cap = (type, text, extra={}) => ({ event:event(2,type,extra), text })
  const first = [{event:event(1,'effect-result'),text:'天灾值 +1'}]
  assert(canShareRevealCaption(first,cap('effect-result','天灾值 +1')))
  for (const type of ['reveal','search']) {
    assert(!canShareRevealCaption(first,cap(type,'公开')))
    assert(!canShareRevealCaption([cap(type,'公开')],cap('effect-result','结果')))
  }
  assert(!canShareRevealCaption(first,cap('effect-result','较长的独立结算'.repeat(18))))
  const ability = (cardId,id,text,hidden=false) => publicRevealSummary([cap('effect-result',text,{
    effectAbilityId:id, cards:[{...publicCard,cardId,hidden}]
  })])
  const ref = 'S02-0611:ability:enter:0cc32f023a1b4f11'
  assert.equal(ability('S02-0611',ref,'获得ABILITY 3'), '获得免死')
  assert.equal(ability('S02-0612','S02-0612:ability:enter:af81d1bed4470503','获得ABILITY 3'), '获得冲锋')
  assert.equal(ability('S02-0611',ref,'获得ABILITY 2'), '获得卡面效果')
  assert.equal(ability('S02-0611',ref,'获得ABILITY 3',true), '获得卡面效果')
  assert.equal(ability('S02-0612',ref,'获得ABILITY 3'), '获得卡面效果')
  assert.equal(ability('S02-0614','other','可选择ABILITY 4或ABILITY 5。'), '可选择一项效果。')
}

const classify = (...events) => {
  const tracker = createPublicRevealPresentationTracker()
  return events.map(item => tracker.classify(item))
}
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'search')), [
  { kind:'full-card' },
  { kind:'linked-continuation', parentSequence:1 },
], 'the proven producer pair must carry its exact parent presentation sequence')
assert.deepEqual(classify(event(1, 'reveal'), event(3, 'search')), [
  { kind:'full-card' }, { kind:'linked-continuation', parentSequence:1 },
],
  'one intervening private hand-add sequence still belongs to the producer transaction')
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'search'), event(3, 'reveal'), event(4, 'search')),
  [
    { kind:'full-card' }, { kind:'linked-continuation', parentSequence:1 },
    { kind:'full-card' }, { kind:'linked-continuation', parentSequence:3 },
  ], 'a later real reveal must present again with its own parent identity')
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'reveal'), event(3, 'search')),
  [{ kind:'full-card' }, { kind:'full-card' }, { kind:'full-card' }],
  'ambiguous independent activations must never be joined by proximity')
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'effect-result'), event(3, 'search')),
  [{ kind:'full-card' }, { kind:'full-card' }, { kind:'full-card' }],
  'an interleaved presentation must preserve the conservative fallback')
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'search', { effectAbilityId:'other' })),
  [{ kind:'full-card' }, { kind:'full-card' }])
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'search', { playerIndex:1 })),
  [{ kind:'full-card' }, { kind:'full-card' }])
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'search', { cards:[{ ...publicCard, instanceId:'other' }] })),
  [{ kind:'full-card' }, { kind:'full-card' }])
assert.deepEqual(classify(event(1, 'reveal'), event(2, 'search', { effectSceneId:undefined })),
  [{ kind:'full-card' }, { kind:'full-card' }])
assert.deepEqual(classify(event(1, 'reveal'), event(4, 'search')),
  [{ kind:'full-card' }, { kind:'full-card' }], 'a wider event gap is not a proven shared presentation')
assert.deepEqual(classify(event(1, 'reveal', { cards:[{ ...publicCard, hidden:true }] }), event(2, 'search')),
  [{ kind:'full-card' }, { kind:'full-card' }], 'hidden identity must not authorize presentation linking')
{
  const tracker = createPublicRevealPresentationTracker()
  assert.deepEqual(tracker.classify(event(1, 'reveal')), { kind:'full-card' })
  tracker.reset()
  assert.deepEqual(tracker.classify(event(2, 'search')), { kind:'full-card' },
    'recovery or match reset must clear pending correlation')
}

const parentItem = { sequence:1, linkedContinuationTexts:[] }
const unrelatedItem = { sequence:2, linkedContinuationTexts:[] }
const linkedDecision = { kind:'linked-continuation', parentSequence:1 }
assert.equal(findLinkedPublicContinuationParent(linkedDecision, new Map([[1, parentItem]]), [parentItem]), parentItem,
  'the exact parent may be reused while it is the current tail of this delivered batch')
assert.equal(findLinkedPublicContinuationParent(linkedDecision, new Map([[1, parentItem]]), [parentItem, unrelatedItem]), null,
  'a continuation must not jump across another authoritative presentation reservation')
assert.equal(findLinkedPublicContinuationParent(linkedDecision, new Map(), [parentItem]), null,
  'a parent from an earlier snapshot or already-started presentation cannot be joined retroactively')
assert.equal(findLinkedPublicContinuationParent({ kind:'full-card' }, new Map([[1, parentItem]]), [parentItem]), null,
  'an unproven event must retain the conservative independent fallback')

const gameBoard = readFileSync(new URL('../src/l12/game/GameBoard.vue', import.meta.url), 'utf8')
assert.ok(gameBoard.includes('publicRevealPresentationTracker.reset()'), 'match/recovery reset clears the correlation')
assert.ok(gameBoard.includes('const publicRevealDecision = publicRevealPresentationTracker.classify(event)'),
  'the authoritative public event queue keeps the exact tracker decision')
assert.ok(gameBoard.includes('findLinkedPublicContinuationParent(publicRevealDecision, batchParents, publicRevealQueue)'),
  'a continuation may join only its exact queued parent from the same delivered batch and queue tail')
assert.ok(gameBoard.includes('parent.linkedContinuationTexts.push(publicRevealText(event))'),
  'the proven child keeps its result text inside the parent presentation')
assert.ok(gameBoard.includes("text: [next.text, ...next.linkedContinuationTexts].join('\\n')"),
  'the one shared presentation keeps both authoritative texts in sequence order')
assert.ok(gameBoard.includes("linkedPublicContinuation: publicRevealDecision.kind === 'linked-continuation'"),
  'a proven late or interaction-separated child retains the prior text-only fallback')
assert.ok(gameBoard.includes('reservation: cardPresentationCoordinator.reserve(event.sequence, 10)'),
  'independent and fallback events still reserve their own authority sequence')
assert.ok(gameBoard.includes('if (parent) {') && gameBoard.includes('continue'),
  'a successfully folded child does not create a second reservation or queue item')
console.log('Public reveal producer-pair presentation: 17 logic assertions and 7 consumer contracts passed.')
await import('./test-public-effect-card-containment-20261026.mjs')
