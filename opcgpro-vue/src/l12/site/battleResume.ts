export function battleAccountVerified(accountId: string | undefined, token: string, verified: boolean) {
  return verified && Boolean(accountId && token)
}

export function battleCanContinueGame(accountId: string | undefined, verified: boolean, connection: {
  accountId: string; status: string; recoveryPhase: string; leavingRoom: boolean;
  game: null | { matchId: string; phase: string };
}) {
  return verified && Boolean(accountId) && connection.accountId === accountId
    && connection.status === 'online' && connection.recoveryPhase === 'snapshot-acknowledged'
    && !connection.leavingRoom && Boolean(connection.game?.matchId)
    && connection.game?.phase !== 'GameOver'
}

// No background reads. A notice only points to the event, which rechecks the seat.
export function battleFollowUp(verified: boolean, busy: boolean, pairing: boolean, done: number, length: number) {
  if (!verified || busy) return ''
  if (pairing) return 'pairings'
  return Number.isInteger(done) && done > 0 && done < length ? 'tutorial' : ''
}
