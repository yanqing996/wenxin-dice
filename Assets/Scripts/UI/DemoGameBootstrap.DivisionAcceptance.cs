using System;
using UnityEngine;
using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private void PrepareDivision(bool detour,int existing)
        {
            StartNewGame();CompleteQuestionnaireForTest();_root.State.Player.Items[ExpeditionService.Herb]=existing;
            _root.Rng=new LivingSequenceRng(detour?1:20);
            ExpeditionAct("accept");ExpeditionAct("qi");ExpeditionAct("depart");ExpeditionAct("gather");
            if(detour)ExpeditionAct("detour");
            if(DailyActionService.ApLeft(_root.State)==0)OnEndDay();
            ExpeditionAct("avoid");ReturnForDivision();
        }
        public string RunDivisionAcceptance()
        {
            var rng=_root.Rng;
            var store=_slots;int slot=UseSlot;bool active=_hasActiveSlot;
            _slots=new WenxinMirror.Save.InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;
            try
            {
                foreach(bool detour in new[]{false,true})foreach(string choice in new[]{"share","keep","store"})
                {
                    PrepareDivision(detour,3);var s=_root.State;int harvest=detour?1:2;
                    if(s.Player.Items[ExpeditionService.Herb]!=3+harvest||ExpeditionService.Harvest(s)!=harvest)return "采药覆盖原库存";
                    if(_mode!=UiMode.SceneQuiz||_curSceneEv.Id!="as_expedition_division"||s.Player.Location!="qingxuan_outer")return "返宗未进入分利";
                    int ap=DailyActionService.ApLeft(s),date=LivingWorldService.Day(s,_cfg),calls=((LivingSequenceRng)_root.Rng).Calls;
                    RoundTripExpedition();OnLoad();s=_root.State;
                    if(_curSceneEv.Id!="as_expedition_division")return "未答分利读档丢失";
                    int progress=DailyActionService.CultProgress(s),mem=s.World.Memory.EventMemories.Count;
                    ChooseActionScene("as_division_"+choice);
                    int delivered=choice=="share"?1:0,used=choice=="store"?0:harvest-delivered;
                    int left=s.Player.Items.TryGetValue(ExpeditionService.Herb,out var amount)?amount:0;
                    if(left!=(choice=="store"?3+harvest:3)||ExpeditionService.Int(s,"delivered")!=delivered||ExpeditionService.Int(s,"self_used")!=used
                        ||DailyActionService.CultProgress(s)!=progress+used*8)return "分药账目或药力收益错误";
                    if(date!=LivingWorldService.Day(s,_cfg)||ap!=DailyActionService.ApLeft(s)||calls!=((LivingSequenceRng)_root.Rng).Calls)return "分利误扣时间行动或掷骰";
                    if(s.World.Memory.EventMemories.Count!=mem+1||!s.Npcs["sun7"].Memory.EventMemoryIds.Contains(s.Player.Memory.EventMemoryIds[s.Player.Memory.EventMemoryIds.Count-1]))return "真实共有记忆遗漏";
                    int recorded=s.World.Memory.EventMemories.Count;string last=ActionSceneService.Text(s,"result");
                    ChooseActionScene("as_division_"+choice);RefreshAll(null);
                    if(s.World.Memory.EventMemories.Count!=recorded||DailyActionService.CultProgress(s)!=progress+used*8||calls!=((LivingSequenceRng)_root.Rng).Calls)return "重复结算分利";
                    RoundTripExpedition();OnLoad();s=_root.State;
                    if(ActionSceneService.Text(s,"result")!=last||ExpeditionService.Stage(s)!=5||ExpeditionService.Int(s,"delivered")!=delivered)return "结算或交付账读档错误";
                    ActionSceneService.Continue(s);s.Player.Location=SceneNpcLocation("sun7");OpenLivingWorld("sun");
                    if(choice=="share"&&!_eventText.text.Contains("一株"))return "孙七回访没有实际交付回应";
                    string layout=CheckOptionsVisible();if(layout!=null)return layout;
                }
                PrepareDivision(false,0);var state=_root.State;ChooseActionScene("as_division_share");ActionSceneService.Continue(state);
                int supportAp=DailyActionService.ApLeft(state),supportProgress=DailyActionService.CultProgress(state);
                ExpeditionAct("support");
                if(ExpeditionService.Int(state,"support_used")!=0||DailyActionService.ApLeft(state)!=supportAp||DailyActionService.CultProgress(state)!=supportProgress)return "修渠期间同时护关";
                _playerSvc.AdvanceTime(state,7,_cfg,_content,_root.Rng);ExpeditionAct("support");
                if(ExpeditionService.Int(state,"support_used")!=1||DailyActionService.ApLeft(state)!=supportAp-1||DailyActionService.CultProgress(state)!=supportProgress+4)return "完工后护关没有兑现";
                PrepareDivision(false,0);state=_root.State;
                state.Player.Items[ExpeditionService.Herb]=0;int remembered=state.World.Memory.EventMemories.Count;
                ChooseActionScene("as_division_share");
                if(ActionSceneService.Text(state,"active")!="as_expedition_division"||ExpeditionService.Stage(state)!=4||state.World.Memory.EventMemories.Count!=remembered)return "药材不足仍结算";
                ChooseActionScene("as_division_store");
                if(ExpeditionService.Stage(state)!=5||DailyActionService.CultProgress(state)!=0)return "失去材料后没有诚实出口";
                // 分利尾声不能覆盖前一条已完成经历。
                state.Player.Flags["action_scene_v1_ending_as_houshan_rescue"]=new FlagValue("曾背阿禾下山。");
                if(!ActionSceneService.Ending(state).Contains("阿禾")||!ActionSceneService.Ending(state).Contains("孙七"))return "多条真实经历被后来的结尾覆盖";
                Debug.Log("[分利剧情验收] PASS：一株/两株×赠药/自用/留存、原库存、真实交付台账、药力收益、无额外骰/时间、受阻出口、活动/结算读档、防重复、孙七回访、多条尾声");return null;
            }
            catch(Exception ex){return ex.ToString();}
            finally{_slots=store;UseSlot=slot;_hasActiveSlot=active;_root.Rng=rng;StartNewGame();}
        }
    }
}
