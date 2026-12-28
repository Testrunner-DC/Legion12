export type BoardMode = 'play' | 'attack' | 'move' | 'freeMove' | 'cavalryMove'

type SeatContext = {
  controlled: boolean
  blocked: boolean
  readOnly: boolean
  main: boolean
  busy: boolean
  combat: boolean
  mode: BoardMode
  selected: boolean
  armed: boolean
  gmTarget: boolean
  legion: boolean
  hasRow: boolean
  counter: boolean
  opposingInfiltrator: boolean
}

// Translate board state to the same set of presentation flags for either seat.
// The command dispatcher still checks permissions. GM placement has its own gate.
export function matInteraction(s: SeatContext) {
  const available = s.controlled && s.main && !s.busy
  const playable = (s.legion || s.counter || s.opposingInfiltrator) && (!s.legion || s.hasRow)
  return {
    actionsEnabled: !s.blocked && !s.readOnly && available,
    placementMode: !s.blocked && (s.gmTarget || (available && !s.combat && s.mode === 'play' && s.armed && playable)),
    attackMode: !s.combat && s.mode === 'attack' && s.selected,
    moveMode: s.controlled && s.mode === 'move',
    freeMoveMode: s.controlled && s.mode === 'freeMove',
    cavalryMoveMode: s.controlled && s.mode === 'cavalryMove',
  }
}
