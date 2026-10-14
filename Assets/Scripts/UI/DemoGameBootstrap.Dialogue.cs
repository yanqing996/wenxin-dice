using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Data;
using WenxinMirror.Events;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private GameObject _dialogueWindow;
        private Image _dialogueHero, _dialogueNpc;
        private Text _dialogueTitle, _dialogueSpeaker, _dialogueBody, _dialogueProgress, _dialogueGoal;
        private RectTransform _dialogueChoices;
        private RectTransform _dialogueBox;
        private Button _dialogueNext, _dialogueBack;
        private List<DialogueLine> _dialogueLines;
        private string _dialogueKey, _dialoguePartner;
        private int _dialogueIndex;
        private float _dialogueInputAt;
        private bool _dialogueProbe;
        private bool _dialogueReply;
        private CanvasGroup[] _sceneFocusGroups;
        private void SyncConversationFocus()
        {
            if(_mainPage==null)return;
            if(_sceneFocusGroups==null)
            {
                _sceneFocusGroups=new CanvasGroup[_mainPage.Length+1];
                _sceneFocusGroups[_mainPage.Length]=_settingsToggle.AddComponent<CanvasGroup>();
                for(int i=0;i<_mainPage.Length;i++)_sceneFocusGroups[i]=_mainPage[i].AddComponent<CanvasGroup>();
            }
            bool focused=DialogueActive||SceneContactActive||StoryDiceActive;
            foreach(var group in _sceneFocusGroups)
            {group.alpha=focused?0:1;group.interactable=!focused;group.blocksRaycasts=!focused;}
        }
        private bool DialogueActive => _dialogueWindow != null && _dialogueWindow.activeSelf;

        private void EnsureDialogue()
        {
            if (_dialogueWindow != null) return;
            var shade = MakePanel(_introPage.transform.parent, "DialogueWindow", new Color(.015f,.025f,.03f,.08f));
            Stretch(shade,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _dialogueWindow=shade.gameObject;
            _dialogueHero=MakeImage(shade,"DialogueHero",Color.white);
            _dialogueNpc=MakeImage(shade,"DialogueNpc",Color.white);
            foreach(var portrait in new[]{_dialogueHero,_dialogueNpc})
            { portrait.preserveAspect=true; portrait.raycastTarget=false; }
            PlaceDialoguePortrait(_dialogueHero.rectTransform,false);
            PlaceDialoguePortrait(_dialogueNpc.rectTransform,true);
            _dialogueTitle=MakeText(shade,"DialogueTitle",28,TextAnchor.MiddleCenter);
            Stretch(_dialogueTitle.rectTransform,new Vector2(.15f,1),new Vector2(.85f,1),new Vector2(0,-82),new Vector2(0,-30));
            _dialogueTitle.color=Gold;
            var leave=MakeButton(shade,"DialogueLeave","暂歇 · Esc",22,PauseDialogue);
            Stretch(leave.GetComponent<RectTransform>(),Vector2.one,Vector2.one,new Vector2(-228,-88),new Vector2(-40,-38));
            var box=MakePanel(shade,"DialogueBox",new Color(.035f,.07f,.075f,.99f));
            _dialogueBox=box;
            Stretch(box,new Vector2(0,0),new Vector2(1,0),new Vector2(70,28),new Vector2(-70,365));
            box.gameObject.AddComponent<GuofengPanelSkin>().SetDark(true);
            box.GetComponent<GuofengPanelSkin>().SetSolid(new Color(.045f,.085f,.085f,.90f));
            _dialogueSpeaker=MusicText(box,"DialogueSpeaker","",28,32,18,1250,42);
            _dialogueSpeaker.color=Gold;
            _dialogueProgress=MakeText(box,"DialogueProgress",20,TextAnchor.MiddleRight);
            Stretch(_dialogueProgress.rectTransform,new Vector2(1,1),Vector2.one,new Vector2(-340,-60),new Vector2(-32,-18));
            _dialogueProgress.color=MirrorJade;
            _dialogueBody=MakeText(box,"DialogueBody",30,TextAnchor.UpperLeft);
            Stretch(_dialogueBody.rectTransform,new Vector2(0,1),Vector2.one,new Vector2(36,-154),new Vector2(-36,-72));
            _dialogueBody.color=Ivory; _dialogueBody.raycastTarget=false;
            _dialogueGoal=MakeText(box,"DialogueGoal",21,TextAnchor.MiddleLeft);
            Stretch(_dialogueGoal.rectTransform,new Vector2(0,1),Vector2.one,new Vector2(36,-202),new Vector2(-36,-164));
            _dialogueGoal.color=MirrorJade;
            _dialogueChoices=MakePanel(box,"DialogueChoices",Color.clear);
            _dialogueChoices.GetComponent<Image>().raycastTarget=false;
            Stretch(_dialogueChoices,Vector2.zero,Vector2.one,new Vector2(30,22),new Vector2(-30,-213));
            _dialogueNext=MakeButton(box,"DialogueNext","继续 · 空格",23,AdvanceDialogue).GetComponent<Button>();
            Stretch(_dialogueNext.GetComponent<RectTransform>(),new Vector2(1,0),new Vector2(1,0),new Vector2(-300,25),new Vector2(-35,82));
            _dialogueBack=MakeButton(box,"DialogueBack","上一句",21,()=>{if(Time.unscaledTime<_dialogueInputAt)return;_dialogueIndex=Math.Max(0,_dialogueIndex-1);RenderDialogueLine();}).GetComponent<Button>();
            Stretch(_dialogueBack.GetComponent<RectTransform>(),Vector2.zero,Vector2.zero,new Vector2(35,25),new Vector2(225,82));
            _dialogueWindow.SetActive(false);
        }

        private void SyncDialogue()
        {
            if ((AutomatedRun&&!_dialogueProbe) || _root.State.Phase=="quiz" || StoryDiceActive)
            { HideDialogue(); return; }
            EventDefinition ev=null; List<DialogueLine> authored=null; string key=null,title=null,partner=null,body=null;
            if(_mode==UiMode.Mainline && _root.State.Player.Breakthrough==null && _root.State.Player.AcceptAns==null)
            {
                ev=_playerSvc.CurrentEvent(_root.State,_content);
                if(ev!=null){key="story:"+ev.Id;title=ev.Title;partner=ev.Npc;body=EventTextResolver.Resolve(ev,_root.State);authored=ev.Dialogue;}
            }
            else if(_mode==UiMode.NpcEvent)
            {key="npc:"+_curNpcId+":"+_curNpcEv.Id;title=_curNpcEv.Title;partner=_curNpcId;body=_curNpcEv.Text;authored=_curNpcEv.Dialogue;}
            else if(_mode==UiMode.RandomEvent)
            {ev=_curRandomEv;key="random:"+ev.Id;title=ev.Title;partner=ev.Npc;body=EventTextResolver.Resolve(ev,_root.State);authored=ev.Dialogue;}
            else if(_mode==UiMode.SceneQuiz)
            {
                ev=ActionSceneService.Visible(_root.State,_actionScenes)??_curSceneEv;
                if(ev!=null)
                {
                    bool active=ActionSceneService.Text(_root.State,"active")!="";
                    key="scene:"+ev.Id+":"+ActionSceneService.Text(_root.State,"result");title=ev.Title;partner=ev.Npc;
                    body=_eventText.text;authored=active?ev.Dialogue:null;
                }
            }
            if(key==null){HideDialogue();return;}
            EnsureDialogue();
            if(key!=_dialogueKey)
            {
                _dialogueKey=key;_dialogueIndex=0;_dialoguePartner=partner;_dialogueLines=new List<DialogueLine>();
                _dialogueReply=false;
                if(string.IsNullOrEmpty(_dialoguePartner)&&authored!=null)
                    foreach(var line in authored)if(!string.IsNullOrEmpty(line.Speaker)&&line.Speaker!="player"&&line.Speaker!="narrator")
                    {_dialoguePartner=line.Speaker;break;}
                if(authored!=null)foreach(var line in authored)
                {
                    if(!string.IsNullOrEmpty(line.RequiredFlag))
                    {
                        bool flag=_root.State.Player.Flags.TryGetValue(line.RequiredFlag,out var value)&&value.IsBool&&value.AsBool();
                        if(flag!=(line.FlagValue??true))continue;
                    }
                    AddDialoguePages(line.Speaker,line.Text=="{body}"?body:line.Text);
                }
                else AddDialoguePages(null,body);
            }
            _dialogueTitle.text=(ev?.Guide?.Chapter==null?"":ev.Guide.Chapter+" · ")+title;
            _dialogueGoal.text=ev?.Guide==null?"读完对话后选择回应 · 翻页不消耗行动":ev.Guide.Objective;
            if(ev!=null && _blockedFeedbackEventId==ev.Id && _lastStoryRoll!=null)
                _dialogueGoal.text="受阻："+_lastStoryRoll.Reason+" · 可暂歇回日常补充";
            if(_mode==UiMode.SceneQuiz)
                _dialogueGoal.text=(_actionSceneBlocked==null?"":"受阻："+_actionSceneBlocked+"　")+"余 "+DailyActionService.ApLeft(_root.State)+" 行动"+(ev.Id=="as_expedition_division"?" · 本次收获 "+ExpeditionService.Harvest(_root.State)+" 株 · 只处置本次收获":" · 读完后选择处理办法");
            _dialogueWindow.SetActive(true);_dialogueWindow.transform.SetAsLastSibling();RenderDialogueLine();
            _functionalWindow.SetActive(false);
        }

        private void AddDialoguePages(string speaker,string body)
        {
            foreach(var paragraph in body.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries))
                for(int at=0;at<paragraph.Length;at+=84)
                    _dialogueLines.Add(new DialogueLine{Speaker=speaker,Text=paragraph.Substring(at,Math.Min(84,paragraph.Length-at))});
        }

        private void RenderDialogueLine()
        {
            SyncConversationFocus();
            var line=_dialogueLines[_dialogueIndex];
            bool speaking=!string.IsNullOrEmpty(line.Speaker)&&line.Speaker!="narrator";
            bool cinematic=_mode==UiMode.Mainline || _mode==UiMode.SceneQuiz || _mode==UiMode.RandomEvent;
            string npc=line.Speaker=="player"?_dialoguePartner:line.Speaker;
            _dialogueHero.gameObject.SetActive(speaking&&cinematic);
            _dialogueNpc.gameObject.SetActive(speaking&&!string.IsNullOrEmpty(npc));
            PlaceDialoguePortrait(_dialogueHero.rectTransform,false);
            PlaceDialoguePortrait(_dialogueNpc.rectTransform,true);
            if(!cinematic)
            {
                var portrait=_dialogueNpc.rectTransform;
                portrait.anchorMin=portrait.anchorMax=Vector2.zero;
                portrait.sizeDelta=new Vector2(300,430);portrait.anchoredPosition=new Vector2(180,0);portrait.localScale=Vector3.one;
            }
            _dialogueTitle.gameObject.SetActive(false);
            _dialogueGoal.gameObject.SetActive(false);
            _dialogueProgress.gameObject.SetActive(false);
            if(speaking)
            {
                _dialogueHero.sprite=ArtSprite(PortraitSpriteName(PlayerPortraitIndex())+"_dialogue")??ArtSprite(PortraitSpriteName(PlayerPortraitIndex()));
                _dialogueNpc.sprite=npc!=null&&npc.StartsWith("scene:",StringComparison.Ordinal)?ScenePortrait(_sceneContact):ArtSprite("av_"+npc+"_dialogue")??ArtSprite("av_"+npc);
                _dialogueHero.color=line.Speaker=="player"?Color.white:new Color(.36f,.40f,.42f,1);
                _dialogueNpc.color=cinematic&&line.Speaker=="player"?new Color(.36f,.40f,.42f,1):Color.white;
            }
            _dialogueSpeaker.text=!speaking?"独白 / 旁白":line.Speaker=="player"?_root.State.Player.Identity.Name:DialogueSpeakerName(line.Speaker);
            _dialogueBody.text=line.Text;
            _dialogueBody.font=_bodyFont;
            _dialogueProgress.text=(_dialogueIndex+1)+" / "+_dialogueLines.Count;
            bool last=_dialogueIndex==_dialogueLines.Count-1;
            var sourceButtons=new List<Button>();
            foreach(var button in _optionHost.GetComponentsInChildren<Button>(true))
                if(button.gameObject.activeSelf&&!button.name.StartsWith("Opt_［",StringComparison.Ordinal)&&!button.name.StartsWith("Opt_[",StringComparison.Ordinal))sourceButtons.Add(button);
            bool blocked=_dialogueGoal.text.StartsWith("受阻：",StringComparison.Ordinal);
            _dialogueGoal.gameObject.SetActive(blocked);
            int choiceCount=_dialogueReply?1:sourceButtons.Count;
            bool choiceMenu=!cinematic&&last&&!_dialogueReply;
            float height=(last?164+(choiceMenu?choiceCount:Mathf.Ceil(choiceCount/2f))*70:218)+(blocked?50:0);
            if(choiceMenu)
            {
                _dialogueNpc.gameObject.SetActive(false);
                Stretch(_dialogueBox,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-380,-height/2),new Vector2(380,height/2));
            }
            else Stretch(_dialogueBox,new Vector2(0,0),new Vector2(1,0),new Vector2(cinematic?260:330,24),new Vector2(-100,24+height));
            _dialogueBody.fontSize=cinematic?26:24;
            _dialogueBody.rectTransform.offsetMin=new Vector2(36,-140);
            _dialogueBody.rectTransform.offsetMax=new Vector2(-36,-56);
            _dialogueGoal.rectTransform.offsetMin=new Vector2(36,-192);
            _dialogueGoal.rectTransform.offsetMax=new Vector2(-36,-146);
            _dialogueChoices.offsetMax=new Vector2(-30,blocked?-200:-150);
            _dialogueNext.gameObject.SetActive(!last);_dialogueBack.gameObject.SetActive(!last);
            _dialogueBack.interactable=_dialogueIndex>0;
            for(int i=_dialogueChoices.childCount-1;i>=0;i--){var child=_dialogueChoices.GetChild(i).gameObject;child.SetActive(false);Destroy(child);}
            if(last)
            {
                if(_dialogueReply)
                {
                    var finish=MakeButton(_dialogueChoices,"DialogueReplyDone","结束交谈",22,()=>{if(Time.unscaledTime<_dialogueInputAt)return;FinishSceneConversation();});
                    Stretch(finish.GetComponent<RectTransform>(),new Vector2(.3f,0),new Vector2(.7f,1),new Vector2(5,4),new Vector2(-5,-4));
                    return;
                }
                var buttons=sourceButtons;
                int count=buttons.Count;
                for(int i=0;i<count;i++)
                {
                    var original=buttons[i];var label=original.GetComponentInChildren<Text>().text;
                    int cols=choiceMenu?1:2,col=i%cols,row=i/cols,rows=(count+cols-1)/cols;
                    var copy=MakeButton(_dialogueChoices,"DialogueChoice_"+i,label,22,()=>
                    {
                        if(Time.unscaledTime<_dialogueInputAt)return;
                        _dialogueInputAt=Time.unscaledTime+.25f;
                        original.onClick.Invoke();
                    },original.interactable);
                    copy.GetComponent<PaperButtonSkin>().Configure(copy.GetComponent<Image>(),copy.GetComponentInChildren<Text>(),copy.GetComponent<Button>(),original.interactable,false,true);
                    Stretch(copy.GetComponent<RectTransform>(),new Vector2(col/(float)cols,1-(row+1f)/rows),new Vector2((col+1f)/cols,1-row/(float)rows),new Vector2(5,4),new Vector2(-5,-4));
                }
            }
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
        private void AdvanceDialogue()
        {
            if(!DialogueActive || Time.unscaledTime<_dialogueInputAt || _dialogueIndex>=_dialogueLines.Count-1)return;
            _dialogueIndex++;_dialogueInputAt=Time.unscaledTime+(_dialogueIndex==_dialogueLines.Count-1?.4f:.18f);RenderDialogueLine();
        }
        private void UpdateDialogueInput()
        { if(DialogueActive && !_settingsWindow.activeSelf && !_saveWindow.activeSelf && !_quitWindow.activeSelf && (Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.Return)))AdvanceDialogue(); }
        private void HideDialogue() { if(_dialogueWindow!=null)_dialogueWindow.SetActive(false);SyncConversationFocus(); }
        private void PauseDialogue()
        {
            if(ActionSceneService.Pending(_root.State))
            {OpenSettings();return;}
            HideDialogue();CloseFunctional();
        }
        private void ResetDialogue() {HideDialogue();_dialogueKey=null;_dialogueIndex=0;_dialogueReply=false;}
        private void ShowNpcDialogueReply(string npc,string spoken,string reply)
        {
            EnsureDialogue();_dialogueReply=true;_dialoguePartner=npc;_dialogueKey="reply:"+npc;_dialogueIndex=0;
            _dialogueLines=new List<DialogueLine>();AddDialoguePages("player",spoken);AddDialoguePages(npc,reply);
            _dialogueTitle.text="与"+DialogueSpeakerName(npc)+"的交谈";_dialogueGoal.text="此事已处理 · 对话翻页不会再次结算";
            _dialogueWindow.SetActive(true);_dialogueWindow.transform.SetAsLastSibling();_functionalWindow.SetActive(false);RenderDialogueLine();
        }
        private string DialogueSpeakerName(string id)
        {return id.StartsWith("scene:",StringComparison.Ordinal)?_sceneContact.Name:id=="ahe"?"阿禾":id=="luping"?"陆平":_root.State.Npcs[id].Identity.Name;}
        private static void PlaceDialoguePortrait(RectTransform portrait,bool right)
        {
            portrait.anchorMin=portrait.anchorMax=new Vector2(right?1:0,0);
            portrait.pivot=new Vector2(.5f,0);
            portrait.sizeDelta=new Vector2(340,490);
            portrait.anchoredPosition=new Vector2(right?-220:220,90);
            portrait.localScale=new Vector3(right?-1:1,1,1);
        }

        private string CurrentQuestHint()
        {
            var st=_root.State;
            if(st.Player.AcceptAns!=null)return "旅程已落定 · 可在任务日志回顾经历";
            if(st.Player.Breakthrough!=null)return "冲关已结算 · 打开任务，回答最后的道心之问";
            var ev=_playerSvc.CurrentEvent(st,_content);
            if(ev?.Guide!=null)return StoryGateOpen(st)?"当前 · "+ev.Title+"："+ev.Guide.Objective:"当前 · 道心之问：修为 "+DailyActionService.CultProgress(st)+" / "+DailyActionService.CultNeed+"，先修炼或服丹";
            return "下一步 · "+(DailyActionService.CultReady(st)?"修为圆满，前往修行休整 → 闭关":"修行休整 → 打坐，积蓄修为后闭关");
        }
        private string QuestDetail(EventDefinition ev)
        {
            var g=ev.Guide;
            return g==null?EventTextResolver.Resolve(ev,_root.State):g.Chapter+" · "+ev.Title+"\n\n任务地点\n"+LocName(g.Location)+" · 前往任务不耗行动\n\n来由\n"+g.Reason+"\n\n当前目标\n"+g.Objective+"\n\n准备与退路\n"+g.Preparation+"\n\n处理后\n"+g.Next;
        }
    }
}
