export interface GeneratedPlayerReleaseSection {
  title: string
  items: string[]
}

export interface GeneratedPlayerReleaseEntry {
  date: string
  title: string
  version: string
  sections: GeneratedPlayerReleaseSection[]
}

// Release verification replaces this module with the history for the candidate.
declare const __L12_LOCAL_PLAYER_HISTORY__: GeneratedPlayerReleaseEntry[]
export const generatedPlayerRelease: GeneratedPlayerReleaseEntry | null = null
export const generatedPlayerReleaseHistory: GeneratedPlayerReleaseEntry[] = __L12_LOCAL_PLAYER_HISTORY__
