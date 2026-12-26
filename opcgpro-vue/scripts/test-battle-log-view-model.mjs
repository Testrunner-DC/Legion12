import assert from 'node:assert/strict'
import './test-battle-log-follow-latest.mjs'
import './test-pd-combat.mjs'
import './test-pd-slot-result.mjs'
import './test-library-return-log.mjs'
import './test-battle-troops-modifier.mjs'
import './test-battle-selected-targets.mjs'
import './test-battle-disaster-value.mjs'
import './test-log-source-mill-20261030.mjs'
import { effectResultPresentationText } from '../src/l12/game/effectResultPresentation.ts'
import { gameOverTitle, PLAYER_LOG_REDLINE_TERMS, playerLogContainsForbiddenTerms, projectLog } from '../src/l12/game/logViewModel.ts'
import { replayGameAt } from '../src/l12/replayModel.ts'
import { diceValuesFromEventText } from '../src/l12/game/board/diceValues.ts'

const card = (name, instanceId = name, hidden = false) => ({
  instanceId, cardId: `ID-${instanceId}`, name, cardType: 'legion', faction: '秩序', cost: 2,
  baseTroops: 4000, troops: 4000, disasterLevel: 0, hidden,
})
const a = card('甲军团', 'a')

const b = card('乙军团', 'b')
const source = card('来源卡', 'source')
const event = (sequence, type, text, cards = [a], playerIndex = 0, extra = {}) => ({ sequence, type, text, cards, playerIndex, ...extra })

// A long history must keep cause details across intervening turns. Projecting
// the same sequence numbers again may have different visibility or ownership.
{
  const head = event(1, 'play', '打出甲军团')
  const middle = Array.from({ length: 400 }, (_, i) => event(i + 2, 'turn-start', '第2回合', [], 1))
  const receipt = event(402, 'draw', '抽取2张牌', [], 0, { causeSequence: 1 })
  const input = [head, ...middle, receipt]
  const rows = projectLog(input, 0, [])
  assert.equal(rows.length, 401)
  assert.equal(rows[0].detail.at(-1).sequence, 402)
  assert.equal(rows[0].actor, '我方')
  assert.equal(rows.at(-1).kind, 'turn')
  const other = projectLog([{ ...head, cards: [b] }, ...middle, { ...receipt, causeSequence: 402 }], 1, [])
  assert.equal(other[0].actor, '对方')
  assert.equal(other[0].detail, undefined)
  assert.equal(other.at(-1).sequence, 402)
  assert(!JSON.stringify(other).includes('甲军团'))
  assert.deepEqual(projectLog([...input].reverse(), 0, []), rows)
}

{
  const rule = '登场时，可以抽取2张牌并获得1枚符文。'
  for (const [you, neutral] of [[0, false], [1, false], [0, true]]) {
    for (const status of [undefined, 'declared', 'failed', 'declined', 'negated', 'skipped']) {
      const [row] = projectLog([event(1, 'effect', status ? '尝试抽取2张牌' : rule, [a], 0,
        { effectText: rule, effectResultStatus: status })], you, ['甲', '乙'], neutral)
      assert.equal(row.effectText, rule)
      assert.equal(row.badges.length, 0, '规则文字或未结算动作不可作为抽牌或符文实收')
      assert.ok(!row.parts.some(p => p.text.includes(rule)))
    }
    const hidden = card('隐藏牌名', 'hidden', true)
    const rows = projectLog([event(2, 'play', '打出', [hidden], 1, { effectText: '隐藏牌名的能力' })], you, ['甲','乙'], neutral)
    assert(!JSON.stringify(rows).includes(hidden.name))
  }
}

{
  const promoted = card('阿喀琉斯·晋升')
  for (const receipt of ['神力实付2', '神力2→1 匠神锻造炉', '神力2→0 奥林匹斯 诸神巅', '神力1→0 匠神锻造炉', '']) {
    const suffix = receipt ? ' ' + receipt : ''
    const promotion = event(9, 'promotion', '甲将〈阿喀琉斯·晋升〉叠放至〈阿喀琉斯〉晋升登场' + suffix, [promoted, a])
    for (const [you, neutral] of [[0, false], [1, false], [0, true]]) {
      const rows = projectLog([promotion], you, ['甲', '乙'], neutral)
      assert.equal(rows.length, 1)
      const text = rows[0].parts.map(p => p.text).join('')
      assert.ok(text.endsWith(receipt ? '晋升登场 · ' + receipt : '晋升登场'))
      assert.equal((text.match(/神力/g) ?? []).length, receipt ? 1 : 0)
    }
  }
}

{
  const replacement = { ...card('复苏的奥西里斯'), cardId: 'S01-02M2' }
  const players = [{ playerIndex: 1, name: '乙' }, { playerIndex: 0, name: '甲' }]
  for (const winner of [0, 1]) {
    const outcome = event(5, 'game-over', '获胜', [], winner)
    const special = event(6, 'special-victory', '特殊胜利', [replacement], winner, { causeSequence: 5 })
    for (const you of [0, 1]) for (const spectator of [false, true]) {
      const actor = spectator ? you === winner ? '下方' : '上方' : you === winner ? '我方' : '对方'
      const rows = projectLog([special, outcome, special], you, [], spectator)
      assert.equal(rows.length, 1)
      assert.equal(rows[0].parts.map(p => p.text).join(''), `〈复苏的奥西里斯〉替换〈伊西斯〉，${actor}达成特殊胜利`)
      assert.equal(projectLog([outcome], you, [], spectator)[0].parts[0].text, actor + '胜利')
      assert.equal(gameOverTitle({ winner, you, players }, spectator, false),
        spectator ? `${actor}（${winner ? '乙' : '甲'}）获胜` : winner === you ? '胜利' : '败北')
    }
    assert.equal(projectLog([outcome, { ...special, playerIndex: 1 - winner }], 0, []).length, 2)
    assert.equal(projectLog([outcome, { ...special, causeSequence: 2 }], 0, []).length, 2)
  }
  assert.equal(gameOverTitle({ winner: null }, true, true), '平局')
  assert.equal(gameOverTitle({ winner: null }, true, false), '对局无效')
}

{
  const thor = { ...card('雷神索尔', 'master-0'), cardId: 'S02-03M1' }
  const ability = {
    effectAbilityId: 'S02-03M1:ability:active:54e6f9c40764f804',
    effectText: '本回合我方所有【阿斯加德】军团在登场时获得ABILITY 3。我方主宰本局无法因效果增加血量。',
    effectSegmentIndex: 1, effectSegmentCount: 1, playerLogGroupId: 'stack-1', playerLogTiming: 'active',
  }
  const declare = event(4, 'effect-activation', '', [thor], 0, { ...ability, effectResultStatus: 'declared' })
  const receipt = event(12, 'effect-result', '', [thor], 0, { ...ability, effectResultStatus: 'resolved',
    playerLogSemantic: { sourceInstanceId: thor.instanceId, outcomeLabel: '已支付费用：消耗2士气' } })
  const shown = projectLog([receipt, declare, receipt], 0, [])
  for (const text of [shown[0].effectText, effectResultPresentationText(receipt, thor)]) {
    assert.match(text, /本回合.*我方.*阿斯加德.*登场时获得冲锋.*主宰本局.*增加血量/)
    assert.doesNotMatch(text, /ABILITY/)
  }
  assert.deepEqual(shown[0].detail[0].parts, [{ text: '已支付费用：消耗2士气' }])
  assert.match(effectResultPresentationText({ ...receipt, effectAbilityId: 'other' }, thor), /ABILITY 3/)
  const failed = { ...receipt, effectResultStatus: 'failed' }
  assert.match(JSON.stringify(projectLog([declare, failed], 0, [])), /未能完成/)
  assert.doesNotMatch(JSON.stringify(shown), /1\/1段完成/)
}

{
  const open = event(29, 'attack', '进攻主宰', [a], 0, { playerCombat: { combatId: 'c', eventKind: 'attack' } })
  const damage = event(36, 'damage', '乙的主宰因进攻失去 1 点血量', [], 1, { causeSequence: 29 })
  const unblocked = event(38, 'defense', '未抵挡', [], 1, {
    playerCombat: { combatId: 'c', eventKind: 'defense', outcomeCode: 'unblocked', masterDamage: 1 },
  })
  const separate = { ...damage, sequence: 35, playerCombat: { eventKind: 'master-damage', outcomeCode: 'effect', masterDamage: 1 } }
  const lines = projectLog([open, separate, damage, unblocked], 0, [])
  assert.equal(lines[0].damage, 1)
  assert.equal(lines[0].detail[0].badges.length, 0)
  const receipts = lines.flatMap(row => [row, ...row.detail ?? []])
    .filter(r => r.kind === 'line' && r.badges.some(b => b.value === '−1点'))
  assert.deepEqual(receipts.map(r => r.sequence), [35, 36])
  assert.equal(projectLog([open, {...damage, text: '主宰受到1点伤害'}, unblocked], 0, [])[0].detail[0].badges.length, 0)
  for (const unrelated of [{...damage, causeSequence: 28}, {...damage, playerIndex: 0}]) {
    const projected = projectLog([open, unrelated, unblocked], 0, [])
    assert.equal(projected.find(row => row.kind === 'combat').detail[0].badges.length, 1)
  }
  assert.equal(projectLog([open, separate, unblocked], 0, [])[0].detail[0].badges.length, 1)
}

// Each unblocked defense should consult only the events inside its attack.
// Also exercise the reconnect path and gaps in the public sequence numbers.
{
  const input = []
  for (let i = 0; i < 160; i++) {
    const start = i * 10 + 1, combatId = 'span-' + start
    input.push(event(start, 'attack', '进攻主宰', [a], 0, { playerCombat: { combatId, eventKind: 'attack' } }))
    input.push(event(start + 3, 'damage', '主宰受到1点伤害', [], 1, { causeSequence: start }))
    input.push(event(start + 5, 'defense', '未抵挡', [], 1, {
      playerCombat: { combatId, eventKind: 'defense', outcomeCode: 'unblocked', masterDamage: 1 },
    }))
  }
  const expected = projectLog(input, 0, [])
  const combats = expected.filter(row => row.kind === 'combat')
  assert.equal(combats.length, 160)
  assert.ok(combats.every(row => row.detail[0].badges.length === 0))
  for (const history of [input, [...input].reverse(), [...input, input[1]]]) {
    let reads = 0
    const observed = history.map(item => ({ ...item, get sequence() { reads++; return item.sequence } }))
    assert.deepEqual(projectLog(observed, 0, []), expected)
    assert.ok(reads < history.length * 40, 'damage attribution revisited the entire history per defense')
  }
}

const representative = [
  event(1, 'turn-start', '第 2 回合'),
  event(2, 'play', '打出甲军团'),
  event(3, 'counter-set', '盖伏'),
  event(4, 'move', '位移2格'),
  event(5, 'put', '登场'),
  event(6, 'promotion', '晋升'),
  event(7, 'draw', '抽取2张牌', []),
  event(8, 'discard', '弃置'),
  event(9, 'grave', '进入墓地'),
  event(10, 'return', '从墓地返回手牌'),
  event(11, 'damage', '受到3点伤害'),
  event(12, 'heal', '恢复2点'),
  event(13, 'morale', '士气增加2'),
  event(14, 'runes', '符文增加1'),
  event(15, 'dice', '掷骰：5点'),
  event(16, 'effect', '兵力+1000', [source]),
  event(17, 'faction-effect', '发动阵营效果', [source]),
  event(18, 'initiative-choice', '选择后手', []),
  event(19, 'mulligan', '调度3张手牌', []),
  event(20, 'disaster', '本局天灾', [source]),
  event(21, 'disaster-active', '天灾生效', [source]),
  event(22, 'game-over', '胜利', [], 0),
]
const rows = projectLog(representative, 0, ['测试甲', '测试乙'])
assert.equal(rows.length, representative.length, 'each representative whitelist event must project exactly once')
assert.equal(rows[0].kind, 'turn')
assert.equal(rows.at(-1).kind, 'line')
assert.equal(rows.at(-1).parts[0].text, '我方胜利')
const movedRow = rows.find(row => row.kind === 'line' && row.sequence === 4)
assert(movedRow?.kind === 'line' && movedRow.parts.some(part => part.text === '已移动'))
assert(movedRow?.kind === 'line' && movedRow.badges.length === 0, 'battlefield movement must omit distance and coordinates')

const cancelled = projectLog([
  event(1, 'cost', '消耗2士气', [], 0),
  event(2, 'effect', '兵力+1000', [source], 0),
  event(3, 'effect-cancelled', '效果取消，未入栈', [source], 0),
], 0, [])
assert.equal(cancelled.length, 1, 'effect mother event must remain while cancellation noise is hidden')
assert(cancelled[0].kind === 'line' && cancelled[0].badges.some(item => item.value === '士气 −2'), 'cost must merge into its effect row')

const immortal = card('免死军团', 'immortal')
const immortalTriggered = projectLog([
  event(1, 'effect', '免死生效并将当前兵力设为1000', [immortal], 0, {
    playerLogSemantic: {
      sourceInstanceId: immortal.instanceId,
      sourceName: immortal.name,
      targetInstanceId: immortal.instanceId,
      targetName: immortal.name,
      actionLabel: '触发 免死',
      outcomeLabel: '兵力变为1000',
    },
  }),
], 0, [])
assert.equal(immortalTriggered.length, 1)
assert.deepEqual(immortalTriggered[0].parts.map(part => part.text), [
  '〈免死军团〉', '触发 免死', '，兵力变为1000',
])
assert.equal(immortalTriggered[0].badges.length, 0,
  'an authoritative set operation must not be presented as a positive troop delta')

const lethalReplacement = projectLog([
  event(1, 'replacement', '内部致命替代审计文本', [immortal], 0, {
    playerLogSemantic: {
      sourceInstanceId: immortal.instanceId,
      sourceName: immortal.name,
      targetInstanceId: immortal.instanceId,
      targetName: immortal.name,
      actionLabel: '触发 致命代替',
      outcomeLabel: '未阵亡且保持原状态',
    },
  }),
], 0, [])
assert.equal(lethalReplacement.length, 1, 'a semantic lethal replacement must remain visible although raw replacement events are hidden')
assert.deepEqual(lethalReplacement[0].parts.map(part => part.text), [
  '〈免死军团〉', '触发 致命代替', '，未阵亡且保持原状态',
])

const masterDamageReplacement = projectLog([
  event(1, 'effect', '内部伤害替换审计文本', [], 0, {
    playerLogSemantic: {
      sourceName: '平阳昭公主',
      targetName: '杨戬',
      actionLabel: '触发 主宰效果',
      outcomeLabel: '〈杨戬〉受到的本次伤害变为2',
    },
  }),
], 0, [])
assert.deepEqual(masterDamageReplacement[0].parts.map(part => part.text), [
  '〈平阳昭公主〉', '触发 主宰效果', '，〈杨戬〉受到的本次伤害变为2',
])
const susanoo = { ...card('须佐之男', 'master-0'), cardType: 'master' }
const kusanagi = card('草薙剑', 'kusanagi-front-buff')
const susanooAttackBuffEvent = event(1, 'effect', '须佐之男使 草薙剑 本次前排进攻兵力 +2000',
  [susanoo, kusanagi], 0, {
    playerLogSemantic: {
      sourceInstanceId: susanoo.instanceId,
      sourceName: susanoo.name,
      targetInstanceId: kusanagi.instanceId,
      targetName: kusanagi.name,
      actionLabel: '触发 进攻加兵力',
      outcomeLabel: '〈草薙剑〉本次前排进攻兵力+2000',
    },
  })
const expectedSusanooWords = ['〈须佐之男〉', '触发 进攻加兵力', '，〈草薙剑〉本次前排进攻兵力+2000']
const susanooOwner = projectLog([susanooAttackBuffEvent], 0, [])
const susanooOpponent = projectLog([susanooAttackBuffEvent], 1, [])
const susanooSpectator = projectLog([susanooAttackBuffEvent], 0, [], true)
assert.deepEqual(susanooOwner[0].parts.map(part => part.text), expectedSusanooWords)
assert.deepEqual(susanooOpponent[0].parts.map(part => part.text), expectedSusanooWords)
assert.deepEqual(susanooSpectator[0].parts.map(part => part.text), expectedSusanooWords)
assert.equal(susanooOwner[0].actor, '我方')
assert.equal(susanooOpponent[0].actor, '对方')
assert.equal(susanooSpectator[0].actor, '下方')
assert.deepEqual(projectLog([{
  ...susanooAttackBuffEvent,
  cards: [kusanagi],
}], 1, []), [], 'a missing or hidden authoritative source must suppress the whole semantic row')
const legacySusanoo = projectLog([
  event(1, 'effect', '须佐之男使 草薙剑 本次前排进攻兵力 +2000', [kusanagi], 0),
], 1, [])
assert.equal(legacySusanoo.length, 1)
assert.equal(legacySusanoo[0].parts.map(part => part.text).join('').includes('须佐之男'), false,
  'legacy audit text must not be parsed to invent the buff source')
assert.equal(legacySusanoo[0].parts.map(part => part.text).join('').includes('+2000'), false,
  'legacy audit text must not be parsed to invent a troop delta')
const hiddenSemanticSource = projectLog([
  event(1, 'effect', '隐藏来源不得公开', [card('未公开响应卡', 'secret-source', true)], 0, {
    playerLogSemantic: {
      sourceInstanceId: 'secret-source',
      sourceName: '未公开响应卡',
      actionLabel: '触发 效果',
      outcomeLabel: '状态改变',
    },
  }),
], 0, [])
assert.equal(hiddenSemanticSource.length, 0, 'semantic metadata must not reveal a source that is still hidden')
const legacyContinuous = projectLog([
  event(1, 'continuous', '秘密来源使目标兵力6000→4000', [source, b], 0),
], 0, [])
assert.deepEqual(legacyContinuous, [],
  'old continuous events without public structured facts must not show a meaningless status or infer targets from audit text')
const structuredContinuous = projectLog([
  event(1, 'continuous', '秘密内部计数', [source], 0, { playerLogSemantic: {
    sourceInstanceId: source.instanceId, actionLabel: '离场',
    outcomeLabel: '本回合含〈陵墓〉名称的军团离场累计2张，登场费用相应降低',
  } }),
], 0, [])
assert(structuredContinuous[0]?.kind === 'line'
  && structuredContinuous[0].parts.map(part => part.text).join('').includes('累计2张'),
  'a current public continuous receipt must remain visible')

const structuredTrialEvents = [
  event(1, 'play', '权威打出事件', [card('加拉哈德', 'galahad')], 0, {
    playerLogGroupId: 'trial:galahad',
    playerLogTiming: 'enter',
  }),
  event(2, 'trial', '不包含中文进度格式的权威事件', [card('加拉哈德', 'galahad')], 0, {
    playerLogGroupId: 'trial:galahad',
    playerLogTiming: 'enter',
    playerLogSemantic: {
      sourceInstanceId: 'galahad',
      sourceName: '加拉哈德',
      actionLabel: '推进试炼',
      outcomeLabel: '试炼 0→2',
    },
  }),
]
const structuredTrialGroup = projectLog(structuredTrialEvents, 0, [])
assert.equal(structuredTrialGroup.length, 1)
assert.deepEqual(structuredTrialGroup[0].parts.map(part => part.text), [
  '打出', '〈加拉哈德〉', '并发动登场时效果，推进试炼，试炼 0→2',
], 'new grouped trial events must render only structured semantics instead of parsing audit text')
const opponentTrialGroup = projectLog(structuredTrialEvents, 1, [])
assert.equal(opponentTrialGroup[0].actor, '对方', 'trial ownership must follow the acting player for the opponent view')
assert.deepEqual(opponentTrialGroup[0].parts.map(part => part.text),
  structuredTrialGroup[0].parts.map(part => part.text), 'both players must receive the same public trial result words')

const hiddenTrialIdentity = projectLog([
  event(1, 'trial', '试炼进度 2 → 3', [], 0, {
    playerLogSemantic: { actionLabel: '推进试炼', outcomeLabel: '试炼 2→3' },
  }),
], 1, [])
assert.equal(hiddenTrialIdentity[0].actor, '对方')
assert.deepEqual(hiddenTrialIdentity[0].parts.map(part => part.text), ['推进试炼', '，试炼 2→3'],
  'an unrevealed trial remains readable without exposing its hidden identity')

const replayState = {
  MatchId: 'trial-replay', RoomCode: 'TRIAL', Players: [],
  Events: structuredTrialEvents.map(item => ({
    Sequence: item.sequence,
    Type: item.type,
    PlayerIndex: item.playerIndex,
    Text: item.text,
    PlayerLogGroupId: item.playerLogGroupId,
    PlayerLogTiming: item.playerLogTiming,
    PlayerLogSemantic: item.playerLogSemantic && {
      ActionLabel: item.playerLogSemantic.actionLabel,
      OutcomeLabel: item.playerLogSemantic.outcomeLabel,
      SourceInstanceId: item.playerLogSemantic.sourceInstanceId,
      SourceName: item.playerLogSemantic.sourceName,
    },
    Cards: item.cards,
  })),
}
const replay = replayGameAt({
  match: { matchId: 'trial-replay', roomCode: 'TRIAL' },
  commands: [{ state: replayState, revision: 1 }],
  viewerPlayerIndex: 0,
}, 0)
assert(replay)
const logWords = rows => rows.map(row => row.kind === 'line'
  ? { actor: row.actor, parts: row.parts.map(part => part.text), badges: row.badges.map(item => item.value) }
  : row)
assert.deepEqual(logWords(projectLog(replay.recentEvents ?? [], 0, [])), logWords(structuredTrialGroup),
  'live and replay trial semantics must project to exactly the same player log rows')


// UI-03a. The chooser and the first player are different seats when choosing second.
{
  const names = ['甲', '乙']
  const choice = (actor, text) => event(3, 'initiative-choice', text, [], actor)
  const result = (entry, first, you = 0, neutral = false, players = names) =>
    logWords(projectLog([entry, { ...entry }], you, players, neutral, first))
  const expected = (actor, text) => [{ actor, parts: [text], badges: [] }]
  for (const chooser of [1, 0]) for (const first of [0, 1]) {
    const pick = chooser === first ? '先攻' : '后攻'
    const text = `${names[chooser]} 选择${pick}；${names[first]} 为先攻玩家`
    const entry = choice(chooser, text)
    const snapshot = replayGameAt({
      match: { matchId: 'initiative', roomCode: 'TEST' },
      commands: [{ state: { Events: [entry], FirstPlayer: first }, revision: 1 }],
    }, 0)
    for (const [you, neutral] of [[0, false], [1, false], [0, true], [1, true]]) {
      const side = seat => seat === you ? (neutral ? '下方' : '我方') : (neutral ? '上方' : '对方')
      const row = expected(side(chooser), chooser === first ? '选择先攻' : `选择后攻，${side(first)}先攻`)
      assert.deepEqual(result(entry, first, you, neutral), row)
      assert.deepEqual(result(choice(chooser, ''), first, you, neutral), row)
      assert.deepEqual(result(snapshot.recentEvents[0], snapshot.firstPlayer, you, neutral), row)
      assert.deepEqual(result(snapshot.recentEvents[0], undefined, you, neutral), row)
    }
  }
  for (const [legacy, first] of [['先攻', 1], ['后攻', 0], ['先手', 1], ['后手', 0]]) {
    assert.deepEqual(result(choice(1, '选择' + legacy), undefined),
      result(choice(1, ''), first))
  }
  const nick = '后手 选择后攻'
  assert.deepEqual(result(choice(1, `${nick} 选择先攻；${nick} 为先攻玩家`), undefined, 0, false, ['甲', nick]),
    expected('对方', '选择先攻'))
  const unknown = expected('对方', '已选择先后攻（结果未记录）')
  const old = replayGameAt({ match: {}, commands: [{ state: { Events: [choice(1, '')] } }] }, 0)
  assert.deepEqual(result(old.recentEvents[0], undefined), unknown)
  assert.deepEqual(result(choice(1, '选择先手'), 0), expected('对方', '选择后攻，我方先攻'))
  for (const text of ['', '未知', '后手玩家', '选择后攻失败', '甲 选择后攻；乙 为先攻玩家']) {
    assert.deepEqual(result(choice(1, text), undefined), unknown)
  }
  assert.deepEqual(result(choice(1, '未知'), -1), unknown)
  assert.deepEqual(result({ ...choice(1, ''), playerIndex: undefined }, 0), expected(null, '我方先攻'))
  assert.deepEqual(result(choice(4, '选择先攻'), undefined), expected(null, '先后攻结果未记录'))
  assert.deepEqual(projectLog([choice(1, '选择先手'), choice(1, '选择后手')], 0, names), [])
}

// UI-03b. The two dice are recorded in seat order, not in viewing order.
{
  const pair = (left, right, names, active) => {
    const suffix = left === right
      ? `平点，双方均为最低玩家，当前回合玩家${names[active]}先处理，再由${names[1 - active]}处理`
      : `最低玩家为${names[left < right ? 0 : 1]}`
    return event(15, 'dice', `〈雷霆天怒〉掷骰：${names[0]} ${left}，${names[1]} ${right}；${suffix}`, [], null)
  }
  const original = pair(5, 1, ['合成甲', '合成乙'], 1)
  assert.deepEqual(diceValuesFromEventText(original.text), [5, 1])
  for (let a = 1; a <= 6; a++) for (let b = 1; b <= 6; b++) {
    for (const active of a === b ? [0, 1] : [0]) {
      const names = ['甲3', '乙 6']
      const roll = pair(a, b, names, active)
      const replay = replayGameAt({ match: {}, commands: [{ state: {
        ActivePlayer: 1 - active, Events: [roll],
      } }] }, 0)
      for (const you of [0, 1]) for (const neutral of [false, true]) {
        const [us, them] = neutral ? ['下方', '上方'] : ['我方', '对方']
        const [x, y] = you ? [b, a] : [a, b]
        const order = active === you ? [us, them] : [them, us]
        const result = x === y ? `同为最低，${order[0]}先处理，${order[1]}后处理` : `${x < y ? us : them}最低`
        const view = projectLog([roll, { ...roll }], you, names, neutral)
        assert.deepEqual(logWords(view), [{ actor: null, parts: [`${us} ${x} 点，${them} ${y} 点，${result}`], badges: [] }])
        assert.deepEqual(projectLog(replay.recentEvents, you, names, neutral), view)
      }
    }
  }
  for (const names of [['甲 4，编号2', '增加0；6'], ['1，6；七号', '2'], ['同名', '同名']]) {
    const [row] = projectLog([pair(2, 2, names, 1)], 0, names)
    assert.equal(row.parts[0].text, '我方 2 点，对方 2 点，同为最低，' +
      (names[0] === names[1] ? '当前回合玩家先处理' : '对方先处理，我方后处理'))
  }
  for (const [text, expected] of [
    ['〈雷霆天怒〉：第3军团进攻时掷骰结果为 4', 4], ['〈黯陨晨星〉掷骰结果为 6', 6],
    ['〈魔龙降世〉掷骰结果为 2，清除第 1 列', 2], ['掷骰：5点', 5],
  ]) {
    assert.deepEqual(diceValuesFromEventText(text), [expected])
    const [row] = projectLog([event(1, 'dice', text, [], 1)], 0, [])
    assert.equal(row.actor, '对方')
    assert.equal(row.badges[0].value, expected + '点')
  }
  const named = ['合成甲', '合成乙']
  const grouped = projectLog([event(1, 'play', '打出', [a], 0, { playerLogGroupId: 't' }),
    { ...original, playerLogGroupId: 't' }], 0, named)
  assert.deepEqual(grouped[0].detail?.find(r => r.icon === 'dice')?.parts, [{ text: '我方 5 点，对方 1 点，对方最低' }])
  assert.deepEqual(diceValuesFromEventText('掷骰：3，4'), [3, 4])
  for (const text of ['掷骰：甲 6，乙 0', '掷骰：甲 6，乙', '掷骰结果为 13', '未知']) {
    assert.deepEqual(diceValuesFromEventText(text), [])
    const [row] = projectLog([event(1, 'dice', text, [], null)], 0, ['甲', '乙'])
    assert.equal(row.badges.length, 0)
    assert.match(row.parts[0].text, /未记录/)
  }
}

// UI-03c: a face change has no quantity delta, even when a cost was paid.
{
  const { moraleFlipResultText } = await import('../src/l12/game/effectResultPresentation.ts')
  const master = { ...card('奥林匹斯 诸神巅', 'master-0'), cardId: 'S02-05D1' }
  const flip = event(10, 'morale', '翻转1张士气', [master])
  const result = event(11, 'effect-result', '效果结算完成', [master], 0, {
    effectText: '我方 回合1次 可翻转1张士气。', effectResultStatus: 'resolved', playerLogGroupId: 'stack-1',
  })
  const words = events => JSON.stringify(logWords(projectLog(events, 0, [])))
  const forward = '1张士气翻为神力'
  const unknown = '翻转1张士气，士气总数不变'
  assert.ok(words([flip]).includes(forward), 'UI-03c: a flip must not be projected as +1 morale')
  assert.equal(moraleFlipResultText(result, [flip, result]), forward)
  const active = { ...result, effectSegmentCount: 1, playerLogTiming: 'active', playerLogSemantic: {
    sourceInstanceId: 'master-0', outcomeLabel: '已支付费用：消耗1神力' } }
  const declaration = [{ ...active, sequence: 6, type: 'target-selected' },
    { ...active, sequence: 7, type: 'effect-activation' }, event(9, 'priority-pass', '', [])]
  const paid = words([...declaration, flip, active])
  assert.equal(paid.split(forward).length, 2)
  assert.ok(paid.includes('消耗1神力，' + forward) && !paid.includes('段完成'))
  assert.ok(words([event(9, 'cost', '消耗1士气', []), flip]).includes('士气 −1'))
  assert.ok(words([event(1, 'morale', '观星从士气牌库追加1张活跃士气')]).includes('士气 +1'))
  assert.ok(words([{ ...flip, cards: [] }]).includes(unknown))
  for (const id of ['13', '18', '20', 'C1', 'C1A', 'D1']) {
    const cards = [{ ...master, cardId: 'S02-05' + id }]
    const end = { ...result, cards, effectText: '可翻转1张休整的士气。' }
    assert.equal(moraleFlipResultText(end, [{ ...flip, cards }, end]), forward)
  }
  const turn = { playerLogGroupId: 'turn:2', playerLogTiming: 'turn-start' }
  const mixed = words([{ ...flip, ...turn }, event(11, 'morale', '追加2张士气', [], 0, turn)])
  assert.ok(mixed.includes(forward) && mixed.includes('追加2张士气') && !mixed.includes('追加3张'))
  for (const text of ['阿塔兰忒阵亡时翻转1张士气', '阿尔忒弥斯将声明的士气翻转为神力', '〈荣耀之路〉翻转3张士气'])
    assert.ok(words([{ ...flip, text }]).includes(text.includes('3张') ? '3张士气翻为神力' : forward))
  for (const other of [{ playerIndex: 1 }, { causeSequence: 7 }, { cards: [b] }, { sequence: 9 }, { type: 'cost' }])
    assert.equal(moraleFlipResultText(result, [{ ...flip, ...other }, result]), null)
  for (const status of ['failed', 'skipped', 'negated', 'declined']) {
    const failed = { ...result, effectResultStatus: status, playerLogSemantic: {
      sourceInstanceId: master.instanceId, outcomeLabel: '原因：所选士气已离开士气区；已支付费用：消耗1神力' } }
    const hint = moraleFlipResultText(failed, [flip, failed])
    assert.ok(hint && !hint.includes(forward) && !hint.includes('可翻转') && !hint.includes('已支付'))
    if (status === 'failed') assert.ok(hint.includes('已离开士气区'))
    assert.ok(!moraleFlipResultText({ ...failed, cards: [b] }, [])?.includes('已离开士气区'))
  }
  const athena = { ...card('雅典娜', 'master-0'), cardId: 'ST05-M1' }
  const terminal = { ...result, cards: [athena], effectText: '翻转已声明的1张士气' }
  const toggle = { ...flip, text: '雅典娜翻转1张士气', cards: [athena] }
  for (const isGodPower of [true, false, null]) {
    const target = event(8, 'target-selected', '已选公开目标', [athena], 0, {
      playerLogGroupId: 'stack-1', playerSelectedTargets: { sourceInstanceId: 'master-0',
        facts: [{ id: 'm1', owner: 0, zone: 'morale', isGodPower }] } })
    const pass = event(9, 'priority-pass', '不响应', [])
    const expected = isGodPower == null ? unknown : isGodPower ? '1张神力翻为士气' : forward
    const history = [target, pass, toggle, terminal]
    assert.ok(words(history).includes(expected))
    assert.equal(moraleFlipResultText(terminal, history), expected)
    for (const prior of [[], [target], [target, { ...pass, type: 'cost' }],
      [{ ...target, playerLogGroupId: 'stack-2' }, pass], [{ ...target, playerIndex: 1 }, pass]])
      assert.equal(moraleFlipResultText(terminal, [...prior, toggle, terminal]), unknown)
  }
}

const completedTrial = projectLog([
  event(1, 'trial', '完成试炼《寻找圣杯之旅》', [card('寻找圣杯之旅', 'grail-trial')], 0),
], 0, [])
assert.deepEqual(completedTrial[0].parts.map(part => part.text), [
  '〈寻找圣杯之旅〉', '：完成试炼',
], 'a completed trial must not be mislabeled as trial advancement')

const legacySet = projectLog([
  event(1, 'effect', '旧回放：本次进攻兵力视为3000', [source], 0),
], 0, [])
assert.equal(legacySet.length, 1)
assert(legacySet[0].kind === 'line' && !legacySet[0].badges.some(item => item.value === '+3000兵力'),
  'a legacy set-value sentence must never be guessed as a troop increase')
const additiveTroops = projectLog([
  event(1, 'effect', '本回合兵力+1000', [source], 0),
], 0, [])
assert(additiveTroops[0].kind === 'line' && !additiveTroops[0].badges.some(item => item.value.includes('兵力')),
  'legacy signed text without an authoritative modifier fact must not manufacture a troop delta')

{
  const { effectResultPresentationText } = await import('../src/l12/game/effectResultPresentation.ts')
  for (const text of ['符文 +1', '符文 +2', '符文 +1，已达上限', '符文已满，未增加' ]) {
    const expected = text
    const fact = event(2, 'runes', text, [source])
    const result = event(3, 'effect-result', '完成', [source], 0, { effectText: text,
      effectResultStatus: 'resolved', effectSegmentIndex: 1, effectSegmentCount: 2 })
    assert.equal(effectResultPresentationText(result, source), expected)
    for (const [you, neutral] of [[0, false], [1, false], [0, true]]) {
      const line = projectLog([fact, { ...fact }], you, [], neutral)
      assert.equal(line.length, 1)
      assert.ok(line[0].parts.some(part => part.text.includes(expected)))
      assert.equal(line[0].badges.length, 0)
    }
  }
  const sky = event(3, 'effect-result', '完成', [source], 0, { effectResultStatus: 'resolved',
    effectText: '符文 +1，已达上限；后续已选：回复2点血量、抽1张牌' })
  assert.equal(effectResultPresentationText(sky, source), '符文 +1，已达上限\n已选：回复2点血量、抽1张牌')
  const { factionRuneText } = await import('../src/l12/game/effectResultPresentation.ts')
  const faction = { ...source, cardId: 'S02-06C1' }
  const fact = event(1, 'runes', '彼界阵营效果使我方获得1符文', [faction])
  assert.equal(factionRuneText(fact), '符文 +1')
  assert.equal(factionRuneText({ ...fact, text: '符文已满，未增加' }), '符文已满，未增加')
  assert.equal(factionRuneText({ ...fact, cards: [{ ...faction, hidden: true }] }), undefined)
  assert.equal(factionRuneText({ ...fact, cards: [{ ...source, cardId: 'S02-0620' }] }), undefined)
  const robin = event(5, 'effect-result', '完成', [{ ...source, cardId: 'S02-0617' }], 0,
    { effectResultStatus: 'resolved', effectText: '符文已满，未增加' })
  assert.equal(projectLog([robin, robin], 1, []).length, 1)
  const noCard = projectLog([event(1, 'runes', '探寻天空之城：符文 +1，已达上限', [])], 0, [])
  assert.ok(noCard[0].parts[0].text.includes('〈探寻天空之城〉：符文 +1，已达上限'))
  for (const text of ['梅林登场时使我方获得1符文', '彼界阵营效果使我方获得1符文']) {
    const full = projectLog([event(1, 'runes', text, [source])], 0, [])
    assert.ok(full[0].parts.some(p => p.text.includes('符文 +1')))
  }
}

const otherworldRune = projectLog([
  event(1, 'cost', '消耗2士气', [], 0),
  event(2, 'runes', '彼界阵营效果使我方获得1符文', [source], 0),
], 0, [])
assert.equal(otherworldRune.length, 1, 'resource result stays merged into the compact effect row')
assert(otherworldRune[0].kind === 'line' && otherworldRune[0].parts.some(item => item.text.includes('符文 +1')),
  'otherworld faction rune gain must remain visible after compact projection')
assert(otherworldRune[0].kind === 'line' && otherworldRune[0].badges.some(item => item.value === '士气 −2'),
  'the compact faction result must retain its paid resource')

const discardedCost = card('公开费用牌', 'cost-card')
const effectWithCardCost = projectLog([
  event(1, 'cost', '〈来源卡〉弃置1张手牌作为发动费用', [source, discardedCost], 0),
  event(2, 'effect', '〈来源卡〉发动效果', [source], 0),
], 0, [])
assert.equal(effectWithCardCost.length, 1, 'a public card cost stays merged into one compact effect row')
assert(effectWithCardCost[0].kind === 'line'
  && effectWithCardCost[0].parts.some(part => part.card?.instanceId === discardedCost.instanceId),
  'the merged effect row must retain a publicly moved cost card')

const trial = projectLog([
  event(1, 'trial-action', '〈甲军团〉休整并发动试炼', [a], 0),
  event(2, 'trial', '试炼进度 0 → 2', [a], 0),
], 0, [])
assert.equal(trial.length, 1, 'usual trial action and its immediate progress must collapse into one row')
assert(trial[0].kind === 'line' && trial[0].badges.some(item => item.value === '休整'))
assert(trial[0].kind === 'line' && trial[0].badges.some(item => item.value === '试炼 0→2'),
  'trial progress must remain visible after compact projection')

const automaticTurn = projectLog([
  event(1, 'turn-start', '第 2 回合', [], 0, { playerLogGroupId: 'turn:2', playerLogTiming: 'turn-start' }),
  event(2, 'draw', '回合开始时抽取1张牌', [], 0, { playerLogGroupId: 'turn:2', playerLogTiming: 'turn-start' }),
  event(3, 'morale', '回合开始时追加2张士气', [], 0, { playerLogGroupId: 'turn:2', playerLogTiming: 'turn-start' }),
], 0, [])
assert.equal(automaticTurn.length, 2, 'turn divider and automatic public changes must remain visible without phase noise')
assert.equal(automaticTurn[1].kind, 'line')
assert.notEqual(automaticTurn[0].sequence, automaticTurn[1].sequence,
  'turn divider and automatic changes must keep unique render keys')
assert.deepEqual(automaticTurn[1].parts.map(part => part.text), ['回合开始，抽取1张牌，追加2张士气'])

const peace = { ...card('议和谈判', 'peace'), cardType: 'tactic' }
const peaceAgreed = projectLog([
  event(1, 'play', '我方打出议和谈判', [peace], 0, { playerLogGroupId: 'play:peace', playerLogTiming: 'play' }),
  event(2, 'draw', '议和谈判使我方抽取1张牌', [peace], 0, { playerLogGroupId: 'play:peace', playerLogTiming: 'play' }),
  event(3, 'effect-decision', '对方同意议和', [peace], 1, {
    playerLogGroupId: 'play:peace', playerLogTiming: 'play', playerLogDecisionLabel: '同意议和',
  }),
  event(4, 'draw', '议和谈判使我方额外抽取1张牌', [peace], 0, { playerLogGroupId: 'play:peace', playerLogTiming: 'play' }),
  event(5, 'draw', '议和谈判使对方抽取1张牌', [peace], 1, { playerLogGroupId: 'play:peace', playerLogTiming: 'play' }),
  event(6, 'effect-result', '议和谈判效果结算完成', [peace], 0, {
    playerLogGroupId: 'play:peace', playerLogTiming: 'play', effectResultStatus: 'resolved',
  }),
], 0, [])
assert.equal(peaceAgreed.length, 1, 'a played tactic and its public choice/results must collapse into one readable action')
assert.equal(peaceAgreed[0].kind, 'line')
assert.deepEqual(peaceAgreed[0].parts.map(part => part.text), [
  '打出', '〈议和谈判〉', '，对方同意议和，我方抽取2张牌，对方抽取1张牌',
])
const reconnectedPeace = projectLog([
  event(6, 'effect-result', '议和谈判效果结算完成', [peace], 0, {
    playerLogGroupId: 'play:peace-reconnect', playerLogTiming: 'play', effectResultStatus: 'resolved',
  }),
  event(1, 'play', '我方打出议和谈判', [peace], 0, { playerLogGroupId: 'play:peace-reconnect', playerLogTiming: 'play' }),
  event(2, 'draw', '议和谈判使我方抽取1张牌', [peace], 0, { playerLogGroupId: 'play:peace-reconnect', playerLogTiming: 'play' }),
  event(3, 'effect-decision', '对方同意议和', [peace], 1, {
    playerLogGroupId: 'play:peace-reconnect', playerLogTiming: 'play', playerLogDecisionLabel: '同意议和',
  }),
  event(4, 'draw', '议和谈判使我方额外抽取1张牌', [peace], 0, { playerLogGroupId: 'play:peace-reconnect', playerLogTiming: 'play' }),
  event(5, 'draw', '议和谈判使对方抽取1张牌', [peace], 1, { playerLogGroupId: 'play:peace-reconnect', playerLogTiming: 'play' }),
], 0, [])
assert.equal(reconnectedPeace.length, 1, 'out-of-order replay events must regroup deterministically')
const duplicatedReconnect = projectLog([
  event(1, 'play', '我方打出议和谈判', [peace], 0),
  event(1, 'play', '我方打出议和谈判', [peace], 0, { playerLogGroupId: 'play:dedupe', playerLogTiming: 'play' }),
  event(2, 'effect-decision', '对方不同意议和', [peace], 1, {
    playerLogGroupId: 'play:dedupe', playerLogTiming: 'play', playerLogDecisionLabel: '不同意议和',
  }),
], 0, [])
assert.equal(duplicatedReconnect.length, 1, 'reconnect delivery must deduplicate a repeated event sequence')
assert(duplicatedReconnect[0].kind === 'line'
  && duplicatedReconnect[0].parts.some(part => part.text.includes('不同意议和')),
'reconnect deduplication must prefer the enriched copy of an event sequence')
const conflictingSameSequence = projectLog([
  event(8, 'game-over', '甲方获胜', [], 0),
  event(8, 'game-over', '乙方获胜', [], 1),
], 0, [])
assert.equal(conflictingSameSequence.length, 0,
  'conflicting actor or event type at one authority sequence must fail closed')
const conflictingDrawCount = projectLog([
  event(9, 'draw', '抽取1张牌', [], 0),
  event(9, 'draw', '抽取9张牌', [], 0),
], 0, [])
assert.equal(conflictingDrawCount.length, 0,
  'conflicting unstructured player-facing text at one authority sequence must fail closed')
const hiddenGroupedSource = projectLog([
  event(1, 'effect-announced', '对方声明一张尚未公开的响应卡', [{ ...peace, hidden: true }], 1, {
    playerLogGroupId: 'effect:hidden-response', playerLogTiming: 'response',
  }),
], 0, [])
assert.equal(hiddenGroupedSource.length, 0,
  'group metadata must not make a deliberately hidden response source visible in the player log')

const peaceRefused = projectLog([
  event(1, 'play', '我方打出议和谈判', [peace], 0, { playerLogGroupId: 'play:peace-refused', playerLogTiming: 'play' }),
  event(2, 'draw', '议和谈判使我方抽取1张牌', [peace], 0, { playerLogGroupId: 'play:peace-refused', playerLogTiming: 'play' }),
  event(3, 'effect-decision', '对方不同意议和', [peace], 1, {
    playerLogGroupId: 'play:peace-refused', playerLogTiming: 'play', playerLogDecisionLabel: '不同意议和',
  }),
  event(4, 'effect-result', '议和谈判效果结算完成', [peace], 0, {
    playerLogGroupId: 'play:peace-refused', playerLogTiming: 'play', effectResultStatus: 'resolved',
  }),
], 0, [])
assert.equal(peaceRefused.length, 1)
assert.deepEqual(peaceRefused[0].parts.map(part => part.text), [
  '打出', '〈议和谈判〉', '，对方不同意议和，我方抽取1张牌',
])

const galahad = card('加拉哈德', 'galahad')
const galahadResolved = projectLog([
  event(1, 'play', '我方打出加拉哈德', [galahad], 0, { playerLogGroupId: 'play:galahad-ok', playerLogTiming: 'enter' }),
  event(2, 'cost', '加拉哈德入栈前休整以发动试炼', [galahad], 0, { playerLogGroupId: 'play:galahad-ok', playerLogTiming: 'enter' }),
  event(3, 'trial', '试炼进度 0 → 2', [galahad], 0, { playerLogGroupId: 'play:galahad-ok', playerLogTiming: 'enter' }),
  event(4, 'effect-result', '加拉哈德的效果结算完成', [galahad], 0, {
    playerLogGroupId: 'play:galahad-ok', playerLogTiming: 'enter', effectResultStatus: 'resolved',
  }),
], 0, [])
assert.equal(galahadResolved.length, 1)
assert.deepEqual(galahadResolved[0].parts.map(part => part.text), [
  '打出', '〈加拉哈德〉', '并发动登场时效果，推进试炼 0→2',
])

const galahadNegated = projectLog([
  event(1, 'play', '我方打出加拉哈德', [galahad], 0, { playerLogGroupId: 'play:galahad', playerLogTiming: 'enter' }),
  event(2, 'cost', '加拉哈德入栈前休整以发动试炼', [galahad], 0, { playerLogGroupId: 'play:galahad', playerLogTiming: 'enter' }),
  event(3, 'effect-result', '加拉哈德的效果被无效', [galahad], 0, {
    playerLogGroupId: 'play:galahad', playerLogTiming: 'enter', effectResultStatus: 'negated',
  }),
], 0, [])
assert.equal(galahadNegated.length, 1)
assert.deepEqual(galahadNegated[0].parts.map(part => part.text), [
  '打出', '〈加拉哈德〉', '，休整该军团并发动登场时效果；登场时效果被无效',
])
assert.deepEqual(galahadNegated[0].detail?.map(row => row.parts.map(part => part.text).join('')), [
  '效果被无效',
], 'a negated effect retains an expandable terminal fact without inventing a refund')
const paidNegatedEvents = [
  event(1, 'play', '我方打出加拉哈德', [galahad], 0,
    { playerLogGroupId: 'play:paid-negated', playerLogTiming: 'enter' }),
  event(2, 'effect-result', '加拉哈德效果被无效', [galahad], 0, {
    playerLogGroupId: 'play:paid-negated', playerLogTiming: 'enter', effectResultStatus: 'negated',
    playerLogSemantic: { sourceInstanceId: galahad.instanceId, actionLabel: '效果结果',
      outcomeLabel: '已支付费用：消耗2士气' },
  }),
]
const paidNegated = projectLog(paidNegatedEvents, 0, [])
assert.deepEqual(paidNegated[0].badges.map(item => item.value), ['费用已支付'])
assert(paidNegated[0].detail?.flatMap(row => row.parts.map(part => part.text))
  .some(text => text.includes('已支付费用：消耗2士气')))
assert.equal(projectLog(paidNegatedEvents, 1, [])[0].badges[0].value, '费用已支付')
assert.equal(projectLog(paidNegatedEvents, 0, [], true)[0].badges[0].value, '费用已支付')
assert.equal(projectLog([paidNegatedEvents[1], paidNegatedEvents[0], paidNegatedEvents[1]], 0, [])[0]
  .badges.length, 1, 'reconnect delivery must not duplicate the paid receipt')
for (const invalidResult of [
  { ...paidNegatedEvents[1], playerLogSemantic: undefined },
  { ...paidNegatedEvents[1], playerLogSemantic: {
    ...paidNegatedEvents[1].playerLogSemantic, sourceInstanceId: 'other' } },
  { ...paidNegatedEvents[1], cards: [{ ...galahad, hidden: true }] },
  { ...paidNegatedEvents[1], cards: [galahad, { ...galahad, hidden: true }] },
  { ...paidNegatedEvents[1], playerLogSemantic: {
    ...paidNegatedEvents[1].playerLogSemantic, outcomeLabel: '已支付费用：' } },
  { ...paidNegatedEvents[1], playerLogSemantic: {
    ...paidNegatedEvents[1].playerLogSemantic, outcomeLabel: '已支付费用： \t ' } },
]) {
  const row = projectLog([paidNegatedEvents[0], invalidResult], 0, [])[0]
  assert.equal(row.badges.length, 0,
    'legacy, hidden, unlinked, and empty receipts must not invent paid cost')
  assert(!row.detail?.flatMap(item => item.parts.map(part => part.text))
    .some(text => text.includes('已支付费用：')),
  'empty, whitespace, wrong-source, hidden, or duplicate receipts must not enter details')
}
const paidNegatedReplay = replayGameAt({
  match: { matchId: 'paid-negated', roomCode: 'PAID' },
  commands: [{ state: { Events: paidNegatedEvents.map(item => ({
    Sequence: item.sequence, Type: item.type, PlayerIndex: item.playerIndex, Text: item.text,
    Cards: item.cards, PlayerLogGroupId: item.playerLogGroupId,
    PlayerLogTiming: item.playerLogTiming, EffectResultStatus: item.effectResultStatus,
    PlayerLogSemantic: item.playerLogSemantic && {
      SourceInstanceId: item.playerLogSemantic.sourceInstanceId,
      ActionLabel: item.playerLogSemantic.actionLabel,
      OutcomeLabel: item.playerLogSemantic.outcomeLabel,
    },
  })) }, revision: 1 }], viewerPlayerIndex: 0,
}, 0)
assert.equal(projectLog(paidNegatedReplay?.recentEvents ?? [], 0, [])[0].badges[0].value,
  '费用已支付', 'replay must retain the authoritative paid-cost receipt')
const stagedOutcome = [
  event(1, 'play', '打出来源卡', [source], 0, { playerLogGroupId: 'effect:staged', playerLogTiming: 'enter' }),
  event(2, 'effect-result', '第一段完成', [source], 0, {
    playerLogGroupId: 'effect:staged', effectResultStatus: 'resolved',
    effectSegmentIndex: 1, effectSegmentCount: 2,
    playerLogSemantic: { sourceInstanceId: source.instanceId, actionLabel: '效果结果', outcomeLabel: '已支付费用：消耗1士气' },
  }),
  event(3, 'effect-result', '第二段跳过', [source], 0, {
    playerLogGroupId: 'effect:staged', effectResultStatus: 'skipped',
    effectSegmentIndex: 2, effectSegmentCount: 2,
    playerLogSemantic: { sourceInstanceId: source.instanceId, actionLabel: '效果结果', outcomeLabel: '原因：没有合法目标；已支付费用：消耗1士气' },
  }),
]
const stagedRows = projectLog([stagedOutcome[2], stagedOutcome[0], stagedOutcome[1], stagedOutcome[2]], 0, [])
assert.equal(stagedRows.length, 1, 'reconnect replay must group and deduplicate each terminal fact')
assert(stagedRows[0].kind === 'line' && stagedRows[0].parts.some(part => part.text.includes('1段完成、1段跳过')),
  'the summary must represent partial completion instead of treating the final skipped segment as the whole effect')
assert.deepEqual(stagedRows[0].detail?.map(row => row.parts.map(part => part.text).join('')), [
  '第1/2段完成',
  '第2/2段跳过；原因：没有合法目标；已支付费用：消耗1士气',
], 'expanded details must retain authoritative segment order, reason and paid receipt')
const costOnlyOnFirstSegment = projectLog([
  stagedOutcome[0], stagedOutcome[1],
  event(3, 'effect-result', '第二段跳过', [source], 0, {
    playerLogGroupId: 'effect:staged', effectResultStatus: 'skipped',
    effectSegmentIndex: 2, effectSegmentCount: 2,
    playerLogSemantic: { sourceInstanceId: source.instanceId, actionLabel: '效果结果', outcomeLabel: '原因：没有合法目标' },
  }),
], 0, [])
assert.equal(costOnlyOnFirstSegment[0].detail?.flatMap(row => row.parts.map(part => part.text))
  .filter(text => text.includes('已支付费用：')).length, 1,
'a later segment without a copied receipt must not erase the earlier actual payment')
const oldGroupedReplay = projectLog([
  event(1, 'play', '打出来源卡', [source], 0, { playerLogGroupId: 'effect:old-replay', playerLogTiming: 'enter' }),
  event(2, 'effect-result', '旧结果无状态字段', [source], 0, { playerLogGroupId: 'effect:old-replay' }),
], 0, [])
assert.equal(oldGroupedReplay.length, 1)
assert.equal(oldGroupedReplay[0].detail, undefined,
  'older replays without a terminal status must remain readable without an invented outcome')
const declinedActivation = projectLog([
  event(1, 'effect', '来源卡发动主动效果', [source], 0,
    { playerLogGroupId: 'effect:declined', playerLogTiming: 'active' }),
  event(2, 'effect-result', '来源卡选择不发动', [source], 0,
    { playerLogGroupId: 'effect:declined', playerLogTiming: 'active', effectResultStatus: 'declined' }),
], 0, ['不得出现的我方姓名', '不得出现的对方姓名'])
assert.equal(declinedActivation.length, 1)
assert.deepEqual(declinedActivation[0].parts.map(part => part.text),
  ['〈来源卡〉', '未发动主动效果'], 'declining an activation must not also claim it was activated')
assert.equal(declinedActivation[0].detail, undefined,
  'a status-only decline must not repeat the same outcome in expanded detail')
assert(!JSON.stringify(declinedActivation).includes('不得出现的'), 'battle records must not echo player names')
const declinedEnterEffect = projectLog([
  event(1, 'play', '打出来源卡', [source], 0,
    { playerLogGroupId: 'play:declined-enter', playerLogTiming: 'enter' }),
  event(2, 'effect-result', '来源卡登场时效果未发动', [source], 0,
    { playerLogGroupId: 'play:declined-enter', playerLogTiming: 'enter', effectResultStatus: 'declined' }),
], 0, [])
assert.deepEqual(declinedEnterEffect[0].parts.map(part => part.text),
  ['打出', '〈来源卡〉', '；未发动登场时效果'],
  'a real card play remains in the record while its declined optional effect appears once')
assert.equal(declinedEnterEffect[0].detail, undefined)
// FAQ 34: a normal play reports a completed disaster adjustment, then an
// unnumbered declined receipt. Only this second choice avoids the extra cost.
{
  const lotus = { ...card('黑色莲花', 'lotus'), cardId: 'S02-0010', cardType: 'tactic' }
  const group = { playerLogGroupId: 'play:6', playerLogTiming: 'play' }
  const play = event(6, 'play', '打出黑色莲花', [lotus], 0, group)
  const disaster = event(15, 'disaster-value', '天灾值调整', [], null,
    { ...group, playerDisasterValue: { before: 4, after: 5 } })
  const first = event(16, 'effect-result', '完成', [lotus], 0, {
    ...group, effectResultStatus: 'resolved', effectSegmentIndex: 1, effectSegmentCount: 2 })
  const semantic = { actionLabel: '效果结果', sourceInstanceId: 'lotus', sourceName: '黑色莲花',
    outcomeLabel: '原因：本段无法继续处理；之前完成的效果和已支付费用仍然有效' }
  const declined = event(23, 'effect-result', '选择不发动', [lotus], 0,
    { ...group, effectResultStatus: 'declined', playerLogSemantic: semantic })
  const all = [play, disaster, first, declined]
  const body = row => row.parts.map(part => part.text).join('')
  const lines = (events, you = 0, neutral = false) => projectLog(events, you, [], neutral)
    .flatMap(r => [body(r), ...(r.detail ?? []).map(body)])
  for (const [you, neutral] of [[0, false], [1, false], [0, true]]) {
    assert.deepEqual(lines([...all, ...all], you, neutral),
      ['打出〈黑色莲花〉，天灾值 4→5，第二段未发动', '天灾值 4→5', '未额外支付3士气'])
  }
  for (const after of [3, 4]) {
    const shown = lines([play, { ...disaster, playerDisasterValue: { before: 4, after } }, first, declined])
    assert.ok(shown[0].includes(after === 3 ? '天灾值 4→3' : '天灾值保持 4'))
  }
  const paid = { ...semantic, outcomeLabel: '已支付费用：消耗3士气' }
  for (const [status, expected] of [['resolved', '完成'], ['negated', '被无效'], ['skipped', '跳过'], ['failed', '未能完成']]) {
    const fee = status === 'resolved' || status === 'negated'
    const last = { ...declined, effectResultStatus: status, effectSegmentIndex: 2, effectSegmentCount: 2,
      playerLogSemantic: fee ? paid : { ...semantic, outcomeLabel: '原因：来源已离场' } }
    const text = lines([play, disaster, first, last]).join(' ')
    assert.ok(text.includes(expected) && text.includes(fee ? '已支付费用：消耗3士气' : '来源已离场'), text)
    assert.doesNotMatch(text, /未发动|未额外支付/)
  }
  for (const fragment of [
    [declined], [first, declined], [play, declined],
    [play, disaster, { ...first, playerIndex: 1 }, declined],
    [play, disaster, { ...first, cards: [{ ...lotus, cardId: 'S01-0007' }] }, declined],
    [play, disaster, { ...first, playerLogSemantic: paid }, declined],
    [play, disaster, first, { ...declined, cards: [lotus, lotus], playerLogSemantic: paid }],
    [play, disaster, first, { ...declined, playerLogSemantic: { ...semantic, targetName: '目标' } }],
    [play, disaster, first, { ...declined, effectSegmentIndex: 1 }],
    [play, disaster, first, { ...declined, playerLogSemantic: { ...semantic, sourceInstanceId: 'other' } }],
    [play, disaster, first, { ...declined, cards: [{ ...lotus, hidden: true }] }],
    [play, disaster, first, { ...declined, playerLogGroupId: 'stack-5' }],
    [play, disaster, first, { ...declined, playerLogSemantic: paid }],
  ]) assert.doesNotMatch(lines(fragment).join(' '), /未额外支付/)
  assert.ok(lines([play, first, { ...declined, playerLogSemantic: paid }]).join('').includes('已支付费用：消耗3士气'))
  const replay = replayGameAt({ match: { matchId: 'lotus' }, commands: [{ state: { events: all } }] }, 0)
  assert.deepEqual(lines(replay.recentEvents), lines(all))
}

const declinedLaterSegment = projectLog([
  event(1, 'effect', '来源卡发动主动效果', [source], 0,
    { playerLogGroupId: 'effect:partial-decline', playerLogTiming: 'active' }),
  event(2, 'effect-result', '第一段完成', [source], 0,
    { playerLogGroupId: 'effect:partial-decline', effectResultStatus: 'resolved',
      effectSegmentIndex: 1, effectSegmentCount: 2 }),
  event(3, 'effect-result', '第二段不发动', [source], 0,
    { playerLogGroupId: 'effect:partial-decline', effectResultStatus: 'declined',
      effectSegmentIndex: 2, effectSegmentCount: 2 }),
], 0, [])
assert.deepEqual(declinedLaterSegment[0].parts.map(part => part.text),
  ['〈来源卡〉', '发动主动效果', '；效果段：1段完成、1段未发动'],
  'an independent declined segment must not erase the completed first segment')
assert.deepEqual(declinedLaterSegment[0].detail.map(row => row.parts.map(part => part.text).join('')),
  ['第1/2段完成', '第2/2段未发动'], 'expanded detail must preserve actual segment order')
const ungroupedTerminal = projectLog([
  event(7, 'effect-result', '旧审计文本', [source], 0, {
    effectResultStatus: 'failed',
    playerLogSemantic: { sourceInstanceId: source.instanceId, actionLabel: '效果结果',
      outcomeLabel: '原因：目标不再符合条件；已支付费用：消耗1士气' },
  }),
], 0, [])
assert.deepEqual(ungroupedTerminal[0].parts.map(part => part.text), [
  '〈来源卡〉', '：', '效果未能完成', '；原因：目标不再符合条件', '；已支付费用：消耗1士气',
], 'a terminal event without group metadata must still show its status and authoritative receipt')
const hiddenResult = projectLog([
  event(1, 'effect-result', '不可见来源的结果', [{ ...source, hidden: true }], 1, {
    playerLogGroupId: 'effect:hidden-result', effectResultStatus: 'failed',
    playerLogSemantic: { sourceInstanceId: source.instanceId, sourceName: source.name,
      actionLabel: '效果结果', outcomeLabel: '原因：不可公开的内容' },
  }),
], 0, [])
assert.equal(hiddenResult.length, 0, 'a hidden source and its terminal receipt must remain absent for other viewers')
const unrelated = card('其他军团', 'unrelated')
const unrelatedRest = projectLog([
  event(1, 'play', '我方打出加拉哈德', [galahad], 0, { playerLogGroupId: 'play:unrelated-rest', playerLogTiming: 'enter' }),
  event(2, 'cost', '休整其他军团支付费用', [unrelated], 0, { playerLogGroupId: 'play:unrelated-rest', playerLogTiming: 'enter' }),
  event(3, 'effect-result', '加拉哈德的效果被无效', [galahad], 0, {
    playerLogGroupId: 'play:unrelated-rest', playerLogTiming: 'enter', effectResultStatus: 'negated',
  }),
], 0, [])
assert(unrelatedRest[0].kind === 'line'
  && !unrelatedRest[0].parts.some(part => part.text.includes('休整该军团')),
'an unrelated rested card must not be described as resting the source legion')

const allOut = { ...card('全军出击', 'all-out'), cardType: 'tactic' }
const activeTacticNegated = projectLog([
  event(1, 'play', '我方打出全军出击', [allOut], 0, { playerLogGroupId: 'play:all-out', playerLogTiming: 'play' }),
  event(2, 'effect-result', '全军出击的效果被无效', [allOut], 0, {
    playerLogGroupId: 'play:all-out', playerLogTiming: 'play', effectResultStatus: 'negated',
  }),
], 0, [])
assert.equal(activeTacticNegated.length, 1)
assert.deepEqual(activeTacticNegated[0].parts.map(part => part.text), [
  '打出', '〈全军出击〉', '；该战术的效果被无效',
])

const sharedDisasterChange = projectLog([
  event(1, 'play', '我方打出来源卡', [source], 0, { playerLogGroupId: 'play:disaster', playerLogTiming: 'play' }),
  event(2, 'disaster-value', '来源卡调整天灾值；天灾值 4 → 6', [source], undefined, {
    playerLogGroupId: 'play:disaster', playerLogTiming: 'play',
    playerDisasterValue: { before: 4, after: 6 },
  }),
], 0, [])
assert.equal(sharedDisasterChange.length, 1)
assert.deepEqual(sharedDisasterChange[0].parts.map(part => part.text), [
  '打出', '〈来源卡〉', '，天灾值 4→6',
])

const target = card('目标军团', 'target')
const stateChanges = projectLog([
  event(1, 'enter', '〈甲军团〉在前排休整登场', [a]),
  event(2, 'attach', '〈来源卡〉叠放至〈目标军团〉下方', [source, target]),
  event(3, 'counter-replaced', '〈甲军团〉被顶替并置入墓地', [a]),
  event(4, 'mill', '弃置牌库顶部2张牌', [a, b]),
  event(5, 'library', '〈甲军团〉返回牌库底部', [a]),
  event(6, 'reorder', '将 2 张牌放回牌库顶部、1 张牌放回牌库底部', []),
  event(7, 'disaster-value', '天灾值调整为 4', [source], null,
    { playerDisasterValue: { before: 3, after: 4 } }),
  event(8, 'extra-turn', '本回合后追加1个回合', []),
], 0, [])
assert.equal(stateChanges.length, 8, 'public zone, deck, disaster and turn changes must each keep one compact row')
assert(stateChanges.every(row => row.kind === 'line'))
assert(stateChanges.some(row => row.kind === 'line' && row.parts.some(item => item.text === '天灾值 3→4')))
const publicDisasterValue = projectLog([
  event(1, 'disaster-value', '天灾值 3 → 4', [source], 0,
    { playerDisasterValue: { before: 3, after: 4 } }),
], 1, [])[0]
assert(publicDisasterValue.kind === 'line' && publicDisasterValue.actor === null,
  'the shared disaster value must never be attributed to either player')

const standaloneCost = projectLog([event(1, 'cost', '弃置1张手牌作为费用', [a])], 0, [])
assert.equal(standaloneCost.length, 1, 'a paid cost without a mergeable result must not disappear')
assert(standaloneCost[0].kind === 'line' && standaloneCost[0].badges.some(item => item.value === '手牌 −1'))

const fieldEffect = projectLog([
  event(1, 'effect', '来源卡使目标军团转为活跃', [source, target]),
], 0, [])
assert(fieldEffect[0].kind === 'line' && fieldEffect[0].parts.some(part => part.card?.instanceId === target.instanceId),
  'a field-changing effect must retain its public target')
assert(fieldEffect[0].kind === 'line' && fieldEffect[0].badges.some(item => item.value === '转为活跃'))

const combat = projectLog([
  event(1, 'attack', '审计文本', [a, b], 0, { playerCombat: {
    combatId: 'battle-one', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
    attackerTroops: 6000, defenderTroops: 4000,
  } }),
  event(2, 'combat', '审计文本', [a, b], 0, { playerCombat: {
    combatId: 'battle-one', eventKind: 'combat', outcomeCode: 'defeated',
  } }),
], 0, [])
assert.equal(combat.length, 1, 'events with the same combat id must produce one summary')
assert.equal(combat[0].kind, 'combat')
assert.equal(combat[0].result, '击破')
assert.equal(combat[0].detail.length, 1, 'combat detail must retain the authoritative defeat')

const masterNotDefended = projectLog([
  event(1, 'attack', '审计文本', [a], 0, { playerCombat: {
    combatId: 'master-open', eventKind: 'attack', outcomeCode: 'declared', attackerTroops: 2000,
  } }),
  event(2, 'defense', '审计文本', [], 1, { playerCombat: {
    combatId: 'master-open', eventKind: 'defense', outcomeCode: 'unblocked', masterDamage: 1,
  } }),
], 0, [])
assert.equal(masterNotDefended[0].kind, 'combat')
assert.equal(masterNotDefended[0].result, '造成伤害')
assert(masterNotDefended[0].kind === 'combat'
  && masterNotDefended[0].detail.some(row => row.parts.some(part => part.text.includes('未抵挡'))),
  'an unblocked master attack must say the opponent did not block')
assert.equal(JSON.stringify(masterNotDefended).includes('完成抵挡'), false)

const blockOne = card('抵挡军团甲', 'block-a')
const blockTwo = card('抵挡军团乙', 'block-b')
const masterDefended = projectLog([
  event(1, 'attack', '审计文本', [a], 0, { playerCombat: {
    combatId: 'master-blocked', eventKind: 'attack', outcomeCode: 'declared', attackerTroops: 6000,
  } }),
  event(2, 'defense', '审计文本', [blockOne, blockTwo], 1, { playerCombat: {
    combatId: 'master-blocked', eventKind: 'defense', outcomeCode: 'blocked',
  } }),
], 0, [])
assert.equal(masterDefended[0].kind, 'combat')
assert.equal(masterDefended[0].result, '完成抵挡')
assert(masterDefended[0].kind === 'combat'
  && [blockOne, blockTwo].every(card => masterDefended[0].detail[0].parts.some(part => part.card?.instanceId === card.instanceId)),
  'all public blocking cards must remain visible in the compact defense detail')

const mercenary = card('佣兵部队', 'mercenary-response')
const legacyMercenaryBlock = [
  event(10, 'attack', '军团进攻声明', [a, b], 0, { playerCombat: {
    combatId: 'mercenary-legacy-block', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
    attackerTroops: 6000, defenderTroops: 4000,
  } }),
  event(20, 'defense', '佣兵完成抵挡', [mercenary], 1, { playerCombat: {
    combatId: 'mercenary-legacy-block', eventKind: 'defense', outcomeCode: 'blocked',
  } }),
]
for (const [events, you, neutral] of [
  [legacyMercenaryBlock, 0, false],
  [[...legacyMercenaryBlock].reverse(), 1, false],
  [[...legacyMercenaryBlock, ...legacyMercenaryBlock].reverse(), -1, true],
]) {
  const [row] = projectLog(events, you, [], neutral)
  assert.equal(row.kind, 'combat')
  assert.equal(row.defender?.instanceId, b.instanceId,
    'a legacy response block without its own target id must inherit the declared legion target')
}
const targetIdOnlyBlock = projectLog([
  legacyMercenaryBlock[0],
  event(20, 'defense', '佣兵完成抵挡', [mercenary], 1, { playerCombat: {
    combatId: 'mercenary-legacy-block', eventKind: 'defense', outcomeCode: 'blocked',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
], 0, [])
assert.equal(targetIdOnlyBlock[0].kind, 'combat')
assert.equal(targetIdOnlyBlock[0].defender?.instanceId, b.instanceId,
  'a final target id may resolve its public card from another event in the same combat')
const authorityMercenaryBlock = projectLog([
  legacyMercenaryBlock[0],
  event(20, 'defense', '佣兵完成抵挡', [mercenary, a, b], 1, { playerCombat: {
    combatId: 'mercenary-legacy-block', eventKind: 'defense', outcomeCode: 'blocked',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
], 0, [])
assert.equal(authorityMercenaryBlock[0].kind, 'combat')
assert.equal(authorityMercenaryBlock[0].defender?.instanceId, b.instanceId)
assert.deepEqual(authorityMercenaryBlock[0].detail[0].parts
  .filter(part => part.card).map(part => part.card.instanceId), [mercenary.instanceId],
  'public attacker and target cards preserve ids but must not be presented as blockers')
const authorityMasterBlock = projectLog([
  event(10, 'attack', '进攻主宰', [a], 0, { playerCombat: {
    combatId: 'mercenary-master-block', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, attackerTroops: 6000,
  } }),
  event(20, 'defense', '佣兵完成抵挡', [mercenary, a], 1, { playerCombat: {
    combatId: 'mercenary-master-block', eventKind: 'defense', outcomeCode: 'blocked',
    attackerInstanceId: a.instanceId,
  } }),
], 0, [])
assert.equal(authorityMasterBlock[0].kind, 'combat')
assert.equal(authorityMasterBlock[0].defender, '主宰')
assert.deepEqual(authorityMasterBlock[0].detail[0].parts
  .filter(part => part.card).map(part => part.card.instanceId), [mercenary.instanceId],
  'master defense must identify only the response card as the blocker')

const puppet = card('戏法师的傀儡', 'retargeted-puppet')
for (const outcomeCode of ['defeated', 'not-defeated']) {
  const retargeted = projectLog([
    event(10, 'attack', '进攻最初指向主宰', [a], 0, { playerCombat: {
      combatId: `puppet-${outcomeCode}`, eventKind: 'attack', outcomeCode: 'declared',
      attackerInstanceId: a.instanceId, attackerTroops: 2000,
    } }),
    event(12, 'combat', '后台审计文本称主宰', [a, puppet], 0, { playerCombat: {
      combatId: `puppet-${outcomeCode}`, eventKind: 'combat', outcomeCode,
      attackerInstanceId: a.instanceId, targetInstanceId: puppet.instanceId,
      attackerTroops: 2000, defenderTroops: 1000,
    } }),
  ], 0, [])
  assert.equal(retargeted.length, 1)
  assert.equal(retargeted[0].kind, 'combat')
  assert.equal(retargeted[0].defender?.instanceId, puppet.instanceId,
    'final summary must use the authority target rather than the declared master')
  assert.equal(retargeted[0].defendTroops, 1000)
  assert(retargeted[0].detail.some(row => row.parts.some(part => part.card?.instanceId === puppet.instanceId)),
    'final detail and summary must identify the same actual target')
  assert.equal(JSON.stringify(retargeted).includes('后台审计文本'), false)
}
const sameNameOriginal = card('同名军团', 'original-target')
const sameNameFinal = card('同名军团', 'final-target')
const sameNameRetarget = projectLog([
  event(20, 'attack', '原目标', [a, sameNameOriginal], 0, { playerCombat: {
    combatId: 'same-name-retarget', eventKind: 'attack', outcomeCode: 'declared',
    targetInstanceId: sameNameOriginal.instanceId,
  } }),
  event(21, 'combat', '新目标', [a, sameNameFinal], 0, { playerCombat: {
    combatId: 'same-name-retarget', eventKind: 'combat', outcomeCode: 'defeated',
    targetInstanceId: sameNameFinal.instanceId,
  } }),
], 0, [])
assert.equal(sameNameRetarget[0].kind, 'combat')
assert.equal(sameNameRetarget[0].defender?.instanceId, sameNameFinal.instanceId,
  'same-name targets must resolve by the final authority instance id')
const missingFinalTarget = projectLog([
  event(30, 'attack', '原目标是主宰', [a], 0, { playerCombat: {
    combatId: 'missing-final-target', eventKind: 'attack', outcomeCode: 'declared',
  } }),
  event(31, 'combat', '旧记录缺少最终目标', [a], 0, { playerCombat: {
    combatId: 'missing-final-target', eventKind: 'combat', outcomeCode: 'defeated',
  } }),
], 0, [])
assert.equal(missingFinalTarget[0].kind, 'combat')
assert.equal(missingFinalTarget[0].defender, '目标',
  'a historical result without its final target must not fall back to the original master')
assert(missingFinalTarget[0].detail.some(row => row.parts.some(part => part.text === '目标被击破')))

const thunderLowRoll = projectLog([
  event(40, 'dice', '〈雷霆天怒〉：甲军团进攻时掷骰结果为 1', [a], 0),
  event(41, 'attack-ended', '后台原因包含私有信息', [a, b], 0, { playerCombat: {
    combatId: 'thunder-low-roll', eventKind: 'attack-aborted', outcomeCode: 'aborted',
    publicReasonCode: 'thunder-roll-failed', attackerInstanceId: a.instanceId,
    targetInstanceId: b.instanceId, attackerTroops: 3000, defenderTroops: 3000,
  } }),
], 0, [])
assert.equal(thunderLowRoll.length, 2, 'the dice and one stopped attack must remain separate records')
assert(thunderLowRoll[0].kind === 'line' && thunderLowRoll[0].icon === 'dice')
assert(thunderLowRoll[1].kind === 'line'
  && thunderLowRoll[1].parts.some(part => part.text.includes('进攻中止'))
  && thunderLowRoll[1].parts.some(part => part.text.includes('雷霆天怒掷骰未满足进攻条件')))
assert.equal(JSON.stringify(thunderLowRoll).includes('后台原因'), false)

const invalidDefense = projectLog([
  event(1, 'attack', '审计文本', [a, b], 0, { playerCombat: {
    combatId: 'invalid-block', eventKind: 'attack', outcomeCode: 'declared',
  } }),
  event(2, 'defense-invalid', '后台原因不可公开', [], 1, { playerCombat: {
    combatId: 'invalid-block', eventKind: 'defense-invalid', outcomeCode: 'invalid-block',
    publicReasonCode: 'choice-unavailable',
  } }),
], 0, [])
assert.equal(invalidDefense[0].kind, 'combat')
assert.equal(invalidDefense[0].result, '抵挡无效；战斗结果未记录')
assert(invalidDefense[0].kind === 'combat'
  && invalidDefense[0].detail.some(row => row.parts.some(part => part.text.includes('抵挡无效'))),
  'invalid defense must retain its separate result')
assert.equal(JSON.stringify(invalidDefense).includes('后台原因'), false)

const supporter = card('支援军团', 'supporter')
const supported = projectLog([
  event(1, 'attack', '审计文本', [a, b], 0, { playerCombat: {
    combatId: 'supported', eventKind: 'attack', outcomeCode: 'declared',
  } }),
  event(2, 'leave', '支援军团作为支援军团阵亡', [supporter], 1),
  event(3, 'support', '审计文本', [supporter, b, a], 1, { playerCombat: {
    combatId: 'supported', eventKind: 'support', outcomeCode: 'supported',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
], 0, [])
assert.equal(supported[0].kind, 'combat')
assert.equal(supported[0].result, '完成支援', 'support must not be called a block')
assert(supported[0].kind === 'combat'
  && supported[0].detail.at(-1)?.parts.filter(part => part.card).every(part => part.card?.instanceId === supporter.instanceId),
  'support detail must list supporters without mislabeling the attacker or target as support cards')

const attackerDeparture = projectLog([
  event(1, 'attack', '审计文本', [a, b], 0, { playerCombat: {
    combatId: 'aborted', eventKind: 'attack', outcomeCode: 'declared',
  } }),
  event(2, 'leave', '甲军团离场', [a], 0),
  event(3, 'attack-aborted', '后台边界说明', [], 0, { playerCombat: {
    combatId: 'aborted', eventKind: 'attack-aborted', outcomeCode: 'aborted',
    publicReasonCode: 'attacker-left',
  } }),
  event(4, 'grave', '乙军团因后续效果进入墓地', [b], 1),
], 0, [])
assert.equal(attackerDeparture.length, 3, 'unlinked departures remain outside the combat summary')
assert.equal(attackerDeparture[0].kind, 'combat')
assert.equal(attackerDeparture[0].result, '进攻中止')
assert.equal(attackerDeparture[1].kind, 'line')

assert.equal(projectLog([event(1, 'damage', '兵力增加0点')], 0, []).length, 0, 'standalone zero change must disappear')
assert.equal(projectLog([event(1, 'effect-failed', '校验失败')], 0, []).length, 0, 'failed effects must disappear')

const publicHandAdd = projectLog([
  event(1, 'reveal', '〈来源卡〉展示〈甲军团〉并加入手牌', [a, source]),
], 0, [])
assert.equal(publicHandAdd.length, 1)
assert.equal(publicHandAdd[0].kind, 'line')
assert.equal(publicHandAdd[0].icon, 'hand-add')
assert(publicHandAdd[0].parts.some(part => part.card?.name === '甲军团'), 'publicly revealed hand-add card must stay focusable')

const hidden = card('绝密卡名', 'hidden', true)
assert.equal(projectLog([event(1, 'reveal', '〈绝密卡名〉加入手牌', [hidden])], 0, []).length, 0, 'private hand-add must expose neither log nor card name')
const ordinaryDraw = projectLog([event(1, 'draw', '抽取1张牌', [hidden])], 0, [])[0]
assert(ordinaryDraw.kind === 'line' && ordinaryDraw.parts.every(part => !part.text.includes('绝密卡名')), 'ordinary draw must not reveal card names')

const privateHandAdd = projectLog([
  event(1, 'authority-event', '测试甲因效果将1张牌加入手牌，进入响应时点', [], 0),
], 0, ['测试甲', '测试乙'])
assert.equal(privateHandAdd.length, 1, 'a private effect hand change must retain a generic count-only row')
assert.equal(JSON.stringify(privateHandAdd).includes('绝密卡名'), false)
assert.equal(JSON.stringify(privateHandAdd).includes('响应时点'), false)

const deduplicatedPublicHandAdd = projectLog([
  event(1, 'reveal', '〈来源卡〉展示〈甲军团〉并加入手牌', [a, source]),
  event(2, 'authority-event', '测试甲因效果将1张牌加入手牌，进入响应时点', [], 0),
], 0, [])
assert.equal(deduplicatedPublicHandAdd.length, 1, 'a public hand add and its authority timing must not render twice')
const independentPrivateHandAdd = projectLog([
  event(1, 'reveal', '〈来源卡〉展示〈甲军团〉并加入手牌', [a, source]),
  event(2, 'dice', '掷骰：4点', [], 1),
  event(3, 'authority-event', '测试甲因效果将2张牌加入手牌，进入响应时点', [], 0),
], 0, [])
assert.equal(independentPrivateHandAdd.length, 3,
  'a later independent private hand add must not be swallowed by a nearby public hand add')
assert(independentPrivateHandAdd.some(row => row.kind === 'line' && row.icon === 'hand-add'
  && row.badges.some(item => item.value === '2张')))

const safeRows = projectLog([
  ...representative,
  ...PLAYER_LOG_REDLINE_TERMS.map((term, index) => event(100 + index, 'effect-failed', `${term}失败`, [source])),
  event(200, 'effect', '发动公开效果', [source], 0, { effectText: '重新校验后失效' }),
], 0, [])
assert.deepEqual(playerLogContainsForbiddenTerms(safeRows), [], 'player projection must not contain engine terminology')
assert.equal(JSON.stringify(safeRows).includes('测试甲'), false, 'player nicknames must never enter projected rows')

const sameNameTargetA = card('同名军团', 'same-a')
const sameNameTargetB = card('同名军团', 'same-b')
const mixedCombats = [
  event(700, 'attack', '私密审计文本', [a, sameNameTargetA], 0, { playerCombat: {
    combatId: 'battle-a', eventKind: 'attack', outcomeCode: 'declared', attackerTroops: 0,
  } }),
  event(701, 'attack', '私密审计文本', [a, sameNameTargetB], 0, { playerCombat: {
    combatId: 'battle-b', eventKind: 'attack', outcomeCode: 'declared',
  } }),
  event(702, 'combat', '不属于 battle-a', [a, sameNameTargetB], 0, { playerCombat: {
    combatId: 'battle-b', eventKind: 'combat', outcomeCode: 'defeated',
    targetInstanceId: sameNameTargetB.instanceId,
  } }),
  event(703, 'attack-aborted', '后台 reason 含私有手牌', [], 0, { playerCombat: {
    combatId: 'battle-a', eventKind: 'attack-aborted', outcomeCode: 'aborted',
    publicReasonCode: 'target-left',
  } }),
]
const mixedRows = projectLog([mixedCombats[3], mixedCombats[1], mixedCombats[2], mixedCombats[0], mixedCombats[2]], 1, [])
assert.deepEqual(mixedRows.map(row => row.kind === 'combat' ? [row.defender === '主宰' ? '' : row.defender.instanceId, row.result] : []),
  [['same-a', '进攻中止'], ['same-b', '击破']],
  'out-of-order, duplicate and same-name combat events must group by combat id')
assert.equal(mixedRows[0].attackTroops, 0, 'authoritative zero is a real value')
assert.equal(mixedRows[1].attackTroops, undefined, 'missing historical value must stay missing')
assert.equal(JSON.stringify(mixedRows).includes('私有手牌'), false, 'backend audit text must not enter combat rows')
assert(mixedRows[0].detail.some(row => row.parts.some(part => part.text.includes('被进攻军团已离场'))))

const invalidSupport = projectLog([
  event(710, 'attack', '审计文本', [a, b], 0, { playerCombat: {
    combatId: 'support-invalid', eventKind: 'attack', outcomeCode: 'declared',
  } }),
  event(711, 'defense-invalid', '错误：私有候选', [], 1, { playerCombat: {
    combatId: 'support-invalid', eventKind: 'defense-invalid', outcomeCode: 'invalid-support',
    publicReasonCode: 'extra-cost-unpaid',
  } }),
], 0, [])
assert.equal(invalidSupport[0].result, '支援无效；战斗结果未记录')
assert.equal(JSON.stringify(invalidSupport).includes('私有候选'), false)

const stableAttacker = card('稳定进攻军团', 'stable-attacker')
const stableTarget = card('稳定目标军团', 'stable-target')
const stableCombat = [
  event(790, 'attack', '稳定进攻', [stableAttacker, stableTarget], 0, { playerCombat: {
    combatId: 'stable-neighbor', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: stableAttacker.instanceId, targetInstanceId: stableTarget.instanceId,
  } }),
  event(791, 'combat', '稳定结算', [stableAttacker, stableTarget], 0, { playerCombat: {
    combatId: 'stable-neighbor', eventKind: 'combat', outcomeCode: 'not-defeated',
    attackerInstanceId: stableAttacker.instanceId, targetInstanceId: stableTarget.instanceId,
  } }),
]
const transmissionVariants = events => [
  ['ordered', events],
  ['reverse', [...events].reverse()],
  ['duplicate-reconnect', [...events, ...events].reverse()],
]
const viewerVariants = [[0, false], [1, false], [-1, true]]
const assertOnlyStableCombatRemains = (events, label) => {
  for (const [transport, delivered] of transmissionVariants(events)) {
    for (const [you, neutral] of viewerVariants) {
      const rows = projectLog([...delivered, ...stableCombat], you, [], neutral)
        .filter(row => row.kind === 'combat')
      assert.deepEqual(rows.map(row => row.attacker.instanceId), [stableAttacker.instanceId],
        `${label} must fail closed without hiding another combat (${transport}/${you}/${neutral})`)
    }
  }
}

const secondRoot = card('冲突进攻军团', 'conflicting-root')
assertOnlyStableCombatRemains([
  event(760, 'attack', '第一进攻根', [a, b], 0, { playerCombat: {
    combatId: 'duplicate-attack-root', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
  event(761, 'attack', '第二进攻根', [secondRoot, b], 0, { playerCombat: {
    combatId: 'duplicate-attack-root', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: secondRoot.instanceId, targetInstanceId: b.instanceId,
  } }),
  event(762, 'combat', '冲突组结算', [a, b], 0, { playerCombat: {
    combatId: 'duplicate-attack-root', eventKind: 'combat', outcomeCode: 'defeated',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
], 'two distinct attack roots in one combat id')

const retransmittedRoot = event(770, 'attack', '同一进攻根重传', [a, b], 0, { playerCombat: {
  combatId: 'retransmitted-attack-root', eventKind: 'attack', outcomeCode: 'declared',
  attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
} })
for (const [transport, delivered] of transmissionVariants([
  retransmittedRoot,
  event(771, 'combat', '同一进攻结算', [a, b], 0, { playerCombat: {
    combatId: 'retransmitted-attack-root', eventKind: 'combat', outcomeCode: 'defeated',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
])) {
  for (const [you, neutral] of viewerVariants) {
    const rows = projectLog(delivered, you, [], neutral).filter(row => row.kind === 'combat')
    assert.equal(rows.length, 1, `same-sequence retransmission stays one legal root (${transport}/${you}/${neutral})`)
    assert.equal(rows[0].attacker.instanceId, a.instanceId)
  }
}

assertOnlyStableCombatRemains([
  event(780, 'attack', '抵挡冲突进攻', [a, b], 0, { playerCombat: {
    combatId: 'invalid-and-blocked', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
  event(781, 'defense-invalid', '抵挡已无效', [], 1, { playerCombat: {
    combatId: 'invalid-and-blocked', eventKind: 'defense-invalid', outcomeCode: 'invalid-block',
  } }),
  event(782, 'defense', '却又宣称完成抵挡', [blockOne], 1, { playerCombat: {
    combatId: 'invalid-and-blocked', eventKind: 'defense', outcomeCode: 'blocked',
  } }),
], 'invalid-block and blocked terminal conflict')

assertOnlyStableCombatRemains([
  event(783, 'attack', '支援冲突进攻', [a, b], 0, { playerCombat: {
    combatId: 'invalid-and-supported', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
  event(784, 'defense-invalid', '支援已无效', [], 1, { playerCombat: {
    combatId: 'invalid-and-supported', eventKind: 'defense-invalid', outcomeCode: 'invalid-support',
  } }),
  event(785, 'support', '却又宣称完成支援', [supporter, a, b], 1, { playerCombat: {
    combatId: 'invalid-and-supported', eventKind: 'support', outcomeCode: 'supported',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
], 'invalid-support and supported terminal conflict')

const validInvalidBlockDamage = projectLog([
  event(800, 'attack', '进攻主宰', [a], 0, { playerCombat: {
    combatId: 'valid-invalid-block-damage', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId,
  } }),
  event(801, 'defense-invalid', '抵挡无效', [], 1, { playerCombat: {
    combatId: 'valid-invalid-block-damage', eventKind: 'defense-invalid', outcomeCode: 'invalid-block',
  } }),
  event(802, 'defense', '未抵挡并受到伤害', [a], 1, { playerCombat: {
    combatId: 'valid-invalid-block-damage', eventKind: 'defense', outcomeCode: 'unblocked',
    attackerInstanceId: a.instanceId, masterDamage: 1,
  } }),
], 0, [])
assert.equal(validInvalidBlockDamage[0].result, '抵挡无效；造成伤害',
  'an invalid block may legitimately continue to an unblocked master-damage result')
const validInvalidBlockSettlement = projectLog([
  event(810, 'attack', '进攻军团', [a, b], 0, { playerCombat: {
    combatId: 'valid-invalid-block-settlement', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
  event(811, 'defense-invalid', '抵挡无效', [], 1, { playerCombat: {
    combatId: 'valid-invalid-block-settlement', eventKind: 'defense-invalid', outcomeCode: 'invalid-block',
  } }),
  event(812, 'combat', '继续交战并击破', [a, b], 0, { playerCombat: {
    combatId: 'valid-invalid-block-settlement', eventKind: 'combat', outcomeCode: 'defeated',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
], 0, [])
assert.equal(validInvalidBlockSettlement[0].result, '抵挡无效；击破',
  'an invalid block must not hide the later legitimate legion settlement')
const validInvalidSupportSettlement = projectLog([
  event(820, 'attack', '进攻军团', [a, b], 0, { playerCombat: {
    combatId: 'valid-invalid-support-settlement', eventKind: 'attack', outcomeCode: 'declared',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
  event(821, 'defense-invalid', '支援无效', [], 1, { playerCombat: {
    combatId: 'valid-invalid-support-settlement', eventKind: 'defense-invalid', outcomeCode: 'invalid-support',
  } }),
  event(822, 'combat', '继续交战且未击破', [a, b], 0, { playerCombat: {
    combatId: 'valid-invalid-support-settlement', eventKind: 'combat', outcomeCode: 'not-defeated',
    attackerInstanceId: a.instanceId, targetInstanceId: b.instanceId,
  } }),
], 0, [])
assert.equal(validInvalidSupportSettlement[0].result, '支援无效；未击破',
  'an invalid support must not hide the later legitimate legion settlement')

const legacyBattle = projectLog([event(720, 'attack', '旧记录 9999 vs 8888', [a, b], 0)], 0, [])[0]
assert.equal(legacyBattle.result, '战斗结果未记录')
assert.equal(legacyBattle.attackTroops, undefined)
assert.equal(legacyBattle.defendTroops, undefined)
const unrelatedDamage = projectLog([
  event(721, 'attack', '旧记录', [a, b], 0),
  event(722, 'damage', '对方的主宰受到1点非战斗伤害', [], 1),
], 0, [])
assert.equal(unrelatedDamage[0].result, '战斗结果未记录')
assert.equal(unrelatedDamage[0].damage, undefined, 'non-combat damage must not attach to a battle')

const combatReplay = replayGameAt({
  match: { matchId: 'combat-replay', roomCode: 'COMBAT' },
  commands: [{ state: { Events: mixedCombats.map(item => ({
    Sequence: item.sequence, Type: item.type, PlayerIndex: item.playerIndex,
    Text: item.text, Cards: item.cards,
    PlayerCombat: item.playerCombat && {
      CombatId: item.playerCombat.combatId, EventKind: item.playerCombat.eventKind,
      OutcomeCode: item.playerCombat.outcomeCode, PublicReasonCode: item.playerCombat.publicReasonCode,
      AttackerTroops: item.playerCombat.attackerTroops,
      TargetInstanceId: item.playerCombat.targetInstanceId,
    },
  })) }, revision: 1 }],
  viewerPlayerIndex: 1,
}, 0)
assert(combatReplay)
assert.deepEqual(projectLog(combatReplay.recentEvents ?? [], 1, []).map(row => row.kind === 'combat' ? row.result : ''),
  ['进攻中止', '击破'], 'replay must preserve combat id and authoritative outcome')
const truncatedCombatWindow = projectLog([
  event(800, 'attack-aborted', '内部安全边界', [], 0, { playerCombat: {
    combatId: 'older-attack', eventKind: 'attack-aborted', outcomeCode: 'aborted',
    publicReasonCode: 'attacker-left',
  } }),
], 0, [])
assert.equal(truncatedCombatWindow.length, 1, 'a bounded recent-event window must retain its orphaned outcome')
assert.deepEqual(truncatedCombatWindow[0].parts.map(part => part.text), ['本次战斗：进攻中止'])

// Stage 4B-1 red matrix: legacy events do not carry a stable combat id or a
// structured outcome. Nearby events may be caused by another effect, so they
// cannot establish the result of this attack.
const legacyCombatChecks = [
  ['unlinked departure must not assert a kill', () => {
    const projected = projectLog([
      event(300, 'attack', '甲军团进攻乙军团', [a, b]),
      event(301, 'leave', '乙军团因其他效果离场', [b], 1),
    ], 0, [])
    return projected[0]?.kind === 'combat' && projected[0].result !== '击破'
  }],
  ['unlinked defense must not assert a block', () => {
    const projected = projectLog([
      event(310, 'attack', '甲军团进攻主宰', [a]),
      event(311, 'defense', '弃置军团抵挡另一次进攻', [blockOne], 1),
    ], 0, [])
    return projected[0]?.kind === 'combat' && projected[0].result !== '被抵挡'
  }],
  ['unlinked support must not be labeled a block', () => {
    const projected = projectLog([
      event(320, 'attack', '甲军团进攻乙军团', [a, b]),
      event(321, 'support', '支援本次进攻', [supporter, b, a], 1),
    ], 0, [])
    return projected[0]?.kind === 'combat' && projected[0].result !== '被抵挡'
  }],
  ['attack abort must not be labeled a completed combat', () => {
    const projected = projectLog([
      event(330, 'attack', '甲军团进攻乙军团', [a, b]),
      event(331, 'attack-aborted', '进攻军团已离场，返回主要阶段', [], 0),
    ], 0, [])
    return projected[0]?.kind === 'combat' && projected[0].result !== '未击破'
  }],
]
const legacyCombatFailures = legacyCombatChecks.filter(([, check]) => !check()).map(([name]) => name)
assert.deepEqual(legacyCombatFailures, [], 'Stage 4B-1 legacy combat facts must not be inferred from adjacency')

const movementFact = (instanceId, battlefieldPlayerIndex, fromRow, fromSlot, toRow, toSlot) => ({
  instanceId, battlefieldPlayerIndex, fromRow, fromSlot, toRow, toSlot,
})
const movementEvent = (facts, cards = [a], type = 'move', actor = 0) =>
  event(900, type, '不应从此文本推断位置', cards, actor, { playerBattlefieldMovement: { facts } })
// A 方案：效果/登场行会独立成行，位移事实因此可能出现在独立行里，按整页聚合校验。
const detailText = row => row?.detail?.flatMap(detail => detail.parts.map(part => part.text)).join('') ?? ''
const pageText = rows => rows.map(row => (row.parts ?? []).map(part => part.text).join('')
  + (row.detail ?? []).flatMap(detail => detail.parts.map(part => part.text)).join('')).join('')

for (const names of [['主神','甲','乙'], ['甲','乙','丙','丁']]) {
  const seat = names.length - 1, ally = seat - 1
  const turn = { playerLogGroupId: 'turn:5', playerLogTiming: 'turn-start' }
  const actions = [
    ...names.map((_, i) => event(i + 1, 'mulligan', '调度手牌1张', [], i)),
    event(10, 'turn-start', '第5回合', [], ally, turn),
    event(11, 'turn-begin', '回合开始：抽取1张牌', [], ally, turn),
    event(12, 'turn-begin', '回合开始：抽取1张牌', [], seat, turn),
    event(13, 'draw', '抽取1张牌', [card('未公开内容', 'private', true)], ally),
  ]
  const rows = projectLog(actions, seat, names)
  assert.deepEqual(rows.slice(0, names.length).map(row => row.actor),
    names.map((name,i) => (i >= ally ? '我方·' : '对方·') + name))
  assert.equal(rows.find(row => row.kind === 'turn').side, '我方')
  assert.deepEqual(rows.slice(-3).map(row => row.actor), ['我方·'+names[ally], '我方·'+names[seat], '我方·'+names[ally]])
  assert.ok(!JSON.stringify(rows).includes('未公开内容'))
  const reverse = projectLog(actions, 0, names, true)
  assert.equal(reverse.at(-1).actor, '上方·'+names[ally])
  assert.equal(projectLog(actions, seat, names, true).at(-1).actor, '下方·'+names[ally])
  assert.equal(projectLog([event(1,'initiative-choice','选择先攻',[],seat)],seat,names,false,ally)[0].parts[0].text, '选择先攻')
  const returning = event(20, 'return', '未公开内容', [], seat, { playerLibraryReturn: {
    operationId: 'library-return:' + seat + ':20', libraryOwner: seat, topCount: 0, bottomCount: 1, shuffledCount: 0, identitiesPublic: false,
  } })
  assert.match(pageText(projectLog([returning], ally, names)), /返回牌库底部/)
  assert.match(pageText(projectLog([returning], 0, ['甲', '乙'])), /位置未记录/)
  const dice = (a,b,viewer,neutral=false) => pageText(projectLog([event(21, 'dice',
    '〈雷霆天怒〉掷骰：第一队 '+a+'，第二队 '+b+'，最低队伍依次选择执行者', [], null)], viewer, names, neutral))
  assert.equal(dice(1,6,seat), '我方 6 点，对方 1 点，对方最低')
  assert.equal(dice(1,6,ally,true), '下方 6 点，上方 1 点，上方最低')
  assert.equal(dice(1,6,0), '我方 1 点，对方 6 点，我方最低')
  assert.match(dice(3,3,0),/同为最低，双方依次选择执行者/)
  assert.match(dice(8,3,0),/未记录/)
  if (names.length === 4) assert.equal(dice(1,6,1),dice(1,6,0))
  const covered = projectLog([
    event(1,'attack','进攻',[a,b],0,{playerCombat:{combatId:'allied',eventKind:'attack',outcomeCode:'declared'}}),
    event(2,'support','支援',[supporter,b,a],ally,{playerCombat:{combatId:'allied',eventKind:'support',outcomeCode:'supported',
      attackerInstanceId:a.instanceId,targetInstanceId:b.instanceId}}),
  ],seat,names)
  assert.ok(pageText(covered).includes('我方·'+names[ally]+'完成支援'))
  assert.equal(pageText(projectLog([event(24,'game-over','胜利',[],ally)],seat,names)), '我方胜利')
}
for (const names of [['主神','甲','乙'], ['甲','乙','丙','丁']]) {
  const seat = names.length - 1
  const move = movementEvent([movementFact('a', seat, 0, 2, 1, 3)], [a], 'move', seat)
  assert.ok(pageText(projectLog([move], seat - 1, names)).includes('从我方前排右中格移动至我方后排右格'))
  assert.ok(pageText(projectLog([move], 0, names)).includes('从对方前排右中格移动至对方后排右格'))
}
for (const viewer of [0, 1]) {
  for (const owner of [0, 1]) {
    for (const fromRow of [0, 1]) {
      for (const fromSlot of [0, 1, 2]) {
        const toRow = 1 - fromRow
        const projected = projectLog([movementEvent([
          movementFact('a', owner, fromRow, fromSlot, toRow, fromSlot),
        ], [source, a], 'faction-effect', 1 - owner)], viewer, [])
        const label = owner === viewer ? '我方' : '对方'
        const columns = ['左格', '中格', '右格']
        const expected = `〈甲军团〉从${label}${fromRow === 0 ? '前排' : '后排'}${columns[fromSlot]}移动至${label}${toRow === 0 ? '前排' : '后排'}${columns[fromSlot]}`
        assert.ok(pageText(projected).includes(expected), 'movement location must follow fact owner, not event actor or current board')
      }
    }
  }
}
const neutralMovement = projectLog([movementEvent([movementFact('a', 0, 0, 0, 1, 2)])], 0, [], true)[0]
assert.equal(detailText(neutralMovement), '〈甲军团〉从下方前排左格移动至下方后排右格')
assert.equal(neutralMovement.actor, '下方')
const swapped = projectLog([movementEvent([
  movementFact('a', 0, 0, 0, 1, 1), movementFact('b', 0, 1, 1, 0, 0),
], [a, b])], 0, [])[0]
assert.equal(swapped.detail.length, 2, 'one swap event retains two ordered movement facts')
assert.equal(detailText(swapped), '〈甲军团〉从我方前排左格移动至我方后排中格〈乙军团〉从我方后排中格移动至我方前排左格')
const sameName = card('甲军团', 'same-name')
const sameNameMove = projectLog([movementEvent([
  movementFact('same-name', 0, 0, 1, 1, 1),
], [a, sameName])], 0, [])[0]
assert.equal(sameNameMove.detail[0].parts[0].card.instanceId, 'same-name', 'same-name cards bind by instance id')
for (const invalid of [
  movementEvent([movementFact('missing', 0, 0, 0, 1, 0)]),
  movementEvent([movementFact('a', 2, 0, 0, 1, 0)]),
  movementEvent([movementFact('a', 0, 0, 3, 1, 0)]),
  movementEvent([movementFact('a', 0, 0, 0, 0, 0)]),
  movementEvent([movementFact('a', 0, 0, 0, 1, 0)], [card('甲军团', 'a', true)]),
  movementEvent([movementFact('a', 0, 0, 0, 1, 0)], [a], 'put'),
  event(900, 'move', '旧记录前排左格到后排右格', [a]),
]) {
  assert.equal(detailText(projectLog([invalid], 0, [])[0]), '', 'unsafe or legacy movement must not invent a location')
}
assert.equal(detailText(projectLog([event(901, 'move', '进入墓地', [a])], 0, [])[0]), '',
  'hand-to-grave and other non-battlefield move events must stay untagged')
const movementReplay = replayGameAt({
  match: { matchId: 'movement-replay', roomCode: 'MOVE' },
  commands: [{ state: { Events: [{ Sequence: 1, Type: 'move', PlayerIndex: 0, Text: '移动', Cards: [a],
    PlayerBattlefieldMovement: { Facts: [{ InstanceId: 'a', BattlefieldPlayerIndex: 0,
      FromRow: 0, FromSlot: 0, ToRow: 1, ToSlot: 2 }] },
  }] }, revision: 1 }], viewerPlayerIndex: 0,
}, 0)
assert.equal(detailText(projectLog(movementReplay?.recentEvents ?? [], 0, [])[0]),
  '〈甲军团〉从我方前排左格移动至我方后排右格', 'replay restores structured movement facts')

console.log(`battle log view model: ${rows.length + cancelled.length + otherworldRune.length + effectWithCardCost.length + trial.length + stateChanges.length + standaloneCost.length + fieldEffect.length + combat.length + masterNotDefended.length + masterDefended.length + invalidDefense.length + supported.length + attackerDeparture.length + publicHandAdd.length + privateHandAdd.length + deduplicatedPublicHandAdd.length + safeRows.length} projected rows verified`)
