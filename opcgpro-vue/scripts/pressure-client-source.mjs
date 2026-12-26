import assert from 'node:assert/strict'

// Extract the production reducer together with the helpers it closes over.
// Dropping the path-copy helpers used to turn valid deltas into silent nulls.
export function pressureDeltaSource(net) {
  const names = ['cloneDeltaContainer', 'cloneDeltaValue', 'cloneDeltaPath', 'rebuildDeltaGameState', 'clearReconnectTimer']
  const offsets = names.map(name => {
    const marker = 'function ' + name + '('
    const index = net.indexOf(marker)
    assert.ok(index >= 0 && net.lastIndexOf(marker) === index, 'Expected unique client function ' + name)
    return index
  })
  assert.ok(offsets.every((position, i) => !i || position > offsets[i - 1]), 'Delta helper order changed')
  return net.slice(offsets[0], offsets.at(-1))
}

// Preparation only: one socket/room/player/preset, never a gameAction retry.
// The ordinary WsClient recorder observes every frame before this observer.
export function confirmPreparedPreset(peer,{roomCode,playerIndex,deckIndex,timeoutMs,deadline,signal}) {
  const failCode=suffix=>'payload-floor-preset-'+suffix
  if(!peer||typeof roomCode!=='string'||!roomCode||![0,1].includes(playerIndex)
      ||![0,1].includes(deckIndex)||!Number.isFinite(timeoutMs)||timeoutMs<=0
      ||!Number.isFinite(deadline)||peer.presetPreparationObserver)
    return Promise.reject(new Error(failCode('binding-invalid')))
  const until=Math.min(Date.now()+Math.min(timeoutMs,10000),deadline)
  return new Promise((resolve,reject)=>{
    let done=false,attempts=0,busyResponses=0,waiting=false,retryTimer=null,deadlineTimer=null
    const finish=(error,value)=>{
      if(done)return
      done=true;clearTimeout(retryTimer);clearTimeout(deadlineTimer)
      signal?.removeEventListener('abort',abort)
      if(peer.presetPreparationObserver===observe)delete peer.presetPreparationObserver
      if(error)reject(error);else resolve(value)
    }
    const fail=suffix=>finish(new Error(failCode(suffix)))
    const abort=()=>fail('aborted')
    const stateSelected=state=>{
      if(peer.closed||peer.envelope!==null&&peer.envelope!==undefined){fail('game-or-connection-changed');return false}
      if(peer.playerIndex!==playerIndex||state?.type!=='roomState'||state.roomCode!==roomCode
          ||state.yourPlayerIndex!==playerIndex||state.started!==false||!Array.isArray(state.players)){
        fail('room-or-player-changed');return false
      }
      const players=state.players
      if(players.length<1||players.length>2||players.some(row=>![0,1].includes(row?.playerIndex))
          ||new Set(players.map(row=>row.playerIndex)).size!==players.length){fail('players-invalid');return false}
      const own=players.find(row=>row.playerIndex===playerIndex)
      if(!own||!Number.isSafeInteger(own.deckIndex)||own.deckIndex<0||typeof own.customDeck!=='boolean'
          ||own.ready!==false){fail('own-preset-invalid');return false}
      return own.deckIndex===deckIndex&&own.customDeck===false
    }
    const send=()=>{
      retryTimer=null
      if(done)return
      if(signal?.aborted){abort();return}
      if(Date.now()>=until){fail('deadline');return}
      stateSelected(peer.preparationRoomState)
      if(done)return
      if(attempts>=3){fail('busy-exhausted');return}
      attempts++;waiting=true
      try{peer.send({type:'selectDeck',deckIndex})}catch{fail('send-failed')}
    }
    const observe=message=>{
      if(done)return
      if(Date.now()>=until){fail('deadline');return}
      if(peer.playerIndex!==playerIndex||peer.envelope!==null&&peer.envelope!==undefined){fail('game-or-connection-changed');return}
      if(message?.type==='roomState'){
        const selected=stateSelected(message)
        if(!done&&selected&&waiting)finish(null,{attempts,busyResponses,confirmed:true})
      }else if(message?.type==='error'){
        const exact=Object.keys(message).sort().join('|')==='message|requestId|type'
          &&message.message==='房间正在更新，请稍后重试'&&message.requestId===null
        if(!exact){fail('selection-rejected');return}
        busyResponses++
        if(!waiting||retryTimer!==null){fail('unexpected-busy');return}
        waiting=false
        if(attempts>=3){fail('busy-exhausted');return}
        retryTimer=setTimeout(send,attempts*100)
      }else if(['deckRejected','gameState','gameStateDelta','roomClosed','roomLeft','session',
        'connectionRejected','authenticationRequired','maintenanceBlocked'].includes(message?.type))fail('selection-rejected')
    }
    observe.close=()=>fail('connection-closed')
    peer.presetPreparationObserver=observe
    deadlineTimer=setTimeout(()=>fail('deadline'),Math.max(0,until-Date.now()))
    signal?.addEventListener('abort',abort,{once:true})
    send()
  })
}

export function presetPreparationHooks(recordLine) {
  return [
    [recordLine, recordLine+"\n    if(type==='roomState')this.preparationRoomState=message\n    this.presetPreparationObserver?.(message)"],
    ['  onClose() {\n    if (this.closed) return', '  onClose() {\n    this.presetPreparationObserver?.close()\n    if (this.closed) return'],
    ['  close() {\n    this.closed = true', '  close() {\n    this.presetPreparationObserver?.close()\n    this.closed = true'],
    // Drain both join broadcasts and each previous selection before sending the
    // next request. Default presets can already match the requested deck.
    [`  const joined = guest.waitFor(message => message.type === 'roomState', 'room-join')
  guest.send({ type: 'joinRoom', roomCode })
  const joinedState = await joined`,
      `  const pairState = message => message.type === 'roomState' && message.roomCode === roomCode
    && message.started === false && message.players?.length === 2
    && [0,1].every(index => message.players.some(p => p?.playerIndex === index))
  const joined = Promise.all([host.waitFor(pairState, 'room-join-host'), guest.waitFor(pairState, 'room-join')])
  guest.send({ type: 'joinRoom', roomCode })
  const [hostJoined, joinedState] = await joined
  if(hostJoined.yourPlayerIndex !== createdState.yourPlayerIndex) throw new SafeError('room-player-index-invalid')`],
    [`    const selected=peer.waitFor(message=>message.type==='roomState'||message.type==='deckRejected'||message.type==='error','preset-selection')
    peer.send({type:'selectDeck',deckIndex})
    if((await selected).type!=='roomState')throw new SafeError('payload-floor-preset-selection-rejected')`,
      `    const other = peer === host ? guest : host
    const gate = new AbortController()
    const signal = context.signal ? AbortSignal.any([context.signal, gate.signal]) : gate.signal
    try {
      await Promise.all([
        other.waitFor(message => message.type === 'roomState' && message.roomCode === roomCode
          && message.yourPlayerIndex === other.playerIndex && message.started === false
          && message.players?.length === 2, 'preset-broadcast', context.requestTimeoutMs, false, signal),
        confirmPreparedPreset(peer,{roomCode,playerIndex:peer.playerIndex,deckIndex,
          timeoutMs:context.requestTimeoutMs,deadline:context.pressureDeadline,signal}),
      ])
    } catch(error) { throw new SafeError(error.message) }
    finally { gate.abort() }`],
  ]
}
