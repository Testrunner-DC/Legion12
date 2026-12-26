import { shallowRef } from 'vue'
import type { MatchVariant } from './types'

// Keep the client controls limited to friend rooms and sandbox.
export const variantsOpen: boolean = true
export interface VariantGame {
  variantId: MatchVariant
  seats: number[]
  cities: (string | null)[]
  cityStates?: ({
    instanceId: string
    name: string
    tapped: boolean
    effectText: string
    abilities: { id: string; label: string; enabled: boolean; disabledReason?: string; triggerOnly?: boolean }[]
  } | null)[]
  armor: { instanceId: string; cardId: string }[][]
  sharedAvailable: boolean
  endMask?: number
}
export interface TeamFrame {
  matchId: string
  roomCode: string
  me: number
  teammate: string
  offsetMs: number
  state: {
    revision: number
    owner: number | null
    ownerUntil: string | null
    offerBy: number | null
    offerUntil: string | null
    notice: { sender: number; code: string; until: string } | null
  }
}
export const teamFrame = shallowRef<TeamFrame | null>(null)

type Sides = { variant?: VariantGame }
export function sideOf(game: Sides, seat: number) {
  return game.variant?.seats[seat] ?? seat
}
export function opposingSeat(game: Sides, seat: number) {
  const sides = game.variant?.seats
  return sides ? sides.findIndex(side => side !== sides[seat]) : 1 - seat
}
