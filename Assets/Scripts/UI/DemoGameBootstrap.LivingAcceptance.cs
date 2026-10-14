using System;
using UnityEngine;
using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private void LivingActAtNpcForTest(string action)
        {
            _root.State.Player.Location=SceneNpcLocation(LivingNpc(action.Split('_')[0]));
            LivingAct(action);
        }

        public string RunLivingEditorSuite()
        {
            var store=_slots;bool active=_hasActiveSlot;bool session=_acceptanceSession;int slot=UseSlot;
            _slots=new InMemorySlotStore();_hasActiveSlot=true;_acceptanceSession=true;UseSlot=3;
            try
            {
                string failure=RunLivingCostAcceptance();if(failure!=null)return "NW02: "+failure;
                failure=RunLivingWorldAcceptance();if(failure!=null)return "NW03-07: "+failure;
                failure=RunActionSceneAcceptance();if(failure!=null)return "行动内问心: "+failure;
                failure=RunDivisionAcceptance();if(failure!=null)return "分利剧情: "+failure;
                failure=RunMarketRelicAcceptance();if(failure!=null)return "坊市与遗物: "+failure;
                failure=RunCostAuditAcceptance();if(failure!=null)return "成本盘点: "+failure;
                failure=RunReleaseFixAcceptance();if(failure!=null)return "试玩收尾: "+failure;
                failure=RunAcceptance();if(failure!=null)return "原完整回归: "+failure;
                failure=RunAcceptanceV08();if(failure!=null)return "V08: "+failure;
                failure=RunAcceptanceV09();if(failure!=null)return "V09: "+failure;
                failure=RunAcceptanceV095();if(failure!=null)return "V095: "+failure;
                failure=RunAcceptanceV100();if(failure!=null)return "V100: "+failure;
                failure=RunAcceptanceV110();if(failure!=null)return "V110: "+failure;
                failure=RunAcceptanceV120();if(failure!=null)return "V120: "+failure;
                Debug.Log("[活世界完整回归] PASS：NW02/NW03-07、原完整验收与V08/V09/V095/V100/V110/V120；隔离真实存档与退出");
                return null;
            }
            finally{_slots=store;_hasActiveSlot=active;_acceptanceSession=session;UseSlot=slot;StartNewGame();}
        }
        private sealed class LivingSequenceRng : IRng
        {
            readonly int[] _faces;public int Calls;
            public LivingSequenceRng(params int[] faces){_faces=faces;}
            public double NextUnit(){return .5;}
            public int RollDie(int sides){return Math.Min(sides,_faces[(Calls++)%_faces.Length]);}
        }
        public string RunLivingWorldAcceptance()
        {
            var store=_slots;int slot=UseSlot;bool active=_hasActiveSlot;var rng=_root.Rng;
            _slots=new InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;
            try
            {
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();var s=_root.State;
                if(!LivingWorldService.Enabled(s))return "新开档未启用章节";
                var ruleRng=new LivingSequenceRng(4,16);
                if(DiceSystem.RollD20(ruleRng,true,false).Selected!=16||ruleRng.Calls!=2)return "优势底层错误";
                ruleRng=new LivingSequenceRng(4,16);
                if(DiceSystem.RollD20(ruleRng,false,true).Selected!=4||ruleRng.Calls!=2)return "劣势底层错误";
                ruleRng=new LivingSequenceRng(4,16);
                if(DiceSystem.RollD20(ruleRng,true,true).Selected!=4||ruleRng.Calls!=1)return "正反抵消错误";
                ruleRng=new LivingSequenceRng(4,16);
                if(new DiceSystem().RollCheck(ruleRng,"2d20")!=20)return "旧NdM求和被改成取高";
                var newCheckEvent=new WenxinMirror.Data.EventDefinition {Id="test_ability",Title="能力检定",Options=new System.Collections.Generic.List<WenxinMirror.Data.EventOption>()};
                var newCheckOption=new WenxinMirror.Data.EventOption {Id="test_ability_option",Text="辨药",Check=new WenxinMirror.Data.CheckDef {Dice="d20",Dc=13,Ability="genGu",AbilityCheck=true,Advantage=true}};
                s.Player.Ability.GenGu=10;ruleRng=new LivingSequenceRng(4,16);
                var newCheck=_eventSys.RunEventOption(s,newCheckEvent,newCheckOption,_cfg,_content,ruleRng);
                if(newCheck.Check.Total!=18||newCheck.Check.Roll!=16||newCheck.Status!=ResultStatus.Succeeded)return "新事件能力字段未参与加值";
                newCheckEvent.Check=newCheckOption.Check;newCheckOption.Check=new WenxinMirror.Data.CheckDef{Inherit=true};
                ruleRng=new LivingSequenceRng(4,16);
                if(_eventSys.RunEventOption(s,newCheckEvent,newCheckOption,_cfg,_content,ruleRng).Check.Total!=18)return "事件级能力/优势继承丢失";
                newCheckOption.ConditionStatic=false;ruleRng=new LivingSequenceRng(4,16);
                if(_eventSys.RunEventOption(s,newCheckEvent,newCheckOption,_cfg,_content,ruleRng).Status!=ResultStatus.Blocked||ruleRng.Calls!=0)return "Blocked仍掷骰";
                OpenLivingWorld();Canvas.ForceUpdateCanvases();
                if(!_eventText.text.Contains("普通饭食")||CheckOptionsVisible()!=null)return "世界说明/入口布局不正确";
                OpenLivingWorld("sun");if(CheckOptionsVisible()!=null)return "孙七交互布局不正确";
                int ap=DailyActionService.ApLeft(s),mem=s.World.Memory.EventMemories.Count;
                LivingActAtNpcForTest("sun_chat");LivingActAtNpcForTest("sun_chat");
                if(DailyActionService.ApLeft(s)!=ap||s.World.Memory.EventMemories.Count!=mem)return "免费交谈可以刷收益或扣行动";
                ShowStoryForPreview("e1_lingtian");OnChooseMainline("e1_lingtian","e1_a");
                if(LivingWorldService.Int(s,"sun_done")!=1||LivingWorldService.Int(s,"sun_help")!=1)
                    return "帮助后田渠未提前完成";
                if(s.Npcs["sun7"].CurrentAction.Status!=ActionStatus.Idle)return "孙七完成项目后仍在重复劳动";
                RoundTripExpedition();s=_root.State;
                if(LivingWorldService.Int(s,"sun_done")!=1||LivingWorldService.Int(s,"sun_seen")!=2)
                    return "完成状态与玩家知情没有分别保存";
                LivingActAtNpcForTest("sun_chat");ExpeditionAct("accept");ExpeditionAct("qi");
                s.Player.Ability.GenGu=10;LivingActAtNpcForTest("sun_support");
                if(!LivingWorldService.Advantage(s,_cfg)||s.Npcs["sun7"].CurrentAction.Type!="secure_rope")return "协助未占用真实NPC排期";
                if(Math.Abs(ExpeditionService.Chance(s,_cfg)-75)>1e-6)return "优势概率不正确";
                ExpeditionAct("depart");var fixedDice=new LivingSequenceRng(4,16);_root.Rng=fixedDice;
                ExpeditionAct("gather");
                if(fixedDice.Calls!=2||ExpeditionService.Int(s,"roll")!=16||ExpeditionService.Int(s,"roll_first")!=4
                    ||ExpeditionService.Int(s,"success")!=1||LivingWorldService.Int(s,"support_used")!=1)
                    return "优势没有两骰取高或重复使用支持";
                int calls=fixedDice.Calls;RefreshAll(null);ExpeditionAct("gather");
                if(fixedDice.Calls!=calls)return "刷新/重复采药重掷";
                RoundTripExpedition();s=_root.State;if(ExpeditionService.Int(s,"roll")!=16)return "读档没有保留优势快照";

                StartNewGame();CompleteQuestionnaireForTest();s=_root.State;_root.Rng=rng;
                LivingActAtNpcForTest("li_help");int afterHelp=DailyActionService.ApLeft(s);LivingActAtNpcForTest("li_help");
                if(DailyActionService.ApLeft(s)!=afterHelp)return "李青查证重复收费";
                OnAdvanceTime(7);
                if(LivingWorldService.Int(s,"sun_done")!=1||LivingWorldService.Int(s,"sun_help")!=0
                    ||LivingWorldService.Int(s,"sun_seen")!=0
                    ||!LivingWorldService.Reply(s,"sun7",_content).Contains("邻田"))return "未帮助时世界没有替代进展";
                ShowStoryForPreview("e1_lingtian");var passedDate=s.World.Time;
                var expired=_playerSvc.ChooseOption(s,"e1_lingtian","e1_a",_cfg,_content,_root.Rng);
                if(expired.Status!=ResultStatus.Blocked||!s.World.Time.Equals(passedDate))return "已经修好的田渠仍收费三天";
                LivingActAtNpcForTest("li_chat");LivingActAtNpcForTest("li_advice");
                if(LivingWorldService.Int(s,"li_advice")!=1)return "李青识药成长没有实际回流";
                LivingActAtNpcForTest("zhou_class");int progress=DailyActionService.CultProgress(s);LivingActAtNpcForTest("zhou_class");
                if(progress!=4||DailyActionService.CultProgress(s)!=progress)return "公开讲义可重复领取准备";
                int levelBefore=s.Npcs["liqing"].Cultivation.Level,apBefore=DailyActionService.ApLeft(s);
                var lecture=_npcEventSvc.RunNpcEvent(s,"liqing","ne_liqing_qingjiao","ne_a",_cfg,_content);
                if(lecture.Status!=ResultStatus.Succeeded||DailyActionService.ApLeft(s)!=apBefore-1||s.Npcs["liqing"].Cultivation.Level!=levelBefore)
                    return "半日讲解的行动成本或方法进展错误";
                int remembered=s.World.Memory.EventMemories.Count;
                if(_npcEventSvc.RunNpcEvent(s,"liqing","ne_liqing_qingjiao","ne_a",_cfg,_content).Status!=ResultStatus.Blocked
                    ||s.World.Memory.EventMemories.Count!=remembered)return "一次讲解可以反复刷进展";
                RoundTripExpedition();s=_root.State;
                if(LivingWorldService.Int(s,"li_advice")!=1)return "识药经验读档丢失";
                int level=s.Npcs["liqing"].Cultivation.Level;
                LivingWorldService.Practice(s,"liqing",7,_content.LivingWorld);
                if(s.Npcs["liqing"].Cultivation.Level!=level)return "NPC七日仍直接升层";
                LivingWorldService.Practice(s,"liqing",_content.LivingWorld.PracticeNeed,_content.LivingWorld);
                if(!s.Npcs["liqing"].Cultivation.Realm.Contains(s.Npcs["liqing"].Cultivation.Level.ToString()))return "NPC层数和显示不同步";
                string ending=LivingWorldService.Ending(s,_content);
                if(!ending.Contains("李青")||ending.Contains("多亏你一起干"))return "尾声虚构帮助经历";
                s.Player.Flags.Remove(LivingWorldService.Prefix+"enabled");
                if(LivingWorldService.Enabled(s)||LivingWorldService.Ending(s,_content)!="")return "旧档被强制添加新经历";
                Debug.Log("[活世界体验验收] PASS：说明/免费交谈/帮助与不帮助/排期/知情存档/两骰取高/防重掷/识药与讲义/成长显示/真实尾声/旧模式");return null;
            }
            catch(Exception e){return "活世界体验验收异常："+e;}
            finally{_slots=store;UseSlot=slot;_hasActiveSlot=active;_root.Rng=rng;StartNewGame();}
        }
        public string RunLivingCostAcceptance()
        {
            var store = _slots; int slot = UseSlot; bool active = _hasActiveSlot; var rng = _root.Rng;
            _slots = new InMemorySlotStore(); UseSlot = 3; _hasActiveSlot = true;
            try
            {
                StartNewGame(); CompleteQuestionnaireForTest();
                ShowStoryForPreview("e1_lingtian"); var s = _root.State;
                s.World.Time = new GameTime(1, 1, 3);
                s.Player.Flags[DailyActionService.FlagAp] = new FlagValue(2);
                s.Player.Resources["lingGu"] = 0;
                int step = s.Step;
                OnChooseMainline("e1_lingtian", "e1_a");
                if (!s.World.Time.Equals(new GameTime(1,1,6)) || DailyActionService.ApLeft(s)!=2 || s.Step!=step+1)
                    return "帮田三天未正确占用日期/AP或推进剧情";
                if(s.Player.Resources["lingGu"]!=0) return "宗门包伙食却扣了灵谷";
                int memories=s.World.Memory.EventMemories.Count;
                OnChooseMainline("e1_lingtian", "e1_a");
                if(!s.World.Time.Equals(new GameTime(1,1,6)) || s.World.Memory.EventMemories.Count!=memories)
                    return "同一帮田重复结算";
                RoundTripExpedition(); s=_root.State;
                if(!s.World.Time.Equals(new GameTime(1,1,6)) || DailyActionService.ApLeft(s)!=2)
                    return "连续劳作读档不一致";

                StartNewGame();CompleteQuestionnaireForTest();ShowStoryForPreview("e1_lingtian");s=_root.State;
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);
                var before=s.World.Time; step=s.Step; memories=s.World.Memory.EventMemories.Count;
                OnChooseMainline("e1_lingtian","e1_a");
                if(!s.World.Time.Equals(before) || s.Step!=step || s.World.Memory.EventMemories.Count!=memories)
                    return "AP不足仍占用日期或留下帮助记忆";
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(1);
                s.World.Time=new GameTime(1,12,29);
                OnChooseMainline("e1_lingtian","e1_a");
                if(!s.World.Time.Equals(new GameTime(2,1,2)))return "跨年三天不准确";

                StartNewGame();CompleteQuestionnaireForTest();ShowStoryForPreview("e1_lingtian");s=_root.State;
                s.Player.Resources["lingGu"]=2;int npcGrain=s.Npcs["sun7"].Resources.LingGu;
                OnChooseMainline("e1_lingtian","e1_b");
                if(s.Player.Resources["lingGu"]!=0 || s.Npcs["sun7"].Resources.LingGu!=npcGrain+2)
                    return "赠粮没有真实转给孙七";

                foreach(string option in new[]{"e2_a","e2_b","e2_c","e2_d"})
                {
                    StartNewGame();CompleteQuestionnaireForTest();ShowStoryForPreview("e2_cuigucao");s=_root.State;
                    s.Player.Items["cuigu_cao"]=2;int stones=s.Player.Resources["spiritStone"];
                    OnChooseMainline("e2_cuigucao",option);
                    if(s.Player.Items["cuigu_cao"]!=2)return "新采得药草没有按去向交付/消耗，或误扣已有库存："+option;
                    if(option=="e2_c" && DailyActionService.CultProgress(s)!=4)return "自用草药没有准备效果";
                    if(option=="e2_d" && s.Player.Resources["spiritStone"]!=stones+4)return "售药金额与文案不符";
                    RoundTripExpedition();
                    if(_root.State.Player.Items["cuigu_cao"]!=2)return "药草去向读档不一致";
                }
                StartNewGame();CompleteQuestionnaireForTest();ShowStoryForPreview("e9_danfang");s=_root.State;
                before=s.World.Time;int grain=s.Player.Resources["lingGu"];
                OnChooseMainline("e9_danfang","e9_a");
                if(!s.World.Time.Equals(new WorldTimeSystem().AddDays(before,7,_cfg)) || s.Player.Resources["lingGu"]!=grain+2
                    || s.Player.Cultivation.Level!=9 || DailyActionService.CultProgress(s)!=4)
                    return "丹房七日完工/结薪/准备值不正确";
                s.Player.Flags[CombatService.InjuryFlag]=new FlagValue(6);
                // Compare the actual service injury key, without assuming advancing time heals it.
                int injury=CombatService.Injury(s);OnAdvanceTime(1);
                if(CombatService.Injury(s)!=injury)return "普通等待仍自动治疗伤势";
                Debug.Log("[活世界成本验收] PASS：三天/AP/零灵谷/Blocked/跨年/赠粮/四种药材去向/七日工资/存档/重复提交");
                return null;
            }
            catch(Exception e){return "活世界成本验收异常："+e;}
            finally{_slots=store;UseSlot=slot;_hasActiveSlot=active;_root.Rng=rng;StartNewGame();}
        }
    }
}
