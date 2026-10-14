using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        public string RunQualityAcceptance()
        {
            var oldRng=_root.Rng;
            bool oldPreferenceFailure=_preferenceWriteFailed;
            string oldWarning=_preferenceWarning;
            try
            {
                int preferenceCalls=0;
                if(AutomatedRun)
                {
                    WriteOptionalPreferences(()=>preferenceCalls++);
                    if(ReadOptionalPreference(()=>{preferenceCalls++;return 99;},17)!=17 || preferenceCalls!=0)
                        return "自动验收仍访问持久偏好";
                }
                if(PersistOptionalPreference(()=>{throw new InvalidOperationException("injected optional write failure");}))
                    return "设置写入失败仍报告成功";
                if(!_preferenceWriteFailed || _bgm==null || _settingsWindow==null)
                    return "设置故障没有降级或阻断 UI 初始化";
                _preferenceWriteFailed=oldPreferenceFailure;_preferenceWarning=oldWarning;

                StartNewGame();CompleteQuestionnaireForTest();var st=_root.State;var rng=new FaceRng(20);
                st.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);
                st.Player.Flags[RegionalActionService.Scout]=new FlagValue(true);
                if(CombatService.Start(st,"qingxuan_hou",rng)!=null || rng.Calls!=0 || !RegionalActionService.Scouted(st))
                    return "零行动迎战仍扣资源/情报/随机源";
                st.Player.Flags[DailyActionService.FlagAp]=new FlagValue(1);
                if(CombatService.Start(st,"qingxuan_outer",rng)!=null || rng.Calls!=0 || DailyActionService.ApLeft(st)!=1)
                    return "无敌地区开战改变状态";
                var fight=CombatService.Start(st,"qingxuan_hou",rng);
                if(fight==null || DailyActionService.ApLeft(st)!=0 || fight.EnemyAtk!=4) return "战斗成本或侦察未生效";
                fight.PlayerHp=fight.PlayerHpMax-7;fight.EnemyHp=0;fight.Over=true;fight.Outcome="win";
                CombatService.ApplyResult(st,fight);int loot=ResOf(st,"spiritStone");
                if(CombatService.Injury(st)!=7 || CombatService.ApplyResult(st,fight)!=null || ResOf(st,"spiritStone")!=loot)
                    return "伤势/掉落重复结算";
                RoundTripExpedition();st=_root.State;
                if(CombatService.Injury(st)!=7 || DailyActionService.ApLeft(st)!=0) return "战后伤势或成本读档丢失";
                st.Player.Flags[DailyActionService.FlagAp]=new FlagValue(1);
                var next=CombatService.Start(st,"duanjianya",rng);
                if(next.PlayerHp!=next.PlayerHpMax-7) return "重复开战恢复满血";
                DailyActionService.AfterTimeAdvance(st);
                if(CombatService.Injury(st)!=7 || DailyActionService.ApLeft(st)!=3) return "普通日期推进应刷新行动但保留伤势";
                st.Player.Flags[CombatService.InjuryFlag]=new FlagValue(7);
                DailyActionService.Do(st,DailyActionService.ActRest,_content,rng);
                if(CombatService.Injury(st)!=0 || DailyActionService.ApLeft(st)!=2) return "休息未按成本恢复伤势";

                var lethal=CombatService.Start(st,"qingxuan_hou",rng);lethal.PlayerHp=1;lethal.PlayerFirst=false;lethal.EnemyAtk=100;
                int enemyHp=lethal.EnemyHp;
                CombatService.PlayerAct(st,lethal,CombatService.SkillQi,rng);
                if(!lethal.Over || lethal.Outcome!="lose" || lethal.EnemyHp!=enemyHp || lethal.SkillsUsed.Count!=0)
                    return "先手致命后仍可回血或行动";

                foreach(string choice in new[]{"share","keep"})
                {
                    StartNewGame();CompleteQuestionnaireForTest();_root.Rng=rng;
                    ExpeditionAct("accept");ExpeditionAct("qi");ExpeditionAct("depart");ExpeditionAct("gather");ExpeditionAct("avoid");ExpeditionAct(choice);
                    _playerSvc.AdvanceTime(_root.State,7,_cfg,_content,_root.Rng); // 新模式护关需等孙七田渠完工并空闲
                    st=_root.State;st.Player.Mood=50;st.Player.Flags[CombatService.InjuryFlag]=new FlagValue(6);
                    int cult=DailyActionService.CultProgress(st),ap=DailyActionService.ApLeft(st);
                    ExpeditionAct("support");
                    if(choice=="share")
                    {
                        if(DailyActionService.CultProgress(st)!=cult+4 || st.Player.Mood!=54 || DailyActionService.ApLeft(st)!=ap-1 || CombatService.Injury(st)!=0)
                            return "孙七支持未产生实际后果";
                        OpenExpedition();string visible=CheckOptionsVisible();if(visible!=null)return visible;
                        RoundTripExpedition();st=_root.State;
                        int after=DailyActionService.CultProgress(st);double mood=st.Player.Mood;
                        ExpeditionAct("support");
                        if(ExpeditionService.Int(st,"support_used")!=1 || DailyActionService.CultProgress(st)!=after || st.Player.Mood!=mood)
                            return "孙七支持读档后可重复领取";
                    }
                    else if(DailyActionService.CultProgress(st)!=cult || st.Player.Mood!=50 || DailyActionService.ApLeft(st)!=ap)
                        return "未分药仍获得孙七支持";
                }
                double total=0;
                for(int face=1;face<=20;face++)
                {
                    _root.Reset();st=_root.State;st.Phase="event";st.Player.Ability.GenGu=10;st.Player.Location="duanjianya";
                    RegionalActionService.Do(st,"cliff_train",new FaceRng(face));total+=DailyActionService.CultProgress(st);
                }
                if(Math.Abs(total/20-5.3)>.001) return "炼体期望值未按实际 20 骰面验证";
                Debug.Log("[完善验收] PASS：偏好隔离/故障降级、战斗成本/伤势/致命顺序/读档、孙七支持一次、炼体期望 5.30");
                return MeasureCombatStyles();
            }
            catch(Exception ex){return "完善验收异常："+ex;}
            finally{_root.Rng=oldRng;_preferenceWriteFailed=oldPreferenceFailure;_preferenceWarning=oldWarning;StartNewGame();}
        }

        private string MeasureCombatStyles()
        {
            var rows=new List<string>{"enemy,style,policy,samples,wins,win_rate,mean_rounds,mean_hp_loss,seed_range"};
            foreach(var enemy in CombatService.Enemies)foreach(string style in new[]{"sword","qi"})foreach(bool strategy in new[]{false,true})
            {
                int wins=0,rounds=0,loss=0;
                for(int seed=1;seed<=200;seed++)
                {
                    var root=new GameRoot(null,_cfg,_content,new LcgRng(seed));root.Reset();var st=root.State;
                    st.Phase="event";st.Player.Ability.GenGu=10;st.Player.Ability.WuXing=10;st.Player.Ability.ShenShi=10;
                    st.Player.Flags[ExpeditionService.Prefix+"style"]=new FlagValue(style);
                    var c=CombatService.Start(st,enemy.Loc,root.Rng);
                    while(!c.Over && c.Round<60)
                    {
                        string act="attack";
                        if(strategy && style=="sword")
                        {
                            if(!c.SkillsUsed.Contains(CombatService.SkillSword))act=CombatService.SkillSword;
                            else if(c.EnemyHp>10 && !c.SkillsUsed.Contains(CombatService.SkillFierce))act=CombatService.SkillFierce;
                        }
                        else if(strategy && style=="qi")
                        {
                            if(c.PlayerHpMax-c.PlayerHp>=8 && !c.SkillsUsed.Contains(CombatService.SkillQi))act=CombatService.SkillQi;
                            else if(c.EnemyHp>10 && !c.SkillsUsed.Contains(CombatService.SkillGuard))act=CombatService.SkillGuard;
                        }
                        CombatService.PlayerAct(st,c,act,root.Rng);
                    }
                    if(!c.Over)return "流派样本 60 回合仍无法结束";
                    if(c.Outcome=="win")wins++;rounds+=c.Round;loss+=c.PlayerHpMax-Math.Max(0,c.PlayerHp);
                }
                string row=enemy.Id+","+style+","+(strategy?"skills":"attack")+",200,"+wins+","+(wins/200.0).ToString("F3",CultureInfo.InvariantCulture)+","+(rounds/200.0).ToString("F2",CultureInfo.InvariantCulture)+","+(loss/200.0).ToString("F2",CultureInfo.InvariantCulture)+",1-200";
                rows.Add(row);Debug.Log("[双流派基线] "+row);
            }
            string path=Path.Combine(Application.isEditor?Directory.GetCurrentDirectory():Path.GetDirectoryName(Application.dataPath),"Logs/combat-style-baseline.csv");
            Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllLines(path,rows);
            return null;
        }

        private IEnumerator MeasurePlayerPerformance()
        {
            yield return new WaitForSecondsRealtime(1f);
            float start=Time.realtimeSinceStartup;int count=0;double elapsed=0;float slowest=0;
            while(Time.realtimeSinceStartup-start<3f)
            {
                yield return null;float dt=Time.unscaledDeltaTime;count++;elapsed+=dt;slowest=Math.Max(slowest,dt);
            }
            Debug.Log("[Player性能基线] scene="+_mode+" resolution="+Screen.width+"x"+Screen.height
                +" frames="+count+" seconds="+elapsed.ToString("F2")+" avgFPS="+(count/Math.Max(.001,elapsed)).ToString("F1")
                +" maxFrameMs="+(slowest*1000).ToString("F1")+" managedMB="+(GC.GetTotalMemory(false)/1048576.0).ToString("F1")
                +" cpu="+SystemInfo.processorType+" gpu="+SystemInfo.graphicsDeviceName+" build="+Application.version);
        }

        private IEnumerator StartupSmokeRunner()
        {
            Application.runInBackground=true;
            yield return new WaitForSecondsRealtime(3f);
            bool ready=_root!=null && _root.State!=null && _settingsWindow!=null && _bgm!=null && _introPage!=null;
            Debug.Log("[普通启动复验] "+(ready?"PASS：真实偏好读取、UI/音乐/档位页完成初始化；未创建或覆盖玩家档位":"FAIL：初始化不完整"));
            Application.Quit(ready?0:1);
        }
    }
}
