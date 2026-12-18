import { ref, shallowRef } from 'vue'
import type { Tournament } from '../platform'

// Only the shell needs these flags. Never restore a private broadcast on a new page load.
export const directorTournament = shallowRef<Tournament | null>(null)
export const directorTarget = ref('')
export const directorRanked = ref(false)
