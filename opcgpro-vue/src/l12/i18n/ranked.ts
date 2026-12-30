import { computed } from 'vue'
import type { RankedBroadcast } from '../platform'
import { preferred, resources, ui } from './language.ts'

// Keep configured names opaque unless they are known ranked vocabulary.
// A custom title may also happen to be a translated button or card name.
const rankedNames = new Set([
  '秩序', '混沌', '命运', '初阶', '进阶', '精英', '统领', '冠冕',
  '秩序冠首', '秩序中枢', '混沌冠首', '混沌先声', '命运冠首', '命运织者',
  '统御者', '始乱者', '织命者', '代行主君', '混沌领主', '守望天士',
  '混沌候选Ⅰ', '余烬行者Ⅱ', '破败先锋Ⅲ', '毁灭先驱Ⅳ', '邪眼王者Ⅴ',
  '命运候选Ⅰ', '迷雾旅人Ⅱ', '星轨从士Ⅲ', '预命骑士Ⅳ', '触天观士Ⅴ',
  '秩序候选Ⅰ', '神域卫士Ⅱ', '圣所执律Ⅲ', '天道裁决Ⅳ', '秩序神将Ⅴ',
  '历史版本未记录', '未完成定级', '未定级', '尚未选择',
])

// Master IDs in the published S and ST sets end in M followed by a number.
const masterNames = computed(() => new Set(
  Object.entries(resources.value?.cards ?? {}).filter(([id]) => /M\d+$/.test(id)).map(([, card]) => card.zh[0]),
))

export function rankedText(value?: string | null): string {
  const key = value ?? ''
  const lang = preferred.value
  if (lang === 'zh') return key
  if (rankedNames.has(key)) return ui(key)
  const progress = /^(定级|七曜值) ([+\-−]?[\d,./，\u00a0\u202f—]+)$/.exec(key)
  if (progress) return ui(progress[1]) + ' ' + progress[2]
  const rank = /^第\s*(\d+)\s*名$/.exec(key)
  if (rank) return lang === 'ja' ? rank[1] + '位' : '#' + rank[1]
  if (key.startsWith('最强')) {
    // DefaultMasterTitle shortens 天照大神 to 天照.
    const name = key.slice(2)
    if (name === '天照') return lang === 'ja' ? '最強天照' : 'Top Amaterasu'
    if (masterNames.value.has(name)) return (lang === 'ja' ? '最強' : 'Top ') + ui(name)
  }
  return key
}

// Stored broadcasts have an event type and one sentence. Match only the
// corresponding server template, and never run player names through ui().
export function broadcastText({ eventType, message }: Pick<RankedBroadcast, 'eventType' | 'message'>) {
  if (preferred.value === 'zh') return message
  const ja = preferred.value === 'ja'
  const parts = /^【([^【】]+)】(.+)$/.exec(message)
  if (!parts) return message
  const faction = rankedText(parts[1])
  const prefix = ja ? '【' + faction + '】' : '[' + faction + '] '
  const body = parts[2]
  if (eventType === 'win-streak') {
    const win = /^(.+) 已取得 (\d+) 连胜$/.exec(body)
    if (win) return prefix + win[1] + (ja ? 'が' + win[2] + '連勝' : ' has won ' + win[2] + ' in a row')
  } else if (eventType === 'streak-ended') {
    const end = /^(.+) 的 (\d+) 连胜$/.exec(body)
    const players = end?.[1].split(' 终结了 ')
    if (end && players?.length === 2 && players.every(Boolean)) {
      return prefix + players[0] + (ja ? 'が' + players[1] + 'の連勝を' + end[2] + 'でストップ'
        : ' ended ' + players[1] + '’s ' + end[2] + '-win streak')
    }
  } else if (eventType === 'highest-tier') {
    const promoted = body.split(' 晋升至 ')
    if (promoted.length === 2 && promoted.every(Boolean)) {
      const tier = rankedText(promoted[1])
      return prefix + promoted[0] + (ja ? 'が' + tier + 'に昇格' : ' reached ' + tier)
    }
  } else if (eventType === 'faction-first' || eventType === 'faction-top-five' || /^master-champion-.+$/.test(eventType)) {
    const earned = /^(.+) 获得称号「(.+)」$/.exec(body)
    if (earned && !earned[1].includes(' 获得称号「')) {
      const title = rankedText(earned[2])
      return prefix + earned[1] + (ja ? 'が称号「' + title + '」を獲得' : ' earned the title “' + title + '”')
    }
  }
  return message
}
