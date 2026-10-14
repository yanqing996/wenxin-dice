using System;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Core;
using WenxinMirror.Save;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private sealed class FaceRng : IRng
        {
            public int Face,Calls;public FaceRng(int face){Face=face;}
            public double NextUnit(){Calls++;return (Face-.5)/20.0;}
            public int RollDie(int sides){Calls++;return Math.Min(sides,Face);}
        }
        private bool TryRunExpeditionResumeProbe(out string error)
        {
            error=null;var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"--resume-probe");if(index<0)return false;
            try
            {
                if(index+2>=args.Length || !AutomatedRun)throw new Exception("重启验收参数不足");
                string mode=args[index+1],path=System.IO.Path.GetFullPath(args[index+2]);
                _slots=new InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;
                if(mode=="write")
                {
                    CompleteQuestionnaireForTest();ExpeditionAct("accept");ExpeditionAct("qi");ExpeditionAct("info");ExpeditionAct("depart");_root.Rng=new FaceRng(1);ExpeditionAct("gather");
                    if(ExpeditionService.Stage(_root.State)!=2 || ExpeditionService.Int(_root.State,"rolled")!=1)throw new Exception("失败节点未生成");
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));System.IO.File.WriteAllText(path,_slots.Get(3));
                    Debug.Log("[跨进程存档] WRITE PASS：失败后保存为独立测试 JSON；退出当前 Player");
                }
                else if(mode=="read")
                {
                    var loaded=_saveSvc.Load(System.IO.File.ReadAllText(path),_root,_content,_memory);
                    if(loaded.Status!=ResultStatus.Succeeded || _root.State.Phase=="quiz" || ExpeditionService.Stage(_root.State)!=2 || ExpeditionService.Int(_root.State,"roll")!=1 || ExpeditionService.Int(_root.State,"prep")!=1)throw new Exception("新 Player 未恢复失败节点/问卷完成/准备");
                    var rng=new FaceRng(20);_root.Rng=rng;OpenExpedition();RefreshAll(null);if(rng.Calls!=0)throw new Exception("新进程显示时重掷骰子");
                    ExpeditionAct("detour");if(DailyActionService.ApLeft(_root.State)==0)OnEndDay();OnStartCombat();int guard=0;while(!_combat.Over && guard++<40)OnCombatAct("attack");if(!_combat.Over)throw new Exception("恢复后战斗不能结束");OnCombatFinish();ExpeditionAct("share");
                    if(ExpeditionService.Stage(_root.State)!=5 || DailyActionService.CultProgress(_root.State)!=12)throw new Exception("恢复后不能完成历练");
                    Debug.Log("[跨进程存档] READ PASS：新 Player 恢复失败节点、问卷跳过、继续补救/战斗/分药，无重掷与重复奖励");
                }
                else throw new Exception("未知重启验收模式");
            }
            catch(Exception ex){error="[跨进程存档] FAIL："+ex;}return true;
        }
        private void RoundTripExpedition()
        {
            int stage=ExpeditionService.Stage(_root.State);
            string last=ExpeditionService.Text(_root.State,"last");
            var save=_saveSvc.SaveToSlot(3,_root.State,_root.Log,_slots);
            if(save.Status!=ResultStatus.Succeeded)throw new Exception("历练保存失败："+save.Reason);
            var load=_saveSvc.LoadFromSlot(3,_root,_content,_memory,_slots);
            if(load.Status!=ResultStatus.Succeeded || ExpeditionService.Stage(_root.State)!=stage || ExpeditionService.Text(_root.State,"last")!=last)
                throw new Exception("历练跨阶段读档丢失进度："+load.Reason);
        }
        public string RunExpeditionAcceptance()
        {
            var oldRng=_root.Rng;var oldStore=_slots;int oldSlot=UseSlot;bool active=_hasActiveSlot;
            _slots=new InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;
            try
            {
                foreach(string style in new[]{"sword","qi"}) foreach(string prep in new[]{"info","medicine","none"}) foreach(int face in new[]{1,20})
                {
                    StartNewGame();CompleteQuestionnaireForTest();_root.Rng=new FaceRng(face);
                    ExpeditionAct("accept");OpenExpedition();string preparationLayout=CheckOptionsVisible();if(preparationLayout!=null)return preparationLayout;RoundTripExpedition();ExpeditionAct(style);
                    if(prep!="none")ExpeditionAct(prep);RoundTripExpedition();
                    ExpeditionAct("depart");OpenExpedition();
                    string visible=CheckOptionsVisible();if(visible!=null)return visible;
                    if(!_eventText.text.Contains("断剑崖"))return "缺少采药目标";
                    int calls=((FaceRng)_root.Rng).Calls;RefreshAll(null);RefreshAll(null);
                    if(((FaceRng)_root.Rng).Calls!=calls)return "历练刷新消耗随机源";
                    ExpeditionAct("gather");RoundTripExpedition();
                    int roll=ExpeditionService.Int(_root.State,"roll");ExpeditionAct("gather");
                    if(ExpeditionService.Int(_root.State,"roll")!=roll || ((FaceRng)_root.Rng).Calls!=calls+1)return "同一步重复掷骰";
                    if(face==1) { ExpeditionAct("detour");RoundTripExpedition(); }
                    if(ExpeditionService.Stage(_root.State)!=3)return "采药失败没有继续路径";
                    if(DailyActionService.ApLeft(_root.State)==0) OnEndDay();
                    ExpeditionAct("avoid");RoundTripExpedition();
                    int count=_root.State.World.Memory.EventMemories.Count;
                    ExpeditionAct(style=="sword"?"keep":"share");RoundTripExpedition();
                    if(ExpeditionService.Stage(_root.State)!=5 || _root.State.Player.Items.ContainsKey(ExpeditionService.Herb))return "历练复命未收束";
                    int cult=DailyActionService.CultProgress(_root.State);
                    ExpeditionAct("share");ExpeditionAct("keep");
                    if(DailyActionService.CultProgress(_root.State)!=cult || _root.State.World.Memory.EventMemories.Count!=count+1)return "历练奖励或记忆重复";
                    if(!_root.State.Npcs["sun7"].Memory.EventMemoryIds.Contains(_root.State.Player.Memory.EventMemoryIds[_root.State.Player.Memory.EventMemoryIds.Count-1]))return "NPC 未记住分药/留药";
                }
                StartNewGame();CompleteQuestionnaireForTest();ExpeditionAct("accept");ExpeditionAct("qi");ExpeditionAct("depart");
                _root.State.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);var blockedRng=new FaceRng(20);_root.Rng=blockedRng;
                ExpeditionAct("gather");if(blockedRng.Calls!=0 || ExpeditionService.Int(_root.State,"rolled")!=0)return "AP 受阻仍掷骰";
                foreach(string style in new[]{"sword","qi"}) foreach(string loc in new[]{"duanjianya","xiaozhen","qingxuan_hou"})
                {
                    StartNewGame();CompleteQuestionnaireForTest();ExpeditionAct("accept");ExpeditionAct(style);ExpeditionAct("medicine");ExpeditionAct("depart");_root.Rng=new FaceRng(20);ExpeditionAct("gather");
                    _root.State.Player.Location=loc;OnStartCombat();
                    if(_combat.Style!=style || _combat.PlayerHpMax!=(loc=="duanjianya"?32:28))return "功法/药包未接入战斗";
                    string skill=style=="sword"?CombatService.SkillFierce:CombatService.SkillGuard;
                    string forbidden=style=="sword"?CombatService.SkillGuard:CombatService.SkillSword;
                    if(CombatService.PlayerAct(_root.State,_combat,forbidden,_root.Rng)!=null)return "可使用未装配技能";
                    OnCombatAct(skill);int round=_combat.Round;
                    if(CombatService.PlayerAct(_root.State,_combat,skill,_root.Rng)!=null || _combat.Round!=round)return "重复技能消耗回合";
                    int guard=0;while(!_combat.Over && guard++<30)OnCombatAct("attack");
                    if(!_combat.Over)return "战斗不能结束";
                    var combat=_combat;OnCombatFinish();int resources=ResOf(_root.State,"lingGu");
                    if(CombatService.ApplyResult(_root.State,combat)!=null || ResOf(_root.State,"lingGu")!=resources)return "战斗奖励可重复领取";
                    if(loc=="duanjianya" && ExpeditionService.Stage(_root.State)!=4)return "历练战斗结束未返宗";
                }
                foreach(int face in new[]{1,20})foreach(int mood in new[]{0,100})
                {
                    StartNewGame();CompleteQuestionnaireForTest();DailyActionService.AddCultProgress(_root.State,40);
                    _root.State.Player.Mood=mood;_root.Rng=new FaceRng(face);OnCloseupBreakthrough();
                    if(_root.State.Player.Breakthrough==null)return "修为圆满未能突破";
                    OnAnswerFinalQuestion("accept");if(_ending==null || _root.State.Player.AcceptAns==null)return "突破结尾无法完成";
                    RoundTripExpedition();_mode=UiMode.Mainline;RefreshAll(null);
                    if(string.IsNullOrWhiteSpace(_eventText.text))return "读档结尾正文空白";
                    Debug.Log("[Demo结尾覆盖] mood="+mood+" d20="+face+" title="+_ending.Title);
                }
                StartNewGame();CompleteQuestionnaireForTest();DailyActionService.AddCultProgress(_root.State,40);_root.State.Player.Personality.Demon=_cfg.EndT2+1;_root.Rng=new FaceRng(20);OnCloseupBreakthrough();OnAnswerFinalQuestion("same");
                if(_ending.Title!="带瑕筑基")return "带瑕结尾未覆盖";
                int endMemoryCount=_root.State.World.Memory.EventMemories.Count;OnAnswerFinalQuestion("same");if(_root.State.World.Memory.EventMemories.Count!=endMemoryCount)return "结局重复落地";RoundTripExpedition();
                Debug.Log("[Demo结尾覆盖] 带瑕筑基与重复自答保护 PASS");
                Debug.Log("[历练验收] PASS：12 条准备/成功失败路线、阶段存读档、AP零副作用、NPC记忆、双功法三敌人、奖励防重复与结尾恢复");return null;
            }
            catch(Exception e){return "历练验收异常："+e;}
            finally{_root.Rng=oldRng;_slots=oldStore;UseSlot=oldSlot;_hasActiveSlot=active;StartNewGame();}
        }
    }
}

