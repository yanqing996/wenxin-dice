using System;
using System.Collections.Generic;
using UnityEngine;
using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        public string RunActionSceneAcceptance()
        {
            var rng=_root.Rng;
            try
            {
                var ids=new HashSet<string>();
                foreach(var e in _actionScenes)
                {
                    if(!ids.Add(e.Id)||string.IsNullOrEmpty(e.Text)||e.Options.Count==0)return "内容ID或正文无效";
                    foreach(var o in e.Options)
                    {
                        if(o.ActionPoints<0||o.Days<0)return "内容费用为负";
                        foreach(string next in new[]{o.NextOnSuccess,o.NextOnFail})
                            if(!string.IsNullOrEmpty(next)&&ActionSceneService.Find(_actionScenes,next)==null)return "悬空后续";
                    }
                }
                StartNewGame();CompleteQuestionnaireForTest();var s=_root.State;
                s.Player.Location="qingxuan_hou";
                if(ActionSceneService.Candidate(s,"explore",_cfg,_actionScenes)!=null)return "日期未到已开放";
                _playerSvc.AdvanceTime(s,3,_cfg,_content,_root.Rng);
                s.Player.Location="qingxuan_outer";
                if(ActionSceneService.Candidate(s,"explore",_cfg,_actionScenes)!=null)return "错误地点开放";
                s.Player.Location="qingxuan_hou";
                if(ActionSceneService.Candidate(s,"cultivate",_cfg,_actionScenes)!=null)return "无关行动触发";
                s.Player.Cultivation.Level=0;
                if(ActionSceneService.Candidate(s,"explore",_cfg,_actionScenes)!=null)return "境界层数前置失效";
                s.Player.Cultivation.Level=9;s.Player.Ability.GenGu=10;s.Player.Ability.ShenShi=0;
                var fixedRng=new LivingSequenceRng(1);_root.Rng=fixedRng;
                for(int i=0;i<4;i++)ActionSceneService.Candidate(s,"explore",_cfg,_actionScenes);
                if(fixedRng.Calls!=0||ActionSceneService.Pending(s))return "查询有副作用";
                OnDaily("explore");
                if(_mode!=UiMode.SceneQuiz||DailyActionService.ApLeft(s)!=2||ActionSceneService.Text(s,"active")!="as_houshan_rescue"
                    ||!ActionSceneService.Text(s,"origin").Contains("一无所获"))return "实际探索未接通或丢失失败结果";
                RoundTripExpedition();OnLoad();s=_root.State;
                if(_mode!=UiMode.SceneQuiz||_curSceneEv.Id!="as_houshan_rescue")return "活动场景未恢复";
                int date=LivingWorldService.Day(s,_cfg),calls=fixedRng.Calls,mem=s.World.Memory.EventMemories.Count;
                OnAdvanceTime(7);OnMoveTo("xiaozhen");OnDaily("cultivate");
                if(date!=LivingWorldService.Day(s,_cfg)||s.Player.Location!="qingxuan_hou"||fixedRng.Calls!=calls)return "未回答能绕过场景行动";
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);ChooseActionScene("as_rescue_carry");
                if(ActionSceneService.Text(s,"active")!="as_houshan_rescue"||s.World.Memory.EventMemories.Count!=mem||fixedRng.Calls!=calls)return "受阻消耗随机或记忆";
                s.Player.Items["humai_cao"]=0;ChooseActionScene("as_rescue_herb");
                if(ActionSceneService.Text(s,"active")!="as_houshan_rescue"||s.World.Memory.EventMemories.Count!=mem)return "无药受阻清场";
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(2);ChooseActionScene("as_rescue_carry");
                if(ActionSceneService.Text(s,"active")!="as_houshan_rescue_retry"||DailyActionService.ApLeft(s)!=1||fixedRng.Calls!=calls+1)return "失败补救或一次费用错误";
                RoundTripExpedition();OnLoad();s=_root.State;
                if(_curSceneEv.Id!="as_houshan_rescue_retry")return "失败后读档丢失补救";
                int progress=DailyActionService.CultProgress(s);ChooseActionScene("as_rescue_wait");
                if(LivingWorldService.Day(s,_cfg)!=date+1||DailyActionService.ApLeft(s)!=1||DailyActionService.CultProgress(s)!=progress)return "等待补救未付一天或额外赠收益";
                calls=fixedRng.Calls;mem=s.World.Memory.EventMemories.Count;string result=ActionSceneService.Text(s,"result");
                ChooseActionScene("as_rescue_wait");RefreshEventArea();RefreshEventArea();
                if(fixedRng.Calls!=calls||s.World.Memory.EventMemories.Count!=mem||ActionSceneService.Text(s,"result")!=result)return "结算可重复";
                RoundTripExpedition();OnLoad();s=_root.State;
                if(ActionSceneService.Text(s,"result")!=result||ActionSceneService.Text(s,"active")!="")return "结算快照读档丢失";
                string layout=CheckOptionsVisible();if(layout!=null)return layout;
                ActionSceneService.Continue(s);RefreshAll(null);
                if(ActionSceneService.Candidate(s,"explore",_cfg,_actionScenes)!=null||!ActionSceneService.Ending(s).Contains("巡山"))return "完成后重遇或尾声丢失";
                foreach(string option in new[]{"as_rescue_carry","as_rescue_herb","as_rescue_leave"})
                {
                    StartNewGame();CompleteQuestionnaireForTest();s=_root.State;
                    _playerSvc.AdvanceTime(s,3,_cfg,_content,_root.Rng);s.Player.Location="qingxuan_hou";
                    fixedRng=new LivingSequenceRng(20);_root.Rng=fixedRng;OnDaily("explore");
                    s.Player.Items["humai_cao"]=1;calls=fixedRng.Calls;ChooseActionScene(option);
                    if(ActionSceneService.Text(s,"active")!=""||!ActionSceneService.Pending(s))return "成功结算没有快照";
                    if(option=="as_rescue_carry"&&(DailyActionService.ApLeft(s)!=1||fixedRng.Calls!=calls+1))return "成功背负费用错误";
                    if(option=="as_rescue_herb"&&(s.Player.Items["humai_cao"]!=0||fixedRng.Calls!=calls||DailyActionService.ApLeft(s)!=2))return "药材交付错误";
                    if(option=="as_rescue_leave"&&(DailyActionService.ApLeft(s)!=2||fixedRng.Calls!=calls||ActionSceneService.Ending(s).Contains("你稳住脚步")))return "离开虚构救援";
                }
                StartNewGame();CompleteQuestionnaireForTest();s=_root.State;s.Player.Flags.Remove(LivingWorldService.Prefix+"enabled");
                s.Player.Location="qingxuan_hou";
                if(ActionSceneService.Contact(s,"explore","",_cfg,_actionScenes))return "旧模式强制加入剧情";
                Debug.Log("[行动内问心验收] PASS：日期/境界/地点/行动、探索失败也接触、原结果保留、费用/药材、受阻保留、救援失败补救、活动与结算读档、防重掷/重复、真实尾声、旧模式");
                return null;
            }
            catch(Exception ex){return ex.ToString();}
            finally{_root.Rng=rng;StartNewGame();}
        }
    }
}
