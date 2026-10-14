using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.State;
using WenxinMirror.Systems;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        // Two view surfaces share the existing presenters, never the game state.
        private sealed class ViewSurface
        {
            public RectTransform Panel;
            public Text Stage, Title, Reaction, Body, Dice, Feedback, Result;
            public Transform Options;
        }
        private ViewSurface _dailySurface, _activitySurface;
        private GameObject _functionalWindow, _tasksWindow;
        private RectTransform _taskContents;
        private int _taskTab, _taskPage, _taskSelected;
        private string _taskNotice;
        private bool _preparingSurface;
        private static readonly Color Paper = new Color(.86f,.83f,.74f,1);
        private static readonly Color PaperInk = new Color(.16f,.20f,.19f,1);
        private sealed class TaskEntry
        {
            public string Title, Detail, ActionLabel;
            public Action Open;
        }
        private ViewSurface CaptureSurface(RectTransform panel)
        {
            return new ViewSurface { Panel=panel,
                Stage=panel.Find("StageText").GetComponent<Text>(), Title=panel.Find("EventTitle").GetComponent<Text>(),
                Reaction=panel.Find("ReactionLine").GetComponent<Text>(), Body=panel.Find("EventText").GetComponent<Text>(),
                Dice=panel.Find("DiceLine").GetComponent<Text>(), Feedback=panel.Find("FeedbackLine").GetComponent<Text>(),
                Result=panel.Find("ResultText").GetComponent<Text>(), Options=panel.Find("OptionHost") };
        }
        private void BindSurface(ViewSurface view)
        {
            _stageText=view.Stage; _eventTitle=view.Title; _reactionLine=view.Reaction; _eventText=view.Body;
            _diceLine=view.Dice; _feedbackLine=view.Feedback; _resultText=view.Result; _optionHost=view.Options;
        }
        private void InitializeFunctionalWindows(Transform canvas, RectTransform original)
        {
            _activitySurface=CaptureSurface(original);
            var daily=Instantiate(original.gameObject,canvas,false);daily.name="DailyCenter";
            _dailySurface=CaptureSurface((RectTransform)daily.transform);
            _dailySurface.Panel.GetComponent<GuofengPanelSkin>().SetDark(false);
            Stretch(_dailySurface.Panel,new Vector2(.5f,0),new Vector2(.5f,1),new Vector2(-540,104),new Vector2(540,-94));
            _dailySurface.Panel.GetComponent<Image>().color=new Color(.06f,.105f,.11f,.94f);
            _dailySurface.Panel.SetSiblingIndex(_mainPage[2].transform.GetSiblingIndex());
            _mainPage[1]=daily;
            var frame=Window(canvas,"FunctionalWindow",1180,930,out _functionalWindow);
            frame.GetComponent<Image>().color=Paper;
            original.SetParent(frame,false);
            Stretch(original,Vector2.zero,Vector2.one,new Vector2(20,12),new Vector2(-20,-12));
            original.GetComponent<Image>().enabled=false;
            var close=MakeButton(frame,"CloseFunctional","关闭 · Esc",20,CloseFunctional);
            Stretch(close.GetComponent<RectTransform>(),new Vector2(1,1),new Vector2(1,1),new Vector2(-172,-54),new Vector2(-22,-16));
            var taskPanel=Window(canvas,"TasksWindow",1180,850,out _tasksWindow);
            taskPanel.GetComponent<Image>().color=Paper;
            WindowHeading(taskPanel,"任务与日志 · J",1180,_tasksWindow);
            _taskContents=MakePanel(taskPanel,"TaskContents",Color.clear);
            _taskContents.GetComponent<Image>().raycastTarget=false;
            Stretch(_taskContents,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _taskContents.SetAsFirstSibling();
            MusicButton(_attributesWindow.transform.GetChild(0),"OpenPersonalJournal","行迹 · 查看经历",35,735,350,OpenJournal);
            var journalPanel=(RectTransform)_journalWindow.transform.GetChild(0);
            MusicButton(journalPanel,"BackToCharacter","返回人物",35,690,240,()=>_journalWindow.SetActive(false));
            // Journal text scrolls instead of shrinking Chinese characters.
            var viewport=MakePanel(journalPanel,"JournalViewport",Color.clear);
            Stretch(viewport,new Vector2(0,1),new Vector2(1,1),new Vector2(35,-662),new Vector2(-35,-105));
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>(); scroll.horizontal=false;scroll.viewport=viewport;
            _logText.rectTransform.SetParent(viewport,false);
            Stretch(_logText.rectTransform,new Vector2(0,1),new Vector2(1,1),new Vector2(0,-900),Vector2.zero);
            _logText.rectTransform.pivot=new Vector2(.5f,1);_logText.rectTransform.anchoredPosition=Vector2.zero;scroll.content=_logText.rectTransform;
            foreach(var root in new[]{_attributesWindow,_journalWindow,_peersWindow})
                root.transform.GetChild(0).GetComponent<Image>().color=Paper;
            BindSurface(_dailySurface);
        }
        private void PrepareFunctionalSurface()
        {
            if(_dailySurface==null || _preparingSurface || _root.State.Phase=="quiz")return;
            _preparingSurface=true;
            try
            {
                _dailySurface.Panel.gameObject.SetActive(_mode==UiMode.Free || _mode==UiMode.NpcEvent);
                BindSurface(_dailySurface);ClearOptions();RenderCategorizedDaily(_root.State);
                if(_mode==UiMode.Free) { _functionalWindow.SetActive(false);return; }
                BindSurface(_activitySurface);
                _functionalWindow.SetActive(true);
                // Results and child dialogues opened above this window keep their order.
                if(_settlementWindow==null || !_settlementWindow.activeSelf) _functionalWindow.transform.SetAsLastSibling();
            }
            finally { _preparingSurface=false; }
        }
        private void CloseGameplayDetails()
        {
            foreach(var root in new[]{_tasksWindow,_functionalWindow,_attributesWindow,_peersWindow,_journalWindow,_sceneContactWindow})
                if(root!=null)root.SetActive(false);
        }
        private void CloseFunctional()
        {
            CloseGameplayDetails();_mode=UiMode.Free;RefreshEventArea();
        }
        private bool CanOpenGameplay => !StoryDiceActive && !DialogueActive && !SceneContactActive && _root!=null && _root.State.Phase!="quiz" && _combat==null
            && (_creationWindow==null || !_creationWindow.activeSelf) && (_titlePage==null || !_titlePage.activeSelf)
            && (_faceWindow==null || !_faceWindow.activeSelf)
            && (_portraitWindow==null || !_portraitWindow.activeSelf)
            && !_settingsWindow.activeSelf && !_saveWindow.activeSelf && (_settlementWindow==null || !_settlementWindow.activeSelf) && !_quitWindow.activeSelf;
        private void ToggleFunctional(UiMode target)
        {
            if(!CanOpenGameplay)return;
            if(_functionalWindow.activeSelf && _mode==target){CloseFunctional();return;}
            CloseGameplayDetails();_mode=target;RefreshEventArea();
        }
        private void ToggleAttributes()
        {
            if(!CanOpenGameplay)return;
            if(_attributesWindow.activeSelf){_attributesWindow.SetActive(false);_journalWindow.SetActive(false);return;}
            OpenAttributes();
        }
        private void ToggleTasks()
        {
            if(!CanOpenGameplay)return;
            if(_tasksWindow.activeSelf){_tasksWindow.SetActive(false);return;}
            CloseFunctional();RenderTaskJournal();ShowWindow(_tasksWindow);
        }
        private void UpdateFunctionalInput()
        {
            if(!CanOpenGameplay || UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject?.GetComponent<InputField>()!=null)return;
            if(Input.GetKeyDown(KeyCode.J))ToggleTasks();
            else if(Input.GetKeyDown(KeyCode.M))ToggleFunctional(UiMode.Map);
            else if(Input.GetKeyDown(KeyCode.B))ToggleFunctional(UiMode.Bag);
        }
        private void HandlePanelEscape()
        {
            if(StoryDiceActive){CancelStoryDice();return;}
            if(_quitWindow.activeSelf){_quitWindow.SetActive(false);return;}
            if(_musicWindow.activeSelf){_musicWindow.SetActive(false);return;}
            if(_portraitWindow!=null && _portraitWindow.activeSelf){CancelPortraitPicker();return;}
            if(_creationWindow!=null && _creationWindow.activeSelf){_creationWindow.SetActive(false);_pendingAppearance=null;_pendingPortraitIndex=-1;return;}   // 创建页盖在档位页之上，先关它
            if(_faceWindow!=null && _faceWindow.activeSelf){CancelFaceEditor();return;}   // 捏脸页在档位页之上，关闭即取消新建
            if(_saveWindow.activeSelf){_saveWindow.SetActive(false);return;}
            if(_settingsWindow.activeSelf){if(_displayPreview)RevertDisplaySettings();_settingsWindow.SetActive(false);return;}
            if(_settlementWindow!=null && _settlementWindow.activeSelf){_settlementWindow.SetActive(false);return;}
            if(SceneContactActive){_sceneContactWindow.SetActive(false);return;}
            if(DialogueActive){PauseDialogue();return;}
            if(_journalWindow.activeSelf){_journalWindow.SetActive(false);return;}
            if(_attributesWindow.activeSelf){_attributesWindow.SetActive(false);return;}
            if(_peersWindow.activeSelf){_peersWindow.SetActive(false);return;}
            if(_tasksWindow.activeSelf){_tasksWindow.SetActive(false);return;}
            if(_combat!=null){OpenSettings();return;}
            if(_functionalWindow.activeSelf){CloseFunctional();return;}
            OpenSettings();
        }
        private List<TaskEntry> CurrentTaskEntries()
        {
            var st=_root.State;var list=new List<TaskEntry>();bool ended=st.Player.AcceptAns!=null;
            int count=Math.Min(st.Step,_content.Events.Count);
            if(_taskTab==0)
            {
                if(!ended && st.Player.Breakthrough==null && count<_content.Events.Count)
                {
                    var ev=_content.Events[count];
                    list.Add(new TaskEntry{Title=(StoryGateOpen(st)?"进行中 · ":"待准备 · ")+ev.Title,
                        Detail=QuestDetail(ev)+"\n\n"+CurrentQuestHint(),ActionLabel=!StoryGateOpen(st)?"查看修行准备":ev.Guide?.Location!=null&&ev.Guide.Location!=st.Player.Location?"前往"+LocName(ev.Guide.Location)+" · 继续任务":"继续任务",Open=StoryGateOpen(st)?(Action)OpenCurrentStory:()=>{_tasksWindow.SetActive(false);OpenBreakthroughPreparation();}});
                }
                if(!ended && (count==_content.Events.Count || st.Player.Breakthrough!=null))list.Add(new TaskEntry{Title="主线 · 筑基之问",Detail=CurrentQuestHint()+"\n\n支线不必全部完成。准备评分来自实际修行与经历。",Open=st.Player.Breakthrough!=null?(Action)OpenCurrentStory:()=>{_tasksWindow.SetActive(false);OpenBreakthroughPreparation();}});
            }
            if(_taskTab==1 && ExpeditionService.Stage(st)<5)
                list.Add(new TaskEntry{Title=ExpeditionService.Stage(st)==0?"可接取 · 断剑崖寻药":"进行中 · 断剑崖寻药",
                    Detail="断剑崖寻药\n\n"+ExpeditionService.Goal(st)+"\n\n准备 → 采药 → 战斗或绕行 → 返宗分药。\n历练结果会影响成长和同门关系。",Open=()=>{_tasksWindow.SetActive(false);OpenExpedition();}});
            if(_taskTab==1)foreach(string id in new[]{"sun7","liqing","zhouyan"})
            {
                var person=_scenePresence.Person(id);
                list.Add(new TaskEntry{Title="同门 · "+person.Name+"的近况",Detail=person.Name+" · 当前在"+LocName(SceneLocation(person))+"\n\n亲自前往相见后，可交谈或商议合作。剧情临时到场期间，驻地事务等待其返回。",ActionLabel="前往相见",Open=()=>{_tasksWindow.SetActive(false);OnMoveTo(SceneLocation(person));OpenSceneContact(person);}});
            }
            if(_taskTab==2)
            {
                list.Add(new TaskEntry{Title="已完成 · 入道问心",Detail="初印象问卷已完成。后续经历仍会改变人格与心境。"});
                for(int i=0;i<count;i++)list.Add(new TaskEntry{Title="已完成 · "+_content.Events[i].Title,Detail="已完成主线节点："+_content.Events[i].Title+"\n\n具体选择与结果可以在人物 → 行迹中回顾。"});
                if(ExpeditionService.Stage(st)==5)list.Add(new TaskEntry{Title="已完成 · 断剑崖寻药",Detail="历练已结算。\n\n"+ExpeditionNpcReply(st),Open=()=>{_tasksWindow.SetActive(false);OpenExpedition();}});
                if(ended)list.Add(new TaskEntry{Title="已完成 · 筑基之问",Detail="本轮结局已定，可继续日常或回顾结局。",Open=OpenCurrentStory});
            }
            if(_taskTab==1)AddSceneJobs(list);
            return list;
        }
        private void OpenCurrentStory()
        {
            if(_root.State.Player.Breakthrough==null&&!StoryGateOpen(_root.State)){_taskNotice=CurrentQuestHint();RenderTaskJournal();return;}
            _tasksWindow.SetActive(false);
            var destination=_playerSvc.CurrentEvent(_root.State,_content)?.Guide?.Location;
            if(destination!=null && destination!=_root.State.Player.Location)OnMoveTo(destination);
            else {CloseFunctional();QueueAutomaticStory();}
        }
        private void RenderTaskJournal()
        {
            for(int i=_taskContents.childCount-1;i>=0;i--){var go=_taskContents.GetChild(i).gameObject;go.SetActive(false);Destroy(go);}
            string[] tabs={"主线","支线","已完成"};
            for(int i=0;i<3;i++){int tab=i;var label=MusicButton(_taskContents,"TaskTab_"+i,tabs[i],35+i*365,92,345,()=>{_taskTab=tab;_taskPage=0;_taskSelected=0;_taskNotice=null;RenderTaskJournal();});ChooseButton(label,i==_taskTab);}
            var entries=CurrentTaskEntries();int pages=Math.Max(1,(entries.Count+5)/6);_taskPage=Mathf.Clamp(_taskPage,0,pages-1);
            _taskSelected=entries.Count==0?0:Mathf.Clamp(_taskSelected,0,entries.Count-1);
            if(entries.Count==0)MusicText(_taskContents,"TaskEmpty","暂无此类任务。",26,45,190,1000,65);
            for(int i=_taskPage*6;i<Math.Min(entries.Count,_taskPage*6+6);i++)
            {int selected=i;var t=MusicButton(_taskContents,"TaskEntry_"+i,entries[i].Title,35,180+(i%6)*77,380,()=>{_taskSelected=selected;_taskNotice=null;RenderTaskJournal();});t.fontSize=21;ChooseButton(t,i==_taskSelected);}
            if(entries.Count>0)
            {
                var entry=entries[_taskSelected];var viewport=MakePanel(_taskContents,"TaskDetailViewport",new Color(.96f,.94f,.87f,.7f));
                Stretch(viewport,new Vector2(0,1),new Vector2(0,1),new Vector2(450,-645),new Vector2(1145,-180));
                viewport.gameObject.AddComponent<RectMask2D>();var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=viewport;
                var detail=MusicText(viewport,"TaskDetail",entry.Detail,25,24,18,647,600);detail.alignment=TextAnchor.UpperLeft;
                float height=Mathf.Max(445,detail.preferredHeight+36);detail.rectTransform.sizeDelta=new Vector2(647,height);detail.rectTransform.pivot=new Vector2(0,1);detail.rectTransform.anchoredPosition=new Vector2(24,-18);scroll.content=detail.rectTransform;
                if(entry.Open!=null)MusicButton(_taskContents,"TaskOpen",entry.ActionLabel??"查看 / 继续任务",450,678,650,entry.Open);
            }
            MusicButton(_taskContents,"TaskPrev","上一页",35,678,175,()=>{_taskPage=Math.Max(0,_taskPage-1);RenderTaskJournal();}).GetComponentInParent<Button>(true).interactable=_taskPage>0;
            MusicButton(_taskContents,"TaskNext","下一页",230,678,175,()=>{_taskPage=Math.Min(pages-1,_taskPage+1);RenderTaskJournal();}).GetComponentInParent<Button>(true).interactable=_taskPage<pages-1;
            MusicText(_taskContents,"TaskPage",(_taskPage+1)+" / "+pages+" 页",20,35,738,365,42);
            MusicText(_taskContents,"TaskNotice",_taskNotice??"地方日常事务可重复进行；人物经历见「人物 → 行迹」。",21,450,742,680,65);
            ThemePaper(_tasksWindow);
        }
        private void RenderSpatialMap(GameState st)
        {
            _stageText.text="地图 · M";_eventTitle.text=LocName(st.Player.Location);_eventTitle.fontSize=32;
            _diceLine.text="";_feedbackLine.text="";_reactionLine.text="";
            SetBody(140,55,22);_eventText.text="山门内外 · 地区示意。点击地点前往，赶路不耗行动。";
            var map=MakeImage(_optionHost,"LocalMapImage",Color.white);map.sprite=ArtSprite(BgArtOf(st.Player.Location));map.raycastTarget=false;
            Stretch(map.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(45,-716),new Vector2(777,-218));
            var mist=MakeImage(_optionHost,"MapMist",new Color(.93f,.91f,.80f,.54f));mist.raycastTarget=false;
            Stretch(mist.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(45,-716),new Vector2(777,-218));
            Vector2[] places={new Vector2(285,342),new Vector2(515,252),new Vector2(515,485),new Vector2(65,485),new Vector2(65,252),new Vector2(285,592)};
            foreach(int destination in new[]{1,2,3,4,5})MapPath((RectTransform)_optionHost,places[0]+new Vector2(112,26),places[destination]+new Vector2(112,26));
            int i=0;foreach(var location in AllLocs())
            {
                string id=location.Id;bool here=id==st.Player.Location;
                var go=MakeButton(_optionHost,"Travel_"+id,(here?"● ":"")+location.Name,22,()=>OnMoveTo(id),!here);
                go.GetComponent<PaperButtonSkin>().SetChosen(here);
                var point=places[i++];
                Stretch(go.GetComponent<RectTransform>(),new Vector2(0,1),new Vector2(0,1),new Vector2(point.x,-point.y-54),new Vector2(point.x+224,-point.y));
            }
            var detail=MakePanel(_optionHost,"MapDetailPanel",Paper);detail.GetComponent<Image>().raycastTarget=false;
            Stretch(detail,new Vector2(0,1),new Vector2(0,1),new Vector2(796,-716),new Vector2(1090,-218));
            MusicText(_optionHost,"MapDetailTitle","此地 · "+LocName(st.Player.Location),27,814,242,256,76);
            var hint=MusicText(_optionHost,"MapLocalHint",LocDesc(st.Player.Location)+"\n\n"+RegionalActionService.Purpose(st.Player.Location)+"\n\n选择地点便会抵达。与场景右侧人物交谈，可接取当地委托。",22,814,330,256,350);
            ScrollText(hint,(RectTransform)_optionHost,"MapDetailViewport",814,330,256,350);
            MusicText(_optionHost,"MapFooter","圆点标记为当前位置 · 示意连线不代表移动限制或距离",20,45,756,1045,52).color=GoldDim;
        }
        private static void ThemePaper(GameObject root)
        {
            if(root==null || !root.activeSelf)return;
            foreach(var text in root.GetComponentsInChildren<Text>())
                if(text.GetComponentInParent<Button>()==null)text.color=PaperInk;
        }
        private void LateUpdate()
        {
            SyncConversationFocus();
            ThemeVisibleWindows();
            RefreshNavigationSelection();
            if(_journalWindow!=null && _journalWindow.activeSelf)
                _logText.rectTransform.sizeDelta=new Vector2(0,Mathf.Max(557,_logText.preferredHeight+30));
        }
        public string RunEditorUiAcceptance()
        {
            bool before=_acceptanceSession;_acceptanceSession=true;
            try { return RunAcceptance(); } finally { _acceptanceSession=before; }
        }
        public string RunWindowsAcceptance()
        {
            var oldStore=_slots;bool oldActive=_hasActiveSlot;int oldSlot=UseSlot;_slots=new InMemorySlotStore();_hasActiveSlot=true;UseSlot=3;
            try
            {
                BeginNewSlot(3);CompleteQuestionnaireForTest();CloseDetails();_mode=UiMode.Free;RefreshAll(null);
                _saveSvc.SaveToSlot(3,_root.State,_root.Log,_slots);string before=_slots.Get(3);
                ToggleTasks();if(!_tasksWindow.activeSelf || !_dailySurface.Panel.gameObject.activeSelf)return "任务没有独立打开";
                ToggleTasks();ToggleFunctional(UiMode.Map);if(!_functionalWindow.activeSelf || _optionHost!=_activitySurface.Options)return "地图仍占用日常";
                HandlePanelEscape();if(_functionalWindow.activeSelf || _optionHost!=_dailySurface.Options)return "地图关闭未回日常";
                ToggleFunctional(UiMode.Bag);HandlePanelEscape();ToggleAttributes();OpenJournal();HandlePanelEscape();
                if(!_attributesWindow.activeSelf || _journalWindow.activeSelf)return "行迹未返回人物";HandlePanelEscape();
                _saveSvc.SaveToSlot(3,_root.State,_root.Log,_slots);if(before!=_slots.Get(3))return "打开面板改变游戏或存档状态";
                _root.State.Player.Location="qingxuan_hou";OpenPeers();if(!NearbyVisible||_peersWindow.activeSelf)return "后山人物入口未回当地名单";
                _root.State.Player.Location="qingxuan_outer";OpenPeers();if(!NearbyVisible||_peersWindow.activeSelf)return "外门人物入口未回当地名单";
                CloseDetails();_taskTab=1;if(!CurrentTaskEntries().Exists(entry=>entry.Title.Contains("断剑崖寻药")&&entry.Open!=null))return "历练未进入支线";
                _root.State.Player.Flags[ExpeditionService.Prefix+"stage"]=new FlagValue(5);
                if(CurrentTaskEntries().Exists(entry=>entry.Title.Contains("断剑崖寻药")))return "已完成历练仍列为进行中";
                _taskTab=2;if(!CurrentTaskEntries().Exists(t=>t.Title.Contains("断剑崖")))return "完成任务缺失";
                RoundTripExpedition();if(!CurrentTaskEntries().Exists(t=>t.Title.Contains("断剑崖")))return "读档丢失任务分类";
                foreach(string loc in new[]{"qingxuan_outer","qingxuan_hou","duanjianya","lingtian","danfang","xiaozhen"})
                { _root.State.Player.Location=loc;_mode=UiMode.Map;RefreshAll(null);Canvas.ForceUpdateCanvases();string error=CheckOptionsVisible();if(error!=null)return loc+":"+error; }
                Debug.Log("[独立面板验收] PASS：窗口隔离、开关零副作用、行迹返回、同门地点闸门、支线完成与读档、六地区地图");return null;
            }
            catch(Exception e){return e.ToString();}
            finally{_slots=oldStore;_hasActiveSlot=oldActive;UseSlot=oldSlot;_taskTab=0;_taskPage=0;_taskSelected=0;StartNewGame();}
        }
    }
}
