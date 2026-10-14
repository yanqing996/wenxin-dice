using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Data;
using WenxinMirror.State;
using WenxinMirror.Systems;
namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private GameObject _storyDiceWindow;
        private Text _storyDiceTitle,_storyDiceGoalLabel,_storyDiceGoal,_storyDiceContext,_storyDiceNumber,_storyDiceResult,_storyDiceHint,_storyDiceAssistText;
        private Button _storyDiceRoll,_storyDiceCancel,_storyDiceContinue,_storyDiceAssistButton;
        private JadeStoryDie _storyDie;
        private CheckDef _storyCheck;
        private Action _storyDiceCommit;
        private ActionResult _lastStoryRoll;
        private bool _storyDiceExecuting,_storyAssist,_storyDiceRolling,_storyDiceRevealed,_storyDiceProbe;
        private Coroutine _storyDiceRoutine;
        private bool _storyDiceRestoreFunctional,_storyDiceHasSettlement;
        private bool StoryDiceActive => _storyDiceWindow!=null && _storyDiceWindow.activeSelf;
        private bool TryDailyDice(string act,Action commit)
        {
            if(_storyDiceExecuting||(AutomatedRun&&!_storyDiceProbe))return false;
            var st=_root.State;bool cult=act==DailyActionService.ActCultivate,explore=act==DailyActionService.ActExplore;
            if(!cult&&!explore&&!(act==DailyActionService.ActGather&&st.Player.Location=="duanjianya"))return false;
            if(StoryDiceActive)return true;
            OpenStoryDice(cult?"打坐吐纳":explore?"四下搜寻":"崖边采集","投入半日余力 · 1行动",new CheckDef{Dice="d20",
                Dc=cult?16:explore?14:12,Modifier=cult?st.Player.Ability.WuXing:explore?st.Player.Ability.ShenShi:st.Player.Ability.GenGu,
                Label=cult?"入定":explore?"发现":"采集",Preparation=cult?"失手仍有少量修为进益。":explore?"未通过会损失1点心境；发现后再决定收获。":"成功收取3份灵谷；失手仍能带回1份。"},commit);return true;
        }

        private bool TryStoryDice(EventDefinition ev,string optionId,Action commit)
        {
            if(_storyDiceExecuting || (AutomatedRun && !_storyDiceProbe) || ev==null || ev.IsQuiz)return false;
            if(StoryDiceActive)return true;
            foreach(var opt in ev.Options)if(opt.Id==optionId)
            {
                var check=_eventSys.ResolveCheck(ev,opt);
                if(check==null || string.IsNullOrEmpty(check.Dice))return false;
                OpenStoryDice(ev.Title,opt.Text,check,commit);return true;
            }
            return false;
        }
        private void EnsureStoryDice()
        {
            if(_storyDiceWindow!=null)return;
            var p=Window(_introPage.transform.parent,"StoryDiceWindow",600,760,out _storyDiceWindow);
            p.GetComponent<GuofengPanelSkin>().SetDark(true);
            var backing=MakeImage(p,"DiceOpaqueBackdrop",new Color(.045f,.09f,.10f,1));backing.raycastTarget=false;
            Stretch(backing.rectTransform,Vector2.zero,Vector2.one,new Vector2(14,14),new Vector2(-14,-14));backing.transform.SetAsFirstSibling();
            p.Find("WindowTitleRule").gameObject.SetActive(false);p.Find("WindowFooterRule").gameObject.SetActive(false);
            _storyDiceTitle=MusicText(p,"CheckTitle","",29,35,30,530,65);_storyDiceTitle.color=Gold;_storyDiceTitle.alignment=TextAnchor.MiddleCenter;
            _storyDiceGoalLabel=MusicText(p,"CheckGoalLabel","难度",22,35,106,530,32);_storyDiceGoalLabel.color=GoldDim;_storyDiceGoalLabel.alignment=TextAnchor.MiddleCenter;
            _storyDiceGoal=MusicText(p,"CheckGoal","",56,35,140,530,70);_storyDiceGoal.color=Ivory;_storyDiceGoal.alignment=TextAnchor.MiddleCenter;
            _storyDiceContext=MusicText(p,"CheckModifier","",23,35,504,530,38);_storyDiceContext.color=MirrorJade;_storyDiceContext.alignment=TextAnchor.MiddleCenter;
            _storyDiceAssistText=MusicButton(p,"DiceAssist","",170,555,260,ToggleStoryAssist);
            _storyDiceAssistButton=_storyDiceAssistText.GetComponentInParent<Button>(true);
            _storyDiceAssistText.color=PaperInk;
            var dieObject=new GameObject("ClickableJadeD20",typeof(RectTransform),typeof(JadeStoryDie),typeof(Button));
            dieObject.transform.SetParent(p,false);var rt=dieObject.GetComponent<RectTransform>();
            Stretch(rt,new Vector2(0,1),new Vector2(0,1),new Vector2(150,-495),new Vector2(450,-205));
            _storyDie=dieObject.GetComponent<JadeStoryDie>();_storyDiceRoll=dieObject.GetComponent<Button>();
            _storyDiceRoll.targetGraphic=_storyDie;_storyDiceRoll.onClick.AddListener(BeginStoryRoll);
            _storyDiceNumber=MusicText(rt,"FaceNumber","20",58,0,107,300,80);_storyDiceNumber.alignment=TextAnchor.MiddleCenter;
            _storyDiceNumber.color=new Color(1,.91f,.63f);_storyDiceNumber.raycastTarget=false;
            _storyDiceHint=MusicText(p,"DiceHint","点击掷骰",25,35,610,530,38);_storyDiceHint.alignment=TextAnchor.MiddleCenter;_storyDiceHint.color=Gold;
            _storyDiceResult=MusicText(p,"DiceResult","",21,35,649,530,42);_storyDiceResult.color=Ivory;_storyDiceResult.alignment=TextAnchor.MiddleCenter;
            _storyDiceCancel=MusicButton(p,"DiceCancel","取消",220,701,160,CancelStoryDice).GetComponentInParent<Button>(true);
            _storyDiceContinue=MusicButton(p,"DiceContinue","继续",200,701,200,ContinueStoryDice).GetComponentInParent<Button>(true);
        }
        private void OpenStoryDice(string title,string choice,CheckDef check,Action commit)
        {
            EnsureStoryDice();_storyCheck=check;_storyDiceCommit=commit;_storyAssist=false;_storyDiceRolling=false;_storyDiceRevealed=false;_lastStoryRoll=null;
            _storyDiceTitle.text=title;
            _storyDiceNumber.text=(WenxinMirror.Core.RollExpr.Parse(check.Dice)?.Sides??20).ToString();_storyDie.Turn(Quaternion.Euler(12,18,9));
            _storyDiceHint.text="点击掷骰";_storyDiceHint.color=Gold;_storyDiceResult.text="";
            _storyDiceCancel.gameObject.SetActive(true);_storyDiceCancel.interactable=true;_storyDiceRoll.interactable=true;_storyDiceContinue.gameObject.SetActive(false);
            _storyDiceRestoreFunctional=_functionalWindow!=null&&_functionalWindow.activeSelf;_storyDiceHasSettlement=false;
            if(_functionalWindow!=null)_functionalWindow.SetActive(false);
            HideDialogue();
            RefreshStoryDiceGoal();ShowWindow(_storyDiceWindow);
        }
        private void RefreshStoryDiceGoal()
        {
            bool low=StoryDiceRules.Low(_storyCheck);int mod=StoryDiceRules.Modifier(_root.State.Player,_storyCheck);
            bool advantage=_storyCheck.Advantage==true||_storyAssist, disadvantage=_storyCheck.Disadvantage==true;
            string mode=advantage==disadvantage?"":advantage?" · 双骰"+(low?"取低":"取高"):" · 双骰"+(low?"取高":"取低");
            bool breakthrough=_storyCheck.Type=="breakthrough";
            _storyDiceGoalLabel.text=breakthrough?"冲关评分":low?"上限 · ≤":"难度 · ≥";
            _storyDiceGoal.text=breakthrough?_content.Config.Breakthrough.TierFlaw.ToString():_storyCheck.Dc?.ToString("0.##");
            string ability=_storyCheck.Ability=="genGu"?"根骨":_storyCheck.Ability=="shenShi"?"神识":_storyCheck.Ability=="wuXing"?"悟性":"修正";
            _storyDiceContext.text=breakthrough?"修为 + 心境 + 临场骰":_storyCheck.Dice+(mod==0?"":" · "+ability+" "+(mod>0?"+":"−")+Math.Abs(mod))+mode;
            _storyDiceAssistButton.gameObject.SetActive(!string.IsNullOrEmpty(_storyCheck.AssistLabel));
            _storyDiceAssistButton.interactable=StoryDiceRules.CanAssist(_root.State.Player,_storyCheck);
            _storyDiceAssistText.text=(_storyAssist?"✓ ":"○ ")+(_storyCheck.AssistLabel??"")+" · 灵石1";
            _storyDiceAssistText.fontSize=21;
        }
        private void ToggleStoryAssist(){if(_storyDiceRolling||_storyDiceRevealed)return;_storyAssist=!_storyAssist;RefreshStoryDiceGoal();}
        private void BeginStoryRoll()
        {
            if(_storyDiceRolling||_storyDiceRevealed||!StoryDiceActive)return;
            _storyDiceRolling=true;_storyDiceRoll.interactable=false;_storyDiceCancel.gameObject.SetActive(false);_storyDiceAssistButton.interactable=false;
            _storyDiceHint.text="";PlaySfx("ui_dice");_storyDiceRoutine=StartCoroutine(AnimateStoryRoll());
        }
        private IEnumerator AnimateStoryRoll()
        {
            float elapsed=0;int sides=WenxinMirror.Core.RollExpr.Parse(_storyCheck.Dice)?.Sides??20;
            while(elapsed<1.35f)
            {
                elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/1.35f),spin=1-Mathf.Pow(1-t,3);
                _storyDie.Turn(Quaternion.Euler(12+spin*720,18+spin*1080,9+spin*360));
                _storyDiceNumber.text=(1+(Mathf.FloorToInt(elapsed*32)%sides)).ToString();yield return null;
            }
            _storyDie.Turn(Quaternion.Euler(12,18,9));_storyDiceExecuting=true;
            try{_storyDiceCommit();}finally{_storyDiceExecuting=false;_storyAssist=false;}
            _storyDiceRolling=false;_storyDiceRevealed=true;_storyDiceRoutine=null;
            var r=_lastStoryRoll;
            _storyDiceNumber.text=r?.Check?.Roll?.ToString()??"—";
            _storyDiceHint.text=r?.Status==WenxinMirror.Core.ResultStatus.Blocked?"受阻":r?.Check?.Ok==true?"成功":"失败";
            _storyDiceHint.color=r?.Check?.Ok==true?MirrorJade:WhisperRed;
            var c=r?.Check;
            _storyDiceResult.text=r?.Status==WenxinMirror.Core.ResultStatus.Blocked?r.Reason:c?.Score.HasValue==true?
                "综合评分 "+c.Score.Value.ToString("0.##")+"%":c==null?"":
                (c.DiceFaces?.Length>1?"["+string.Join(" / ",c.DiceFaces)+"] → ":"")+c.Roll+
                ((c.Modifier??0)==0?"":(c.Modifier>0?" + ":" − ")+Math.Abs(c.Modifier??0))+" = "+(c.Total??c.Roll);
            if(_functionalWindow!=null)_functionalWindow.SetActive(false);
            _storyDiceHasSettlement=_settlementWindow!=null&&_settlementWindow.activeSelf;
            if(_storyDiceHasSettlement)_settlementWindow.SetActive(false);
            _storyDiceContinue.gameObject.SetActive(true);ShowWindow(_storyDiceWindow);
        }
        private void CancelStoryDice()
        {if(_storyDiceRolling||_storyDiceRevealed)return;bool restore=_storyDiceRestoreFunctional;ResetStoryDice();if(restore)ShowWindow(_functionalWindow);SyncDialogue();}
        private void ContinueStoryDice()
        {if(!_storyDiceRevealed)return;bool settlement=_storyDiceHasSettlement;ResetStoryDice();RefreshAll(null);if(settlement)ShowWindow(_settlementWindow);}
        private void ResetStoryDice()
        {
            if(_storyDiceRoutine!=null)StopCoroutine(_storyDiceRoutine);_storyDiceRoutine=null;
            _storyDiceExecuting=false;_storyDiceRolling=false;_storyDiceRevealed=false;_storyAssist=false;_storyDiceCommit=null;
            _storyDiceRestoreFunctional=false;_storyDiceHasSettlement=false;
            if(_storyDiceWindow!=null)_storyDiceWindow.SetActive(false);
        }
    }
}
