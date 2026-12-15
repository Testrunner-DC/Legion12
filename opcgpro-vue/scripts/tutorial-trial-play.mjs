import assert from 'node:assert/strict'

// Use the same native touch and projection helpers as the full course.
export async function playTrials({ page, viewport, report, waitState, observe, tap, visibleAction, choosePromptCard, resolveOwnPrompt, pause, capture, sample }) {
  const cases = []
  const before = (await observe()).learning
  const cue = page.locator('[data-trial-cue]')
  const click = (locator, label) => tap(locator, label || String(locator))
  const action = name => click(page.getByRole('button', { name, exact: true }).filter({ visible: true }).first(), name)
  const save = async name => {
    await pause(350)
    const state = await observe()
    assert.deepEqual(state.learning, before)
    const row = { name, matchId: state.matchId, step: state.tutorial?.stepId, phase: state.phase, winner: state.winner,
      hp: state.self?.master.hp, enemyHp: state.enemy?.master.hp, hand: state.self?.hand?.length, revision: state.revision }
    cases.push(row)
    if (sample) await sample(row)
    if (capture) await capture(name)
    return state
  }
  report.trials = cases
  const begin = async (lesson, label) => {
    const state = await waitState(s => !s.pending && s.tutorial?.lessonId === lesson && !cases.some(c => c.matchId === s.matchId), label)
    await cue.waitFor()
    assert.equal(state.gm, false)
    const result = await save(label)
    assert.equal(result.tutorial.lessonId, lesson)
    return result
  }
  const field = id => page.locator('[data-tutorial-anchor="field-slot"][data-tutorial-card-instance="' + id + '"]').filter({ visible: true }).first()
  await save('lobby')
  await click(page.locator('[data-trial=breach]'))
  const first = await begin('breach', 'opening')
  assert.equal(first.enemy.master.hp, 2)
  await action('收起提示')
  await action('教学提示')
  const ids = Object.keys(first.legalAttackTargets).filter(id => first.legalAttackTargets[id].includes('master'))
  assert.equal(ids.length, 2)
  if (viewport.width < 500) ids.reverse()
  for (const [index, id] of ids.entries()) {
    await click(field(id), 'select attacker')
    await click(await visibleAction('attack', id), 'attack')
    await click(page.locator('[data-player-index="1"] .mini-master.targetable'), 'attack Kagutsuchi')
    await waitState(s => !s.pending && s.enemy.master.hp === 1 - index, 'attack reduces HP once')
    if (!index) {
      await page.locator('[data-first-strike=false]').waitFor()
      assert.equal(await cue.locator('span').count(), 0)
      assert.equal(await cue.getByRole('button', { name: '提示', exact: true }).count(), 1)
      if (capture) await capture('independent')
      await click(field(id), 'inspect rested attacker')
      assert.equal(await (await visibleAction('attack', id)).count(), 0)
      assert.match(await cue.innerText(), /它已休整/)
      assert.equal(await cue.getAttribute('data-first-strike'), 'false')
      await save('after-first')
    }
  }
  const over = page.locator('.game-over[role=dialog]')
  await over.waitFor()
  assert.equal((await save('victory')).winner, 0)
  await action('再战 · 宫门夜袭')
  const decline = async () => click(await visibleAction('decline-defense'), 'take hit')
  const defend = async state => {
    await click(page.locator('.hand-card-wrap[data-tutorial-card-instance="' + state.self.hand[0].instanceId + '"]').filter({ visible: true }).first(), 'block with Nie')
    await click(await visibleAction('confirm-defense'), 'confirm block')
  }
  const finish = async (name, hp) => {
    await page.locator('.trial-conclusion').waitFor()
    const state = await save(name)
    assert.equal(state.tutorial.status, 'completed')
    assert.equal(state.self.master.hp, hp)
    return state
  }
  const step = id => waitState(s => !s.pending && s.tutorial?.stepId === id, id)
  const choice = (state, id) => choosePromptCard(state.prompts.find(p => p.playerIndex === 0).promptId, id, id)
  const start = await begin('ambush', 'ambush')
  assert.equal(start.self.master.hp, 10)
  assert.equal(start.self.hand[0].cardId, 'ST01-08')
  await decline()
  const response = await step('response-choose')
  assert.equal(response.self.master.hp, 9)
  await choice(response, 'mode:use')
  await step('response-return')
  await resolveOwnPrompt()
  const summon = await step('response-summon')
  await choice(summon, start.self.hand[0].instanceId)
  await step('response-position')
  await click(page.locator('[data-player-index="0"] .formation-slot.available[data-tutorial-row="0"]').first(), 'place Nie')
  const success = await finish('counter', 9)
  assert(success.self.field.flat().some(c => c?.instanceId === start.self.hand[0].instanceId && !c.tapped))
  assert.equal(success.self.morale.length, start.self.morale.length - 1)
  await action('收起结果')
  await action('查看结果')
  await action('重试这一幕')
  const kept = await begin('ambush', 'decline-counter')
  await decline()
  await choice(await step('response-choose'), 'mode:none')
  const retained = await finish('retained', 9)
  assert.equal(retained.self.hand[0].instanceId, kept.self.hand[0].instanceId)
  assert.equal(retained.self.morale.length, kept.self.morale.length)
  await action('重试这一幕')
  const retry = await begin('ambush', 'defense')
  await defend(retry)
  const defended = await finish('blocked', 10)
  assert(defended.self.graveyard.some(c => c.instanceId === retry.self.hand[0].instanceId))
  await action('再战 · 只剩 1 点血')
  const low = await begin('last-stand', 'critical')
  assert.equal(low.self.master.hp, 1)
  await decline()
  await over.waitFor()
  const defeat = await save('defeat')
  assert.equal(defeat.winner, 1)
  assert.equal(defeat.self.master.hp, 0)
  assert.equal(defeat.prompts.length, 0)
  assert.equal(await cue.count(), 0)
  await action('重试这一幕')
  const again = await begin('last-stand', 'retry')
  await defend(again)
  await finish('saved', 1)
  await action('返回教学')
  await waitState(s => !s.matchId && !s.room && !s.pending, 'leave trial')
  await save('left')
  assert.deepEqual(report.transport.filter(t => t.direction === 'sent' && t.type === 'createTutorial').map(t => t.lessonId),
    ['breach', 'ambush', 'ambush', 'ambush', 'last-stand', 'last-stand'])
  report.cases.push({ viewport, trials: cases })
}
