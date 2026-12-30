import { parse } from 'vue/compiler-sfc'
import type { Plugin } from 'vite'

// Bind only display text before Vue compiles the template. No DOM observer,
// runtime traversal, event argument rewrite, or changes to model/option values.
const han = /[\u3400-\u9fff]/
const textAttrs = new Set(['placeholder', 'title', 'aria-label', 'alt', 'hint', 'label', 'empty-text'])
// Vue component bindings are typed inputs, even when named like HTML text
// attributes. Only opt in verified display props, never arbitrary callbacks.
const componentTextProps = new Set([
  'CardImage:alt', 'MobileDeferredCardImage:alt', 'MasterMatchupMatrix:empty-text',
  'MobileFilterSheet:title', 'router-link:title',
])
const safeKeys = /^(?:item|tab|entry|action|mode|stage|phase|group|option|choice|topicItem|field|filter|button|step|setting)\.label$/
const gameKeys = /^(?:label\(choice\)|label|promptTitle|prompt\.presentation\.title|combatStageLabel|handInstruction|handConsequence|handAlternative|mobileTurn\.label|mobileTurn\.title|combat\.attacker\.name|combat\.targetName|mobileTrialAbilityCard\.name|inlinePromptRange\(\w+\)|decisionTitle\(\w+\)|promptSituationCopy\(\w+\)|promptSubmissionCopy\(\w+\))$/
const fields: Record<string, string[]> = {
  SingleCardPicker: ['title','factionLabel(key)'],
  GmPanel: ['label','card.name',"selectedCatalogCard?.nameZh || '选择卡片'","selectedCatalogCard?.number || '从完整卡牌图鉴筛选'"],
  PhaseTrack: ['line'],
  VariantModePicker: ['m.label','activeRule','titleOf(m)'],
  TeamActions: ['primaryAction.label','signal.label','validNotice.label','lockStatusText'],
  VariantBoardBar: ['actionLabel','lockLabel','cityStatus'],
  CardArchive: ['typeLabels[key]','factionLabel(key)','value','activeFilterSummary'],
  L12DeckEditor: ['typeLabels[key]','factionLabel(key)','editorSaveState','detailContext','trial.nameZh'],
  TournamentHubPage: ['notice','item[1]','group.title','status.label','sectionLabel'],
  TournamentSummaryList: ['group.title'],
  BattleHubPage: ['faction.name','pendingFactionName','option.label'],
  RankingsPage: ['filterSummary','headingScope','item.name','item','row.faction','row.masterName','faction.name','row.league'],
  NewsPage: ['pageCopy.title','pageCopy.all','pageCopy.search','pageCopy.empty','loadError || pageCopy.empty'],
  TutorialPreviewPage: ['chapter.title','current[0]','current[1]','part[0]',"practice?.label ?? '返回规则中心'","practice?.title ?? '进攻主宰'"],
  TutorialGuidanceOverlay: ['coachText',"explanation?.title ?? '教学说明'",'explanation.body',"visibleGuide?.eyebrow || '新手教学'",'visibleGuide?.title || lessonTitle','visibleGuide?.body','anchorUnavailable'],
  TutorialPage: ['practice?.title ?? chapter.title','formal?.goal ?? hook','practice.label','act(i)','act(index)','item.title','availabilityCopy','chapter.title','chapter.hook','item.hook','current.title','current.hook','chapterLabel'],
  SoloResult: ['item.title','next.title','reason',"!success ? item.start : '重复达成同一题只计一次。'"],
  TutorialCommand: ['goal[level]',"['提示','怎么做','收起'][level]"],
  TutorialTrial: ['title','result','practiceLabel','advance'],
  SoloChallengePage: ['item.start','item.evidence','item.retry','chapter.title','item.title','item.goal','task.title','task.description'],
  BattleResult: ['resultMode','reason','title','metric.label'],
  L12SettingsModal: ['notificationPermissionLabel', 'notificationActionLabel'],
  RuleCenterPage: ['ruleExercise(item.id)','tabLabels[tab]', 'item.description', 'keyword', 'item.kind', 'item.category', 'value', 'tag', 'topic', 'category'],
  OfficialHomePage: ['newsHeading', 'productHeading', 'videoHeading'],
  ProfilePage: ['authSubmitLabel', 'statisticsRangeLabel'],
  BattleEventLog: ['row.result', 'item.value', 'row.side', 'row.effectText', 'detail.effectText', 'display(part.text)', 'row.attacker.name', 'row.defender.name'],
}
function visibleExpression(s: string, file: string) {
  if (file === 'GraveyardSelectionPanel' && s === 'label(id)') return 'l12BattleText'
  if (file === 'BattleEventLog' && (fields.BattleEventLog.includes(s) || s.startsWith('row.round ?') || s.startsWith('teamTurns?.get('))) return 'l12BattleText'
  if (file === 'RuleCenterPage' && (fields.RuleCenterPage.includes(s) || safeKeys.test(s))) return 'l12RuleText'
  if (file === 'SiteShell' && s === 'item.label') return 'l12NavText'
  if (file === 'PhaseTrack' && s === 'line') return 'l12PhaseText'
  if (['error','contentError','contentError || policyError','sectionError','loadError','publicLoadError','privateLoadError','policyError','authNotice','recentBroadcastError'].includes(s)) return 'l12UiText'
  if (file === 'TournamentHubPage' && (s.startsWith('!identity ?') || s.startsWith('loading ?'))) return 'l12UiText'
  if (file === 'TutorialPreviewPage' && s.startsWith('signedIn ?')) return 'l12UiText'
  if (file === 'DeckLibraryPage' && s.startsWith('cardFilter ?')) return 'l12UiText'
  if (s.endsWith('.masterName') || /^tournament(?:Status|ViewerRole|Format)Text\(/.test(s)) return 'l12UiText'
  if (fields[file]?.includes(s) || safeKeys.test(s) || s.startsWith('optionLabels.') ||
      /^(?:card|selected|linked\.card|item\.card|entry\.card|selectedCard|master)\??\.nameZh$/.test(s) ||
      /^factionLabels\[/.test(s) || /^cardTypeLabel\(/.test(s)) return 'l12UiText'
  if (gameKeys.test(s) && /GameBoard|PromptOverlay|GameActions|PlayerMat|GamePage/.test(file)) return 'l12BattleText'
  // Both outcomes must be authored interface literals. Never translate a
  // data-driven alternative (for instance, a username with a default value).
  if (han.test(s) && /\?\s*'[^']*'\s*:\s*'[^']*'$/.test(s) && !s.includes('||') && !s.includes('??') && !s.includes('nameZh')) return 'l12UiText'
  return ''
}

export function playerLanguage(): Plugin {
  return {
    name: 'l12-player-language',
    enforce: 'pre',
    transform(source, id) {
      const match = id.replaceAll('\\','/').match(/\/src\/l12\/(.*\/)?([^/]+)\.vue$/)
      if (!match || /^(Admin|Director|Global|ImmediateMaintenance|SiteMediaPicker|ConstructionRuleEditor|SeasonConfiguration|SeasonActivation|ArticleDocument|PublicDeckContentEditor|MediaUpload|CardDetailContent|CardImage|SiteIcon)/.test(match[2])) return
      const file = match[2]
      const { template, scriptSetup } = parse(source, { filename: id }).descriptor
      if (!template?.ast || !scriptSetup || template.lang || template.src) return
      const changes: [number, number, string][] = []
      const helpers = new Set<string>()
      const literal = (s: string) => JSON.stringify(s).replaceAll('<','\\u003c').replaceAll('&','\\u0026')
      type Node = (typeof template.ast.children)[number]
      function walk(node: Node, option = false) {
        if (node.type === 1) {
          if (node.tag === 'pre' || node.tag === 'code' || node.tag === 'textarea' ||
              node.props.some(p => p.name === 'pre' || p.name === 'translate' && p.type === 6 && p.value?.content === 'no')) return
          // An option with an implicit value must keep the original submitted value.
          const implicit = node.tag === 'option' && !node.props.some(p =>
            p.type === 6 ? p.name === 'value' : p.name === 'bind' && p.arg?.type === 4 && p.arg.content === 'value')
          for (const p of node.props) {
            if (p.type === 6 && textAttrs.has(p.name) && p.value && han.test(p.value.content)) {
              const arg = literal(p.value.content).replaceAll("'",'\\u0027')
              helpers.add('l12UiText')
              changes.push([p.loc.start.offset, p.loc.end.offset, ':' + p.name + "='l12UiText(" + arg + ")'"])
            } else if (p.type === 7 && p.name === 'bind' && p.arg?.type === 4 && textAttrs.has(p.arg.content) && p.exp?.type === 4) {
              if (!p.arg.isStatic || (node.tagType !== 0 && !componentTextProps.has(node.tag + ':' + p.arg.content))) continue
              const fn = visibleExpression(p.exp.content.trim(), file)
              if (fn) {
                helpers.add(fn)
                changes.push([p.exp.loc.start.offset, p.exp.loc.end.offset, fn+'('+p.exp.loc.source+')'])
              }
            }
          }
          for (const child of node.children) walk(child, implicit)
        } else if (node.type === 2 && han.test(node.content)) {
          const raw = node.loc.source
          const key = node.content.trim()
          if (option || !key || raw.includes('{{')) return
          helpers.add('l12UiText')
          const left = raw.match(/^\s*/)?.[0].length || 0
          const right = raw.match(/\s*$/)?.[0].length || 0
          changes.push([node.loc.start.offset+left,node.loc.end.offset-right,'{{ l12UiText('+literal(key)+') }}'])
        } else if (node.type === 5 && node.content.type === 4 && !option) {
          const fn = visibleExpression(node.content.content.trim(), file)
          if (fn) {
            helpers.add(fn)
            changes.push([node.content.loc.start.offset,node.content.loc.end.offset,fn+'('+node.content.loc.source+')'])
          }
        }
      }
      for (const child of template.ast.children) walk(child)
      if (!changes.length) return
      const imports = [...helpers].map(h => h === 'l12UiText' ? 'ui as l12UiText' :
        h === 'l12RuleText' ? 'ruleText as l12RuleText' : h === 'l12NavText' ? 'navText as l12NavText' :
        h === 'l12PhaseText' ? 'phaseText as l12PhaseText' : 'battleText as l12BattleText')
      const offset = scriptSetup.loc.start.offset
      changes.push([offset,offset,"\nimport { "+imports.join(', ')+" } from '@/l12/i18n/language'\n"])
      let code = source
      for (const [start,end,value] of changes.sort((a,b) => b[0]-a[0])) code = code.slice(0,start)+value+code.slice(end)
      return { code, map: null }
    },
  }
}
