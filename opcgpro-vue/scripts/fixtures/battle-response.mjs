export const projectResponse = ({many=false,target=false,hand=false}={})=>{
  const game=window.__l12State.game, [self,other]=game.players
  game.activePlayer=1
  const card=(id,name,i)=>({...self.field[1][i],instanceId:'reply-'+i,cardId:id,cardType:'tactic',name,hidden:true,identityKnown:true,imageUrl:undefined,subType:'反击',troops:0,baseTroops:0})
  const first=card('S01-0018','落穴陷阱',1)
  self.field[1][1]=first
  if(many)self.field[1][2]=card('S01-0019','伏击',2)
  const source=other.field[0][0]
  const make=(id,c)=>({stackItemId:id,sourceInstanceId:c.instanceId,sourceName:c.name,sourceCardId:c.cardId,controller:1,trigger:'enter',text:'从士气牌库追加一张士气。',targets:[],publicTargetLabels:[],negated:false})
  const stack=[make('effect-1',source)]
  if(many||target)stack.push(make('effect-2',other.field[1][1]))
  const text=stack.map(i=>'对手使用〈'+i.sourceName+'〉\n时点：登场时\n'+i.text+'\n是否响应？').join('\n\n')
  game.effectStack=stack
  const validChoices=target?['effect-1','effect-2','cancel']:['reply-1',...(many?['reply-2']:[]),...(hand?[self.hand[0].instanceId]:[]),'pass']
  const data=target?{responseId:first.instanceId,cancel:'取消发动'}:{choiceMode:'instant',responseTargetIds:'[]'}
  for(const item of stack)data[item.stackItemId]='对手使用〈'+item.sourceName+'〉\n'+item.text
  game.prompts=[{promptId:target?'counter-target':'counter',playerIndex:0,kind:target?'response-target':'response',text:target?'选择本次响应的效果对象':text,validChoices,minChoose:1,maxChoose:1,data,choiceLabels:{pass:'不响应',cancel:'取消发动'},createdRevision:1,controller:0,step:1,presentation:{title:'是否响应',situation:text,instruction:'请选择1张可响应的卡牌，或选择“不响应”。'}}]
  game.revision++
  return {source:source.instanceId,hand:self.hand[0].instanceId}
}
