using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;
using WenxinMirror.Systems;
namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _storyDiceFailure;
        private IEnumerator RunStoryDiceProbeSafe()
        {
            var probe=RunStoryDiceProbe();
            while(true)
            {
                bool next;object current=null;
                try{next=probe.MoveNext();if(next)current=probe.Current;}
                catch(Exception e){_storyDiceFailure=e.ToString();break;}
                if(!next)break;yield return current;
            }
        }
        private sealed class StorySequenceRng : IRng
        {
            readonly int[] faces;public int Calls;
            public StorySequenceRng(params int[] values){faces=values;}
            public double NextUnit(){return (faces[(Calls++)%faces.Length]-.5)/20;}
            public int RollDie(int sides){return 1+(int)(NextUnit()*sides);}
        }
        private void PrepareStoryDicePreview(string page)
        {
            _storyDiceProbe=false;
            if(page=="dice-low")
            {StartNewGame();CompleteQuestionnaireForTest();HideTitle();ShowStoryForPreview("e9_danfang");_storyDiceProbe=true;
                _root.State.Player.Resources["spiritStone"]=10;_root.Rng=new StorySequenceRng(20,1);OnChooseMainline("e9_danfang","e9_c");}
            else
            {PreparePublicScene(true,20);HideTitle();_storyDiceProbe=true;_root.Rng=new StorySequenceRng(1,20);ChooseActionScene("as_market_proof");}
            if(page=="dice-advantage")ToggleStoryAssist();
        }
        private string ValidateStoryDiceLayout()
        {
            Canvas.ForceUpdateCanvases();
            var dieMesh=_storyDie.canvasRenderer.GetMesh();
            if(dieMesh==null||dieMesh.vertexCount<180)return "骰子美术没有实际绘制";
            if(!int.TryParse(_storyDiceNumber.text,out int face)||face<1||face>20)return "待掷骰面没有显示点数";
            if(_functionalWindow.activeSelf)return "判定卡仍叠在任务弹窗上";
            var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            pointer.position=RectTransformUtility.WorldToScreenPoint(null,_storyDie.rectTransform.TransformPoint(_storyDie.rectTransform.rect.center));
            var hits=new List<UnityEngine.EventSystems.RaycastResult>();UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer,hits);
            if(hits.Count==0||hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>(true)!=_storyDiceRoll)return "骰子被其他界面遮挡，无法点击";
            foreach(var text in new[]{_storyDiceTitle,_storyDiceGoal,_storyDiceContext,_storyDiceHint,_storyDiceAssistText})
                if(text.gameObject.activeInHierarchy&&text.preferredHeight>text.rectTransform.rect.height+2)return text.name+"文字超出区域";
            var corners=new Vector3[4];_storyDiceWindow.transform.GetChild(0).GetComponent<RectTransform>().GetWorldCorners(corners);
            if(corners[0].y < -.5f||corners[2].y>Screen.height+.5f)return "判定窗口超出屏幕";
            return null;
        }
        private IEnumerator RunStoryDiceProbe()
        {
            var store=_slots;var active=_hasActiveSlot;var rng=_root.Rng;
            _slots=new WenxinMirror.Save.InMemorySlotStore();_hasActiveSlot=false;
            string[] args=Environment.GetCommandLineArgs();int pos=Array.IndexOf(args,"--story-dice-probe");
            string dir=Path.GetFullPath(args[pos+1]);Directory.CreateDirectory(dir);var records=new List<string>();
            try
            {
                PrepareStoryDicePreview("dice-high");var testRng=(StorySequenceRng)_root.Rng;
                var st=_root.State;int stones=st.Player.Resources["spiritStone"],ap=DailyActionService.ApLeft(st),mem=st.World.Memory.EventMemories.Count;
                RefreshAll(null);ShowWindow(_storyDiceWindow);ToggleStoryAssist();
                if(testRng.Calls!=0||st.Player.Resources["spiritStone"]!=stones||DailyActionService.ApLeft(st)!=ap)
                {_storyDiceFailure="打开、刷新、选择准备提前消耗状态";yield break;}
                _storyDiceCancel.onClick.Invoke();
                if(StoryDiceActive||testRng.Calls!=0||st.Player.Resources["spiritStone"]!=stones){_storyDiceFailure="取消产生消耗";yield break;}
                records.Add("取消、刷新、选择准备：零骰数、零扣费 PASS");
                foreach(string scenario in new[]{"high-pass","high-fail","advantage-high","low-pass","low-fail","advantage-low","blocked"})
                {
                    bool low=scenario.Contains("low");PrepareStoryDicePreview(low?"dice-low":"dice-high");
                    st=_root.State;testRng=new StorySequenceRng(scenario.EndsWith("fail")?20:1,20);
                    if(!low)testRng=new StorySequenceRng(scenario.EndsWith("fail")?1:20,1);
                    if(scenario=="advantage-high")testRng=new StorySequenceRng(1,20);
                    if(scenario=="advantage-low")testRng=new StorySequenceRng(20,1);
                    _root.Rng=testRng;
                    bool assist=scenario.StartsWith("advantage");if(assist)ToggleStoryAssist();
                    stones=st.Player.Resources["spiritStone"];ap=DailyActionService.ApLeft(st);mem=st.World.Memory.EventMemories.Count;
                    if(scenario=="blocked"){st.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);ToggleStoryAssist();}
                    yield return null; // uGUI assigns raycast depth after the newly opened canvas renders.
                    string layout=ValidateStoryDiceLayout();if(layout!=null){_storyDiceFailure=scenario+": "+layout;yield break;}
                    CaptureBattleProbe(Path.Combine(dir,scenario+"-ready.png"));
                    _storyDiceRoll.onClick.Invoke();_storyDiceRoll.onClick.Invoke();
                    if(testRng.Calls!=0){_storyDiceFailure="转动前提前结算";yield break;}
                    yield return new WaitForSecondsRealtime(.35f);CaptureBattleProbe(Path.Combine(dir,scenario+"-rolling.png"));
                    if(!_storyDiceRolling||testRng.Calls!=0||Quaternion.Angle(_storyDie.Pose,Quaternion.Euler(12,18,9))<1)
                    {_storyDiceFailure="动画未转动或提前结算";yield break;}
                    float deadline=Time.realtimeSinceStartup+4;while(_storyDiceRolling&&Time.realtimeSinceStartup<deadline)yield return null;
                    if(!_storyDiceRevealed||_lastStoryRoll==null){_storyDiceFailure="未揭晓结果";yield break;}
                    if(scenario=="blocked")
                    {if(_lastStoryRoll.Status!=ResultStatus.Blocked||testRng.Calls!=0||stones!=st.Player.Resources["spiritStone"]||mem!=st.World.Memory.EventMemories.Count)
                        {_storyDiceFailure="受阻仍消耗骰子、灵石或记忆";yield break;}}
                    else
                    {
                        bool expected=!scenario.EndsWith("fail");
                        if(_lastStoryRoll.Check.Ok!=expected||_lastStoryRoll.Check.DiceFaces.Length!=(assist?2:1)||
                           st.Player.Resources["spiritStone"]!=stones-(assist?1:0)||DailyActionService.ApLeft(st)!=ap-1)
                        {_storyDiceFailure=scenario+"：结果、双骰、灵石或行动费用错误";yield break;}
                    }
                    int calls=testRng.Calls;_storyDiceRoll.onClick.Invoke();
                    if(calls!=testRng.Calls){_storyDiceFailure="揭晓后再次掷骰";yield break;}
                    CaptureBattleProbe(Path.Combine(dir,scenario+"-result.png"));
                    records.Add(scenario+" PASS "+StoryDiceRules.Summary(_lastStoryRoll.Check)+" rng="+calls);
                    _storyDiceContinue.onClick.Invoke();if(StoryDiceActive){_storyDiceFailure="继续未关闭";yield break;}
                }
                // Lack of stones disables assistance; a state change after selection remains atomic.
                PrepareStoryDicePreview("dice-high");st=_root.State;st.Player.Resources["spiritStone"]=0;RefreshStoryDiceGoal();
                if(_storyDiceAssistButton.interactable){_storyDiceFailure="无灵石仍可选择准备";yield break;}
                records.Add("灵石不足禁用准备 PASS");
                var budgetCheck=new EventOption{Id="budget",Check=new CheckDef{Dice="d20",Dc=10,AssistLabel="稳气"}};
                budgetCheck.Effects.Add(new EffectDef{Kind=EffectKind.Resource,Key="spiritStone",Delta=-1});
                st.Player.Resources["spiritStone"]=1;var budgetRng=new StorySequenceRng(20);
                var budget=_eventSys.RunEventOption(st,new EventDefinition{Id="budget"},budgetCheck,_cfg,_content,budgetRng,true);
                if(budget.Status!=ResultStatus.Blocked||budgetRng.Calls!=0||st.Player.Resources["spiritStone"]!=1)
                {_storyDiceFailure="准备与原选项费用未合并预检";yield break;}
                records.Add("准备与原选项费用合并预检 PASS");
                foreach(string scenario in new[]{"daily","expedition","breakthrough"})
                {
                    ResetStoryDice();_storyDiceProbe=false;StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                    if(scenario=="expedition")
                    {ExpeditionAct("accept");ExpeditionAct("qi");ExpeditionAct("depart");}
                    _root.Rng=new StorySequenceRng(20);_storyDiceProbe=true;
                    if(scenario=="daily")OnDaily(DailyActionService.ActCultivate);
                    else if(scenario=="expedition")ExpeditionAct("gather");
                    else
                    {
                        DailyActionService.AddCultProgress(_root.State,DailyActionService.CultNeed);
                        var sequence=_eventSys.ActiveSeq(_root.State,_content);_root.State.Step=sequence.Count-1;
                        var last=sequence[sequence.Count-1];OnChooseMainline(last.Id,last.Options[0].Id);
                        if(_root.State.Player.Breakthrough!=null){_storyDiceFailure="剧情结束提前掷突破骰";yield break;}
                        if(_settlementWindow!=null)_settlementWindow.SetActive(false);
                        OnCloseupBreakthrough();
                    }
                    if(!StoryDiceActive){_storyDiceFailure=scenario+"未出现判定界面";yield break;}
                    _storyDiceRoll.onClick.Invoke();float end=Time.realtimeSinceStartup+4;
                    while(_storyDiceRolling&&Time.realtimeSinceStartup<end)yield return null;
                    if(!_storyDiceRevealed||_lastStoryRoll?.Check==null){_storyDiceFailure=scenario+"未展示真实骰点";yield break;}
                    CaptureBattleProbe(Path.Combine(dir,scenario+"-result.png"));records.Add(scenario+" PASS "+StoryDiceRules.Summary(_lastStoryRoll.Check));
                    _storyDiceContinue.onClick.Invoke();
                }
                ResetStoryDice();_storyDiceProbe=false;
                string regression=RunLivingEditorSuite();if(regression!=null){_storyDiceFailure=regression;yield break;}
                records.Add("原完整回归 PASS");File.WriteAllLines(Path.Combine(dir,"验收.txt"),records);
                Debug.Log("[剧情骰子验收] PASS：真实点击、转动、双击防重、高低判定、双骰择优、取消零消耗、受阻零消耗及原完整回归");
            }
            finally{File.WriteAllLines(Path.Combine(dir,"验收.txt"),records);ResetStoryDice();_storyDiceProbe=false;_slots=store;_hasActiveSlot=active;_root.Rng=rng;}
        }
    }
}
