import { computed, onBeforeUnmount, shallowRef, watch } from 'vue'
import type { ActionEvent, Card, GameState } from '../types'

export type Cue = {
  kind: 'entry' | 'ability' | 'relic' | 'tactic' | 'disaster'
  title: string
  source: string
  target: number
  position: string
  card: Card
  detail: string
  sequence: number
  priority: number
  expires: number
}
type Attack = NonNullable<GameState['pendingDefense']>
type Exchange = Pick<Attack, 'attackerPlayer' | 'attackerInstanceId' | 'target'>

function publicFace(card?: Card | null): card is Card {
  return !!card && !card.hidden && !!card.instanceId && !!card.cardId && card.cardId !== 'hidden-card'
}

// Only declaration sources can go on air. Targets, draw events and the two privileged hands are never sources.
function cueFor(game: GameState, event: ActionEvent, expires: number): Cue | undefined {
  const { type, sequence, playerIndex: side } = event
  const activated = ['effect-activation', 'effect-trigger', 'effect-response'].includes(type)
  if (!activated && !['play', 'put', 'enter', 'disaster'].includes(type)) return
  if (event.effectResultStatus && !['declared','resolved'].includes(event.effectResultStatus)) return
  const source = event.cards?.[0]
  if (!publicFace(source)) return
  const id = source.instanceId
  const shared = { sequence, expires, card: source, detail: event.effectText || source.effectText || '' }
  if (type === 'disaster' || (activated && source.cardType === 'disaster')) {
    const active = game.activeDisaster
    if (!publicFace(active) || active.instanceId !== id) return
    return { ...shared, kind:'disaster', title:'天灾触发', card:active, source:'', position:'', target:-1, priority:5 }
  }
  if (side !== 0 && side !== 1) return
  const player = game.players[side]
  const base = { ...shared, source:player.name, target:1-side, position:'' }
  if (source.cardType === 'tactic' && (type === 'play' || activated)) {
    const counter = source.isCounterTactic || type === 'effect-response'
    return { ...base, kind:'tactic', title:counter ? '反击战术' : '战术打出', priority:counter ? 4 : 3 }
  }
  if (source.cardType === 'artifact' && (activated || type === 'play')) {
    if (![player.relic,...(player.extraRelics ?? [])].some(c => publicFace(c) && c.instanceId === id)) return
    return { ...base, kind:'relic', title:activated ? '圣物发动' : '圣物登场', priority:2 }
  }
  if (!activated && event.originZone === 'field') return
  for (const [owner, p] of game.players.entries()) {
    const index = p.field.flat().findIndex(c => publicFace(c) && c.instanceId === id && c.cardType === 'legion')
    if (index < 0) continue
    const card = p.field[Math.floor(index/3)][index%3]!
    const ability = activated && event.playerLogTiming !== 'enter'
    return { ...base, card, target:1-owner, source:p.name, position:(index<3?'前排 ':'后排 ')+(index%3+1),
      kind:ability?'ability':'entry', title:ability?'军团能力':'军团登场', priority:ability?2:1 }
  }
}

function valid(game: GameState, cue: Cue) {
  const id = cue.card.instanceId
  if (cue.kind === 'disaster') return publicFace(game.activeDisaster) && game.activeDisaster.instanceId === id
  const p = game.players[1-cue.target]
  if (cue.kind === 'tactic') return !game.players.some(side => side.hand?.some(c => c.instanceId === id))
  const cards = cue.kind === 'relic' ? [p.relic,...(p.extraRelics ?? [])] : p.field.flat()
  return cards.some(c => publicFace(c) && c.instanceId === id)
}

export function useDirectorCues(game: () => GameState, enabled: () => boolean, hold: () => number) {
  const current = shallowRef<Cue | null>(null)
  const instant = shallowRef<Exchange | null>(null)
  const queue: Cue[] = []
  const combat = computed(() => game().pendingDefense ?? instant.value)
  const latest = computed(() => Math.max(0, ...(game().recentEvents ?? []).map(e => e.sequence)))
  let timer: number | undefined
  let attackTimer: number | undefined

  function dismiss() {
    window.clearTimeout(timer)
    current.value = null
    if (!enabled() || combat.value) return
    while (queue.length) {
      const cue = queue.shift()!
      if (cue.expires <= Date.now() || !valid(game(), cue)) continue
      current.value = cue
      timer = window.setTimeout(dismiss, hold())
      break
    }
  }
  function reset() {
    window.clearTimeout(attackTimer)
    instant.value = null
    queue.length = 0
    dismiss()
  }
  function enqueue(cue: Cue) {
    const same = (other: Cue) => other.card.instanceId === cue.card.instanceId
    // Play + enter + activation for one card should enrich the caption, never restart the cut.
    if (current.value && same(current.value)) {
      if (cue.priority >= current.value.priority) current.value = { ...cue, sequence:current.value.sequence }
      return
    }
    const i = queue.findIndex(same)
    if (i >= 0 && queue[i].priority > cue.priority) return
    if (i >= 0) queue.splice(i,1)
    queue.push(cue)
    queue.sort((a,b) => b.priority-a.priority || b.sequence-a.sequence)
    if (queue.length > 2) queue.pop()
  }

  watch([latest,enabled,() => game().matchId,() => game().pendingDefense?.attackerInstanceId,
    () => game().turnSerial,hold], ([seq,on,match,pending,turn,ms],[prev,wasOn,oldMatch,oldPending,oldTurn,oldMs]) => {
    if (!on || !wasOn || match !== oldMatch || seq < prev || ms !== oldMs) { reset(); return }
    const fresh = (game().recentEvents ?? []).filter(e => e.sequence > prev)
    const attack = fresh.filter(e => e.type === 'attack').at(-1)
    if (turn !== oldTurn || (pending && pending !== oldPending) || attack) reset()
    if (!pending && attack && publicFace(attack.cards?.[0]) && (attack.playerIndex === 0 || attack.playerIndex === 1)) {
      const target = attack.cards?.[1]
      instant.value = { attackerPlayer:attack.playerIndex, attackerInstanceId:attack.cards[0].instanceId,
        target:target ? { type:'legion', instanceId:target.instanceId } : { type:'master' } }
      attackTimer = window.setTimeout(() => { instant.value = null; dismiss() }, ms < 3000 ? 650 : 1200)
    }
    for (const e of fresh) {
      if (attack && e.sequence <= attack.sequence) continue
      const cue = cueFor(game(),e,Date.now()+ms*1.5)
      if (cue && valid(game(),cue)) enqueue(cue)
    }
    if (!current.value || (queue[0]?.priority ?? 0) > current.value.priority) dismiss()
  })
  watch(() => current.value && valid(game(),current.value), stillPublic => {
    if (stillPublic === false) dismiss()
  })
  onBeforeUnmount(reset)
  return { current, combat, dismiss, reset }
}
