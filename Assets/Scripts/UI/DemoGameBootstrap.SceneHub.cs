using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Data;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private List<ScenePlace> _scenePlaces;
        private ScenePresenceService _scenePresence;
        private readonly Dictionary<string,Sprite> _scenePortraits=new Dictionary<string,Sprite>();
        private Sprite ScenePortrait(SceneContact person)
        {
            if(_scenePortraits.TryGetValue(person.Portrait,out var cached))return cached;
            var original=ArtSprite(person.Portrait);
            var sprite=original;
            if(person.Portrait.StartsWith("av_scene_",StringComparison.Ordinal)||person.Id=="elder")
            {
                var texture=original.texture;
                sprite=Sprite.Create(texture,new Rect(texture.width*.28f,texture.height*.40f,texture.width*.46f,texture.height*.60f),new Vector2(.5f,.5f));
            }
            _scenePortraits.Add(person.Portrait,sprite);return sprite;
        }
        private GameObject _sceneContactWindow;
        private RectTransform _sceneContactChoices;
        private Text _sceneContactBody;
        private Image _sceneContactPortrait;
        private GameObject _sceneContactDisc, _sceneContactReading;
        private int _sceneContactStage;
        private bool _nearbyCollapsed;
        private SceneContact _sceneContact;
        private string _sceneNotice;
        private float _sceneNoticeUntil;
        private CanvasGroup _sceneToast;
        private bool _automaticStoryPending, _sceneHubProbe;
        private const string SceneJobPrefix="scene.job.";
        private bool SceneContactActive=>_sceneContactWindow!=null && _sceneContactWindow.activeSelf;
        private ScenePlace CurrentScenePlace=>_scenePlaces.Find(place=>place.Id==_root.State.Player.Location);
        private static bool SceneJobActive(GameState state,string id)=>state.Player.Flags.TryGetValue(SceneJobPrefix+id,out var flag)&&flag.AsBool();

        private void RenderSceneWorld(GameState state)
        {
            var host=(RectTransform)_optionHost;
            var place=CurrentScenePlace;
            _stageText.text=LocName(state.Player.Location);
            _eventTitle.text=RegionalActionService.Purpose(state.Player.Location);
            _eventText.text=CurrentQuestHint();
            _diceLine.text=_feedbackLine.text=_reactionLine.text="";
            var reading=_eventText.GetComponentInParent<GuofengScrollText>(true);
            if(reading!=null)reading.gameObject.SetActive(false);
            RenderNearbyContacts(host,place,state);
            int row=0;
            void Action(string id,string label,System.Action run)
            {
                var go=MakeButton(host,id,label,23,run);
                Stretch(go.GetComponent<RectTransform>(),Vector2.zero,Vector2.zero,new Vector2(28,28+row*61),new Vector2(314,80+row*61));
                go.GetComponent<PaperButtonSkin>().SetOpacity(.88f);row++;
            }
            Action("SceneEndDay","收功 · 结束一日",OnEndDay);
            Action("SceneRest","歇息片刻 · 1行动",()=>OnDaily(DailyActionService.ActRest));
            Action("SceneCultivate","打坐修炼 · 1行动",()=>OnDaily(DailyActionService.ActCultivate));
            Action("SceneWait","静候七日",()=>OnAdvanceTime(7));
            if(DailyActionService.CultReady(state)&&state.Player.Breakthrough==null)
                Action("SceneBreakthrough","闭关 · 准备筑基",OpenBreakthroughPreparation);
            if(CombatService.IsCombatZone(state.Player.Location))
                Action("SceneCombat","迎战 · "+CombatService.EnemyAt(state.Player.Location).Name,OnStartCombat);
            if(_combat!=null)Action("SceneResumeCombat","继续战斗",()=>{_mode=UiMode.Combat;RefreshEventArea();});
            var goal=MusicText(host,"SceneGoal",SceneQuestHint(),20,580,32,730,68);
            Stretch(goal.rectTransform,new Vector2(0,1),Vector2.one,new Vector2(596,-94),new Vector2(-552,-40));
            goal.color=ThemeInk;
            var paper=MakeImage(host,"GoalBacking",new Color(.95f,.96f,.91f,.74f));
            paper.sprite=QuietInkSprites.SolidPanel;paper.type=Image.Type.Sliced;
            Stretch(paper.rectTransform,new Vector2(0,1),Vector2.one,new Vector2(580,-106),new Vector2(-536,-28));paper.transform.SetSiblingIndex(goal.transform.GetSiblingIndex());
            RenderSceneNotice();
        }
        private void RenderSceneNotice()
        {
            if(_sceneToast!=null){_sceneToast.gameObject.SetActive(false);Destroy(_sceneToast.gameObject);_sceneToast=null;}
            if(string.IsNullOrEmpty(_sceneNotice)||Time.unscaledTime>=_sceneNoticeUntil)return;
            if(_sceneNotice.StartsWith("结果：",StringComparison.Ordinal)||_sceneNotice.StartsWith("新的开局",StringComparison.Ordinal))return;
            var panel=MakePanel(_dailySurface.Options,"SceneToast",Color.white);
            Stretch(panel,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(-450,54),new Vector2(450,138));
            var skin=panel.gameObject.AddComponent<GuofengPanelSkin>();skin.SetDark(true);skin.SetOpacity(.94f);
            _sceneToast=panel.gameObject.AddComponent<CanvasGroup>();_sceneToast.blocksRaycasts=false;_sceneToast.interactable=false;
            var notice=MakeText(panel,"SceneNotice",22,TextAnchor.MiddleLeft);notice.font=_bodyFont;notice.color=Ivory;
            Stretch(notice.rectTransform,Vector2.zero,Vector2.one,new Vector2(24,12),new Vector2(-24,-12));
            notice.text=_sceneNotice;
            float height=Mathf.Clamp(notice.preferredHeight+32,64,156);
            panel.sizeDelta=new Vector2(900,height);
        }
        private void UpdateSceneNotice()
        {
            if(_sceneToast==null)return;
            float remaining=_sceneNoticeUntil-Time.unscaledTime;
            _sceneToast.alpha=Mathf.Clamp01(remaining/.5f);
            if(remaining<=0){Destroy(_sceneToast.gameObject);_sceneToast=null;_sceneNotice=null;}
        }
        private string SceneQuestHint()
        {
            var state=_root.State;var story=_playerSvc.CurrentEvent(state,_content);
            if(story==null || state.Player.AcceptAns!=null)return "旅程已落定。人物、地图与任务记录仍可查看。";
            if(!StoryGateOpen(state))return "修为尚未圆满。可向人物接取委托，或在此打坐；心境详见人物页。";
            bool waiting=state.Player.Flags.TryGetValue(AutomaticStoryService.CompletedDay,out var day)&&AutomaticStoryService.Day(state)<=day.AsInt();
            return (waiting?"此事暂告一段落，明日再行。 ":"")+"线索 · "+(story.Guide?.Location==null?story.Title:LocName(story.Guide.Location)+"："+story.Title)+"  ·  J 查看详情";
        }
        private void OpenSceneContact(SceneContact person)
        {
            if(!CanOpenGameplay)return;
            if(SceneLocation(person)!=_root.State.Player.Location){SetResult(person.Name+"目前在"+LocName(SceneLocation(person))+"。");return;}
            _sceneContact=person;
            _sceneContactStage=0;
            if(_sceneContactWindow==null)
            {
                var panel=Window(_introPage.transform.parent,"SceneContactWindow",850,510,out _sceneContactWindow);
                _sceneContactWindow.GetComponent<Image>().color=new Color(0,0,0,.18f);
                panel.GetComponent<GuofengPanelSkin>().SetDark(true);panel.GetComponent<GuofengPanelSkin>().SetOpacity(0);
                for(int i=0;i<panel.childCount;i++)panel.GetChild(i).gameObject.SetActive(false);
                var disc=MakeImage(panel,"ContactDisc",new Color(.12f,.27f,.27f,1));
                disc.sprite=QuietInkSprites.Disc;disc.gameObject.AddComponent<Mask>().showMaskGraphic=true;
                Stretch(disc.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-150,-150),new Vector2(150,150));
                disc.gameObject.AddComponent<Outline>().effectColor=Gold;
                _sceneContactDisc=disc.gameObject;
                _sceneContactPortrait=MakeImage(disc.transform,"ContactPortrait",Color.white);_sceneContactPortrait.preserveAspect=true;
                Stretch(_sceneContactPortrait.rectTransform,Vector2.zero,Vector2.one,new Vector2(16,-25),new Vector2(-16,0));
                var tag=MakeImage(panel,"ContactNameplate",new Color(.035f,.12f,.13f,.95f));tag.sprite=QuietInkSprites.SolidPanel;tag.type=Image.Type.Sliced;
                Stretch(tag.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-145,-194),new Vector2(145,-136));
                var caption=MusicText(tag.transform,"ContactCaption","",24,0,0,290,58);caption.alignment=TextAnchor.MiddleCenter;caption.color=Ivory;
                _sceneContactBody=MusicText(panel,"ContactBody","",24,145,55,560,150);
                _sceneContactBody.color=Ivory;
                _sceneContactReading=ScrollText(_sceneContactBody,panel,"ContactReading",145,55,560,150).gameObject;
                var backing=MakeImage(_sceneContactReading.transform,"ReadingBacking",new Color(.04f,.13f,.14f,.93f));
                backing.sprite=QuietInkSprites.SolidPanel;backing.type=Image.Type.Sliced;
                Stretch(backing.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);backing.transform.SetAsFirstSibling();
                _sceneContactChoices=MakePanel(panel,"ContactChoices",Color.clear);
                Stretch(_sceneContactChoices,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
                _sceneContactChoices.GetComponent<Image>().raycastTarget=false;
            }
            _sceneContactPortrait.sprite=ScenePortrait(person);
            _sceneContactWindow.transform.GetChild(0).Find("ContactNameplate/ContactCaption").GetComponent<Text>().text=person.Name+" · <size=18>"+person.Role+"</size>";
            RenderSceneContact();ShowWindow(_sceneContactWindow);
        }
        private void RenderSceneContact(string message=null)
        {
            _sceneContactDisc.SetActive(_sceneContactStage==0);
            _sceneContactWindow.transform.GetChild(0).Find("ContactNameplate").gameObject.SetActive(_sceneContactStage==0);
            _sceneContactReading.SetActive(_sceneContactStage==1 || _sceneContactStage==3);
            _sceneContactBody.text=message??_sceneContact.Intro;
            if(_sceneContactStage==1)foreach(string id in _sceneContact.Actions){var action=SceneAction(id);_sceneContactBody.text+="\n"+action.Title+"："+action.Note;}
            if(_sceneContactStage==3)_sceneContactBody.text=BuildNpcDossier(_root.State.Npcs[_sceneContact.Npc],_sceneContact.Npc);
            for(int i=_sceneContactChoices.childCount-1;i>=0;i--){var child=_sceneContactChoices.GetChild(i).gameObject;child.SetActive(false);Destroy(child);}
            int index=0;
            void Choice(string name,string label,System.Action action)
            {
                int col=index%2,row=index/2;index++;
                var go=MakeButton(_sceneContactChoices,name,label,22,action);
                go.GetComponent<PaperButtonSkin>().Configure(go.GetComponent<Image>(),go.GetComponentInChildren<Text>(),go.GetComponent<Button>(),true,false,true);
                go.GetComponent<PaperButtonSkin>().SetOpacity(.95f);
                float x=_sceneContactStage==0?(col==0?18:600):145;
                float y=_sceneContactStage==0?114+row*72:(_sceneContactStage==2?90:220)+(index-1)*62;
                Stretch(go.GetComponent<RectTransform>(),new Vector2(0,1),new Vector2(0,1),new Vector2(x,-y-54),new Vector2(x+(_sceneContactStage==0?232:560),-y));
            }
            bool known=_sceneContact.Npc!=null&&_root.State.Npcs.ContainsKey(_sceneContact.Npc);
            void Stage(int stage){_sceneContactStage=stage;RenderSceneContact();}
            if(_sceneContactStage==0)
            {
                Choice("SceneTalk","交谈",()=>{if(known)Stage(2);else ShowSceneGreeting();});
                if(_sceneContact.Actions.Length>0&&_scenePresence.Home(_sceneContact)==_root.State.Player.Location)Choice("SceneJobs","委托与差事",()=>Stage(1));
                if(known)Choice("ScenePersonHistory","人物与近况",()=>Stage(3));
                if(LivingWorldService.Enabled(_root.State)&&(_sceneContact.Npc=="sun7"||_sceneContact.Npc=="liqing"||_sceneContact.Npc=="zhouyan"))
                    Choice("SceneLiving","近况与安排",()=>{_sceneContactWindow.SetActive(false);OpenLivingWorld(_sceneContact.Npc=="sun7"?"sun":_sceneContact.Npc=="liqing"?"li":"zhou");});
                if(_sceneContact.Id=="cliff_guide")Choice("SceneExpedition","断剑崖寻药",()=>{_sceneContactWindow.SetActive(false);OpenExpedition();});
                Choice("SceneContactLeave","告辞",()=>_sceneContactWindow.SetActive(false));return;
            }
            if(_sceneContactStage==1)foreach(string id in _sceneContact.Actions)
            {
                var definition=SceneAction(id);bool active=SceneJobActive(_root.State,id);
                Choice("SceneJob_"+id,(active?"执行 · ":"接取 · ")+definition.Title,()=>SceneJob(id));
            }
            if(_sceneContactStage==2)
            {
                foreach(var ev in _npcEventSvc.AvailableEvents(_root.State,_sceneContact.Npc,_content))
                {string id=ev.Id;Choice("SceneTopic_"+id,ev.Title,()=>{_sceneContactWindow.SetActive(false);_curNpcId=_sceneContact.Npc;OnPickNpcEvent(id);});}
                Choice("SceneGreeting","寒暄",ShowSceneGreeting);
            }
            Choice("SceneContactBack","返回",()=>Stage(0));
        }
        private static RegionalActionService.LocalAction SceneAction(string id)
        {
            foreach(var action in RegionalActionService.Actions)if(action.Id==id)return action;
            throw new InvalidOperationException("场景委托引用不存在："+id);
        }
        private void SceneJob(string id)
        {
            var state=_root.State;var action=SceneAction(id);
            if(SceneLocation(_sceneContact)!=state.Player.Location||action.Location!=state.Player.Location)
            {RenderSceneContact("此项事务须在"+LocName(action.Location)+"与委托人当面办理。");return;}
            if(!SceneJobActive(state,id))
            {
                state.Player.Flags[SceneJobPrefix+id]=new FlagValue(true);
                _root.Log.Add("【委托】从"+_sceneContact.Name+"接下"+action.Title);
                if(_hasActiveSlot)PersistQuestionnaire();
                RenderSceneContact("委托已记入任务。"+action.Note+"。准备好后选择「执行」。");return;
            }
            string blocked=RegionalActionService.BlockReason(state,id);
            if(blocked!=null){RenderSceneContact(blocked);return;}
            string result=RegionalActionService.Do(state,id,_root.Rng);
            state.Player.Flags[SceneJobPrefix+id]=new FlagValue(false);
            _root.Log.Add("【委托完成】"+action.Title+" · "+result);
            _sceneContactWindow.SetActive(false);_sceneNotice=result;
            if(_hasActiveSlot)PersistQuestionnaire();
            QueueAutomaticStory();RefreshAll(result);
        }
        private void AddSceneJobs(List<TaskEntry> entries)
        {
            foreach(var place in _scenePlaces)foreach(var person in place.Contacts)foreach(string id in person.Actions)
            {
                if(!SceneJobActive(_root.State,id))continue;
                var action=SceneAction(id);
                string location=SceneLocation(person);bool away=location!=place.Id;
                entries.Add(new TaskEntry{Title="委托 · "+action.Title,Detail=person.Name+" · 驻地："+LocName(place.Id)+"\n\n"+action.Note+"\n\n"+(away?"目前因事前往"+LocName(location)+"；此处事务待其回驻地后办理。":"回到委托人处选择执行；不足条件不会扣除资源。"),ActionLabel=away?"前往当前地点":"前往委托人",Open=()=>{_tasksWindow.SetActive(false);OnMoveTo(SceneLocation(person));if(SceneLocation(person)==place.Id)OpenSceneContact(person);}});
            }
        }
        private void QueueAutomaticStory(){_automaticStoryPending=true;}
        private bool TryAutomaticStory()
        {
            if(!_automaticStoryPending || (AutomatedRun&&!_sceneHubProbe) || _mode!=UiMode.Free || !CanOpenGameplay)return false;
            if(_tasksWindow.activeSelf || _attributesWindow.activeSelf || _peersWindow.activeSelf || _journalWindow.activeSelf)return false;
            _automaticStoryPending=false;
            var story=_playerSvc.CurrentEvent(_root.State,_content);
            if(!AutomaticStoryService.Ready(_root.State,story,StoryGateOpen(_root.State)))return false;
            _mode=UiMode.Mainline;RefreshAll(null);return true;
        }
    }
}
