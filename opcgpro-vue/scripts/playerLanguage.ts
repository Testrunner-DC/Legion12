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
// Literal props are also inputs. A component may use a string as an ID or command.
const literalTextProps = new Set([...componentTextProps,
  'CardChoiceField:label', 'CardChoiceField:placeholder', 'CardChoiceField:hint',
  'BattleSessionDialog:title', 'CardImage:aria-label', 'SingleCardPicker:title',
  'PagedCollection:label', 'AnalyticsSort:label', 'AnalyticsDeck:label',
  'ScopedDisasterAnalytics:title', 'component:aria-label',
])
const safeKeys = /^(?:item|tab|entry|action|mode|stage|phase|group|option|choice|topicItem|field|filter|button|step|setting)\.label$/
const gameKeys = /^(?:label\(choice\)|label|promptTitle|prompt\.presentation\.title|combatStageLabel|handInstruction|handConsequence|handAlternative|mobileTurn\.label|mobileTurn\.title|combat\.attacker\.name|combat\.targetName|mobileTrialAbilityCard\.name|inlinePromptRange\(\w+\)|decisionTitle\(\w+\)|promptSituationCopy\(\w+\)|promptSubmissionCopy\(\w+\))$/
const fields: Record<string, string[]> = {
  SingleCardPicker: ['title','factionLabel(key)','card.name'],
  CardTile: ['card.name'],
  MasterMatchupMatrix: ['master.name'],
  CounterDock: ['card.name','model.card.name','item.name'],
  DisasterDraft: ['card.name','selectedCard?.name',"entry.card?.name ?? (entry.hidden ? '未公开' : entry.current ? waiting ? '进行中' : '待确认' : '—')"],
  GraveyardOverlay: ['card.name'],
  GraveyardSelectionPanel: ['preview.card.name'],
  LibraryOrder: ['card.name'],
  MobileHandDrawer: ['card.name'],
  PlayerMat: ["canShowCardFace(card) ? card.name : '盖伏卡牌'"],
  BattlePlayerIdentity: ["player.master.masterName || '未知主宰'"],
  GmPanel: ['label','card.name',"selectedCatalogCard?.nameZh || '选择卡片'","selectedCatalogCard?.number || '从完整卡牌图鉴筛选'"],
  PhaseTrack: ['line'],
  VariantModePicker: ['m.label','activeRule','titleOf(m)'],
  TeamActions: ['primaryAction.label','signal.label','validNotice.label','lockStatusText'],
  VariantBoardBar: ['actionLabel','lockLabel','cityStatus'],
  CardArchive: ['typeLabels[key]','factionLabel(key)','value','activeFilterSummary'],
  L12DeckEditor: ['typeLabels[key]','factionLabel(key)','editorSaveState','detailContext','trial.nameZh','copy.card.nameZh','selectedMaster.nameZh','group.presentation.art?.displayName || entry.card.nameZh'],
  TournamentHubPage: ['notice','item[1]','group.title','status.label','sectionLabel'],
  TournamentSummaryList: ['group.title'],
  BattleHubPage: ['faction.name','pendingFactionName','option.label'],
  RankingsPage: ['row.favoriteMasterName || row.favoriteMasterId','filterSummary','headingScope','item.name','item','row.faction','row.masterName','faction.name','row.league'],
  DeckLibraryPage: ['seasonRequirement(entry).label','seasonRequirement(entry).reason'],
  DeckCover: ['resolvedMasterName','presentation.label'],
  DeckProfile: ['masterName'],
  DeckConstructionBrowser: ['byId.get(entry.cardId)?.nameZh || entry.cardId'],
  SavedDeckSelector: ['byId.get(id)?.nameZh || id'],
  PublicDeckDetailPage: ['masterName(selectedVersion.deck.masterId)','masterName(stat.masterId)','masterName(stat.opponentMasterId)','copy.card!.nameZh'],
  RulesCardSummary: ['cardName(id)','cardName(group.cardId)','cardName(rule.masterId)'],
  FriendHistoryPanel: ["match.masterName || '未知主宰'","match.opponentMasterName || '未知主宰'"],
  VariantRoster: ['masterNameOf(seat)'],
  NewsPage: ['entry.category','selectedArticle.category','item.name','pageCopy.title','pageCopy.all','pageCopy.search','pageCopy.empty','loadError || pageCopy.empty'],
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
  OfficialHomePage: ['homeNews[0]!.category','item.category','featuredProduct.category','newsHeading', 'productHeading', 'videoHeading'],
  ProfilePage: ['art.baseCardName || art.baseCardId','authSubmitLabel', 'statisticsRangeLabel'],
  BattleEventLog: ['row.result', 'item.value', 'row.side', 'row.effectText', 'detail.effectText', 'display(part.text)', 'row.attacker.name', 'row.defender.name'],
}
function visibleExpression(s: string, file: string) {
  if (file === 'DeckCover' && s === 'meta') return 'l12DeckCounts'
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
      // Limit duplicate heading suppression to plain sibling text. Keep custom
      // editorial subtitles, callbacks and conditional branches untouched.
      function headingPair(top: Node, heading: Node | undefined) {
        if (top.type !== 1 || top.tag !== 'small' || top.props.some(p => p.type !== 6 || p.name !== 'class')
            || heading?.type !== 1 || !/^h[12]$/.test(heading.tag)
            || top.children.length !== 1 || heading.children.length !== 1) return
        const a = top.children[0], b = heading.children[0]
        if (!a || !b) return
        let args = ''
        if (a.type === 2 && b.type === 2 && /^[A-Z .&0-9/-]+$/.test(a.content) && han.test(b.content)) {
          args = literal(a.content) + ',' + literal(b.content)
        } else if (a.type === 5 && b.type === 5 && a.content.type === 4 && b.content.type === 4) {
          const key = a.content.content.trim() + ',' + b.content.content.trim()
          if (file === 'NewsPage' && key === 'pageCopy.eyebrow,pageCopy.title') args = key
          if (file === 'OfficialHomePage' && ["composition.newsEyebrow || 'NEWS',newsHeading",
            'composition.productEyebrow,productHeading','videoEyebrow,videoHeading'].includes(key)) args = key
        }
        if (!args) return
        helpers.add('l12DistinctHeading')
        const offset = top.loc.start.offset + '<small'.length
        changes.push([offset, offset, ' v-if="l12DistinctHeading(' + args.replaceAll('"','&quot;') + ')"'])
      }
      function walk(node: Node, option = false) {
        if (node.type === 1) {
          if (node.tag === 'pre' || node.tag === 'code' || node.tag === 'textarea' ||
              node.props.some(p => p.name === 'pre' || p.name === 'translate' && p.type === 6 && p.value?.content === 'no')) return
          // An option with an implicit value must keep the original submitted value.
          const implicit = node.tag === 'option' && !node.props.some(p =>
            p.type === 6 ? p.name === 'value' : p.name === 'bind' && p.arg?.type === 4 && p.arg.content === 'value')
          for (const p of node.props) {
            if (p.type === 6 && textAttrs.has(p.name) && p.value && han.test(p.value.content)) {
              if (node.tagType !== 0 && !literalTextProps.has(node.tag + ':' + p.name)) continue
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
          node.children.forEach((child, index) => {
            if (child.type === 1 && child.tag === 'small') headingPair(child, node.children[index + 1])
            walk(child, implicit)
          })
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
        h === 'l12DistinctHeading' ? 'distinctHeading as l12DistinctHeading' :
        h === 'l12DeckCounts' ? 'deckCounts as l12DeckCounts' :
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
