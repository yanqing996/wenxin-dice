using UnityEngine;
using WenxinMirror.Systems;
using WenxinMirror.State;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _expeditionNotice;
        private void OpenExpedition() { _expeditionNotice=null; if(_root.State.Phase=="quiz")return; _mode=UiMode.Expedition;RefreshAll(null); }
        private void ExpeditionAct(string act)
        {
            if(ActionSceneService.Pending(_root.State)){RefreshEventArea();return;}
            if(act=="gather"&&ExpeditionService.Stage(_root.State)==2&&ExpeditionService.Int(_root.State,"rolled")==0
                &&!_storyDiceExecuting&&(!AutomatedRun||_storyDiceProbe))
            {
                OpenStoryDice("雾中寻药","沿岩隙采下护脉草 · 1行动",new WenxinMirror.Data.CheckDef{Dice="d20",Dc=ExpeditionService.Dc(_root.State),
                    Modifier=ExpeditionService.Modifier(_root.State),Label="稳手采药",Advantage=LivingWorldService.Advantage(_root.State,_cfg),
                    Preparation="问路降低门槛；识药与能力提供修正。同门帮助生效时双骰取高。"},()=>ExpeditionAct(act));return;
            }
            string msg=ExpeditionService.Act(_root.State,act,_root.Rng,_memory,_relationship,_cfg);
            if(act=="gather")
            {
                bool rolled=ExpeditionService.Int(_root.State,"rolled")==1;
                int first=ExpeditionService.Int(_root.State,"roll_first"),second=ExpeditionService.Int(_root.State,"roll_second");
                bool advantage=ExpeditionService.Int(_root.State,"advantage")==1;
                _lastStoryRoll=new ActionResult{Status=rolled?(ExpeditionService.Int(_root.State,"success")==1?WenxinMirror.Core.ResultStatus.Succeeded:WenxinMirror.Core.ResultStatus.Failed):WenxinMirror.Core.ResultStatus.Blocked,Reason=msg,
                    Check=rolled?new CheckResult{Dice="d20",Roll=ExpeditionService.Int(_root.State,"roll"),DiceFaces=advantage?new[]{first,second}:new[]{first},
                        Modifier=ExpeditionService.Int(_root.State,"modifier"),Total=ExpeditionService.Int(_root.State,"roll")+ExpeditionService.Int(_root.State,"modifier"),
                        Dc=ExpeditionService.Int(_root.State,"dc"),Ok=ExpeditionService.Int(_root.State,"success")==1,RollMode=advantage?"优势 · 取高":"普通"}:null};
            }
            _expeditionNotice=msg;_root.Log.Add("【断剑崖历练】"+msg);RefreshAll(null);
            if(_hasActiveSlot) PersistQuestionnaire();
        }
        private void RenderExpedition(GameState st)
        {
            int stage=ExpeditionService.Stage(st);
            _stageText.text="历练 · 断剑崖护脉草　"+Mathf.Min(stage,5)+" / 5";
            _eventTitle.text=stage==5?"一味草药，两种牵挂":"雾中寻药";_eventTitle.color=Gold;
            _reactionLine.text="";_diceLine.text="";_feedbackLine.text="";
            string[] stages={"受托","备行","寻药","归途","分药","复盘"};
            for(int i=0;i<stages.Length;i++)
            {
                var badge=MusicText(_optionHost,"ExpeditionStage_"+i,(i<=stage?"● ":"○ ")+stages[i],19,48+i*174,98,166,32);
                badge.color=i==stage?ThemeJade:ThemeMuted;
            }
            string last=_expeditionNotice ?? ExpeditionService.Text(st,"last");
            _eventText.text=ExpeditionService.Goal(st)+"\n\n"+(last==""?"孙七听说你将要闭关，托你去断剑崖寻一味护脉草。这一次，不必每件事都赌骰子。":last);
            SetBody(150,240,25);float y=412;
            void Choice(string title,string action) => MakeOptionButton(title,ref y,()=>ExpeditionAct(action));
            if(stage==0)Choice("接下历练 · 了解目标","accept");
            else if(stage==1)
            {
                string style=ExpeditionService.Text(st,"style");
                Choice((style=="sword"?"✓ ":"")+"剑修 · 剑气爆发 / 蓄势进攻","sword");
                Choice((style=="qi"?"✓ ":"")+"御气 · 调息回复 / 凝罡守御","qi");
                if(ExpeditionService.Int(st,"prep")==0)
                {Choice("问路 · 1 行动，采药 DC −3","info");Choice("备药 · 1 行动，失手损失降低 / 战斗气血 +4","medicine");}
                Choice("出发 · 不耗行动，准备可以省略","depart");
            }
            else if(stage==2)
            {
                if(ExpeditionService.Int(st,"rolled")==0)
                    Choice("采药 · 1行动，"+(LivingWorldService.Advantage(st,_cfg)?"优势取高":"d20")+" +"+ExpeditionService.Modifier(st)+" ≥ "+ExpeditionService.Dc(st)+"（成功率 "+ExpeditionService.Chance(st,_cfg).ToString("0.##")+"%）","gather");
                else Choice("绕行缓坡 · 1 行动，保证采到一株","detour");
            }
            else if(stage==3)
            {MakeOptionButton("迎战饿狼 · 1 行动，使用所选功法",ref y,OnStartCombat);Choice("避开狼群 · 1 行动，无战斗损失","avoid");}
            else if(stage==4)
            {
                if(LivingWorldService.Enabled(st))MakeOptionButton("回宗交药 · 查看本次收获与分配",ref y,ReturnForDivision);
                else{Choice("分药给同门 · 修为 +12、心境 +6、人情与灵谷","share");Choice("留下自用 · 修为 +16、心境 +2","keep");}
            }
            else
            {
                _eventText.text+="\n"+ExpeditionNpcReply(st)+"\n突破准备：修为 "+DailyActionService.CultProgress(st)+" / 40；心境越稳，突破评分越高。";
                if(ExpeditionService.Int(st,"shared")==1 && ExpeditionService.Int(st,"support_used")==0)
                    Choice("请孙七护关 · 1 行动，修为 +4 / 心境 +4 / 恢复伤势","support");
                MakeOptionButton("回到修行 · 积累修为 / 查看丹药",ref y,()=>{_dailyTab=0;_mode=UiMode.Free;RefreshAll(null);});
                MakeOptionButton("闭关前查看准备",ref y,OpenBreakthroughPreparation);
            }
            y=812; MakeOptionButton("返回日常 · 行动不足时可结束一日",ref y,()=>{_mode=UiMode.Free;RefreshAll(null);});
        }
        private string ExpeditionNpcReply(GameState st)
        {
            if(ExpeditionService.Stage(st)!=5)return "";
            if(ExpeditionService.DivisionReply(st)!="")return ExpeditionService.DivisionReply(st);
            if(LivingWorldService.Enabled(st))
            {
                if(ExpeditionService.Text(st,"disposition")=="store")return "孙七：『药还在你那里，我去药圃再问问。以后取用前，先记清去向。』";
                if(ExpeditionService.Int(st,"shared")==1)return ExpeditionService.Int(st,"support_used")==1
                    ?"孙七：『你交来的药已送去值守棚，方才也替你理过气息了。』"
                    :"孙七：『你交来的一株我已经记好，送去值守棚敷用。闭关前来找我，我陪你调息。』";
                return "孙七：『你担了采药的险，留作自用并不欠谁。我会另外筹药，你也把气息养稳。』";
            }
            return ExpeditionService.Int(st,"shared")==1
                ? (ExpeditionService.Int(st,"support_used")==1?"孙七：『气息已顺，今夜安心闭关。』（护关支持已兑现）":"孙七：『师弟能下地了。你闭关前，我陪你调息。』（历练页可请他护关：1 行动，修为 +4 / 心境 +4 / 恢复伤势）")
                : "孙七：『药留给自己也好。前路长，别急着和天地争一口气。』";
        }
        private void ReturnForDivision()
        {
            var s=_root.State;if(ActionSceneService.Pending(s)){RefreshEventArea();return;}
            if(ExpeditionService.Stage(s)!=4||s.Phase=="quiz"||s.Player.Breakthrough!=null)return;
            s.Player.Location="qingxuan_outer";
            if(ActionSceneService.Contact(s,"expedition_return",ExpeditionService.Text(s,"last"),_cfg,_actionScenes))
            {if(_hasActiveSlot)PersistQuestionnaire();RefreshAll(null);}
        }
        private void OpenBreakthroughPreparation()
        {
            _mode=UiMode.Preparation;RefreshAll(null);
        }
        private void RenderBreakthroughPreparation(GameState st)
        {
            _stageText.text="闭关前 · 看清准备";_eventTitle.text="你的筑基之路";_eventTitle.color=Gold;
            _reactionLine.text="";_diceLine.text="";_feedbackLine.text="";SetBody(140,330,26);
            _eventText.text="修为："+DailyActionService.CultProgress(st)+" / 40（圆满后才能尝试）\n心境："+Fmt(st.Player.Mood)+" / 100（决定心境评分）\n历练："+(ExpeditionService.Stage(st)==5?"已完成，修为与心境收益已计入":"尚未完成，可先去断剑崖，也可继续日常修炼")
                +"\n\n闭关会检验你的修为、心境与临场气机（d20）。心境越稳，突破评分越高。\n评分达到 "+_cfg.Breakthrough.TierClear+" 可清净筑基；未达到时，可能突破失败。未解心结也会改变道基，形成带瑕或走火入魔；接纳真实蜕变另有结局。\n\n修为决定能否尝试；准备与经历影响你如何走过这一关。\n"+ExpeditionNpcReply(st);
            float y=500;MakeOptionButton("确认闭关 · 修为未满时不会消耗骰子",ref y,OnCloseupBreakthrough);
            MakeOptionButton("继续准备 · 修炼 / 服丹",ref y,()=>{_mode=UiMode.Free;_dailyTab=0;RefreshAll(null);});
            MakeOptionButton("查看历练进度",ref y,OpenExpedition);
        }
    }
}
