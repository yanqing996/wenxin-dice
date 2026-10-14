using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Save;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _sceneHubFailure;
        private IEnumerator RunSceneHubProbe()
        {
            var routine=VerifySceneHub();
            while(true)
            {
                bool next;object current=null;
                try{next=routine.MoveNext();if(next)current=routine.Current;}
                catch(Exception error){_sceneHubFailure=error.ToString();Debug.LogError("[场景自动剧情验收] "+error);break;}
                if(!next)break;yield return current;
            }
            (routine as IDisposable).Dispose();
        }
        private void RequireScene(bool condition,string message)
        {if(!condition)throw new InvalidOperationException(message);}
        private Button SceneContactButton(string name)
        {
            foreach(var button in _sceneContactChoices.GetComponentsInChildren<Button>())if(button.name==name)return button;
            throw new InvalidOperationException("当前人物按钮缺失："+name);
        }
        private IEnumerator VerifySceneHub()
        {
            var args=Environment.GetCommandLineArgs();string directory=args[Array.IndexOf(args,"--scene-hub-probe")+1];Directory.CreateDirectory(directory);
            var store=_slots;var rng=_root.Rng;bool active=_hasActiveSlot;int slot=UseSlot;
            var records=new List<string>();_slots=new InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;
            try
            {
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                var state=_root.State;_mode=UiMode.Free;
                var counting=new StorySequenceRng(20);_root.Rng=counting;
                var mapped=new HashSet<string>();
                foreach(var place in _scenePlaces)
                {
                    state.Player.Location=place.Id;RefreshAll(null);yield return null;
                    Canvas.ForceUpdateCanvases();
                    RequireScene(!_dailySurface.Panel.GetComponent<Image>().enabled,"中央日常底板仍可见");
                    RequireScene(_mainPage[0].transform.Find("HeroStatusCard/HeroMind")==null,"HUD仍显示心境");
                    RequireScene(_navigationButtons.Length==3,"导航入口没有重排");
                    foreach(var visible in _optionHost.GetComponentsInChildren<Button>())RequireScene(visible.name!="Btn_同门","重复的拜访同门按钮仍存在");
                    RequireScene(place.Contacts.Length>=1,"地区没有驻留人物："+place.Id);
                    RequireScene(CheckOptionsVisible()==null,"场景按钮超出画面："+place.Id);
                    foreach(var contact in place.Contacts)
                    {
                        var button=_optionHost.Find("NearbyViewport/NearbyContacts/SceneNpc_"+contact.Id).GetComponent<Button>();
                        RequireScene(button.transform.Find("ContactAvatar/Portrait").GetComponent<Image>().sprite!=null,"场景头像缺失："+contact.Id);
                        int ap=DailyActionService.ApLeft(state),calls=counting.Calls;
                        button.onClick.Invoke();yield return null;
                        RequireScene(SceneContactActive,"点击人物未打开对话："+contact.Id);
                        RequireScene(DailyActionService.ApLeft(state)==ap&&counting.Calls==calls,"打开委托面板消耗行动或骰子");
                        RequireScene(Math.Abs(_sceneContactWindow.transform.GetChild(0).GetComponent<RectTransform>().anchorMin.x-.5f)<.01f,"人物对话没有居中");
                        RequireScene(_sceneContactPortrait.sprite!=null,"人物交互立绘缺失："+contact.Id);
                        if(contact.Actions.Length>0)
                        {
                            CaptureBattleProbe(Path.Combine(directory,"contact-"+contact.Id+".png"));
                            SceneContactButton("SceneJobs").onClick.Invoke();yield return null;
                            foreach(var id in contact.Actions){mapped.Add(id);RequireScene(_sceneContactChoices.Find("SceneJob_"+id)!=null,"委托按钮缺失："+id);}
                            CaptureBattleProbe(Path.Combine(directory,"jobs-"+contact.Id+".png"));
                        }
                        _sceneContactWindow.SetActive(false);
                    }
                    CaptureBattleProbe(Path.Combine(directory,place.Id+".png"));
                    records.Add(place.Id+" PASS 人物立绘、居中交谈、打开零消耗、场景按钮边界");
                }
                foreach(var action in RegionalActionService.Actions)RequireScene(mapped.Contains(action.Id),"地区行动没有委托人："+action.Id);
                state.Player.Location="qingxuan_outer";_mode=UiMode.Free;RefreshAll(null);
                var elder=CurrentScenePlace.Contacts[0];OpenSceneContact(elder);
                _sceneContactStage=1;RenderSceneContact();
                int startAp=DailyActionService.ApLeft(state),startCult=DailyActionService.CultProgress(state);
                SceneJob("sect_lecture");RequireScene(SceneJobActive(state,"sect_lecture")&&DailyActionService.ApLeft(state)==startAp,"接取委托已扣行动");
                _saveSvc.SaveToSlot(3,state,_root.Log,_slots);StartNewGame();LoadSlot(3);state=_root.State;
                RequireScene(SceneJobActive(state,"sect_lecture"),"委托读档丢失");
                _taskTab=1;RequireScene(CurrentTaskEntries().Exists(entry=>entry.Title.Contains("听传功讲道")),"接取的委托未进任务页");
                OpenSceneContact(elder);SceneJob("sect_lecture");
                RequireScene(!SceneJobActive(state,"sect_lecture")&&DailyActionService.ApLeft(state)==startAp-1&&DailyActionService.CultProgress(state)==startCult+4,"执行委托结算错误");
                OpenSceneContact(elder);SceneJob("sect_lecture");state.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);
                int callsBefore=counting.Calls,cultBefore=DailyActionService.CultProgress(state);SceneJob("sect_lecture");
                RequireScene(SceneJobActive(state,"sect_lecture")&&DailyActionService.CultProgress(state)==cultBefore&&counting.Calls==callsBefore,"受阻委托改变奖励或随机数");
                _sceneContactWindow.SetActive(false);
                records.Add("接取零扣费、任务日志、读档恢复、执行一次、受阻零奖励 PASS");

                _dialogueProbe=true;
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();_mode=UiMode.Free;RefreshAll(null);
                state=_root.State;int greetingAp=DailyActionService.ApLeft(state);var greetingRng=new StorySequenceRng(20);_root.Rng=greetingRng;
                OpenSceneContact(elder);SceneContactButton("SceneTalk").onClick.Invoke();yield return null;
                RequireScene(DialogueActive&&!_dialogueHero.gameObject.activeSelf&&_dialogueNpc.gameObject.activeSelf,"办事人物交谈没有单人小立绘");
                _dialogueIndex=_dialogueLines.Count-1;RenderDialogueLine();yield return null;ValidateDialogueLayout();
                CaptureBattleProbe(Path.Combine(directory,"npc-greeting.png"));
                FinishSceneConversation();RequireScene(SceneContactActive&&_sceneContact.Id==elder.Id,"结束交谈没有回到人物菜单");
                _sceneContactWindow.SetActive(false);
                state.Player.Location=SceneNpcLocation("sun7");RefreshAll(null);yield return null;
                var peer=NearbyContacts(CurrentScenePlace,state).Find(person=>person.Npc=="sun7");OpenSceneContact(peer);yield return null;
                SceneContactButton("SceneTalk").onClick.Invoke();yield return null;
                var topic=_npcEventSvc.AvailableEvents(state,"sun7",_content)[0];
                SceneContactButton("SceneTopic_"+topic.Id).onClick.Invoke();yield return null;
                RequireScene(DialogueActive&&_mode==UiMode.NpcEvent&&!SceneContactActive,"人物话题没有进入交谈");
                _dialogueIndex=1;RenderDialogueLine();yield return null;ValidateDialogueLayout();CaptureBattleProbe(Path.Combine(directory,"npc-conversation.png"));
                _dialogueIndex=_dialogueLines.Count-1;RenderDialogueLine();yield return null;ValidateDialogueLayout();CaptureBattleProbe(Path.Combine(directory,"npc-choices.png"));
                RequireScene(DailyActionService.ApLeft(state)==greetingAp&&greetingRng.Calls==0,"人物阅读消耗行动或骰子");PauseDialogue();
                records.Add("人物圆形菜单、单人对白、中央纵排回应、交谈返回、阅读零消耗 PASS");

                StartNewGame();CompleteQuestionnaireForTest();HideTitle();_mode=UiMode.Free;state=_root.State;
                state.Player.Flags[AutomaticStoryService.CompletedDay]=new FlagValue(AutomaticStoryService.Day(state));
                RequireScene(SceneNpcLocation("sun7")=="lingtian"&&SceneNpcLocation("liqing")=="danfang","固定驻地错误");
                foreach(string id in DemoNpcIds)
                {
                    int occurrences=0;
                    foreach(var region in _scenePlaces)foreach(var person in NearbyContacts(region,state))if(person.Npc==id)occurrences++;
                    RequireScene(occurrences==1,"人物重复或消失："+id);
                }
                var sun=_scenePresence.Person("sun7");
                state.Step=1;state.Player.Flags.Remove(AutomaticStoryService.CompletedDay);
                RequireScene(SceneNpcLocation("sun7")=="qingxuan_outer","剧情孙七没有赴外门");
                RequireScene(!NearbyContacts(_scenePlaces.Find(place=>place.Id=="lingtian"),state).Exists(person=>person.Npc=="sun7"),"赴约人物仍在原驻地");
                state.Player.Location="qingxuan_outer";RefreshAll(null);yield return null;
                CaptureBattleProbe(Path.Combine(directory,"story-visitor-sun7.png"));
                OpenSceneContact(sun);yield return null;
                RequireScene(SceneContactActive&&_sceneContactChoices.Find("SceneJobs")==null,"赴约时仍提供异地药田差事");_sceneContactWindow.SetActive(false);
                _saveSvc.SaveToSlot(3,state,_root.Log,_slots);StartNewGame();LoadSlot(3);state=_root.State;
                RequireScene(SceneNpcLocation("sun7")=="qingxuan_outer","读档赴约位置丢失");
                state.Player.Location="lingtian";int absentAp=DailyActionService.ApLeft(state);OpenSceneContact(sun);
                RequireScene(!SceneContactActive&&DailyActionService.ApLeft(state)==absentAp,"原驻地还能隔空拜访");
                state.Step=2;RequireScene(SceneNpcLocation("sun7")=="lingtian","剧情结束未回驻地");
                state.Step=8;RequireScene(SceneNpcLocation("wushuang")=="danfang","npc字段为空时遗漏对话参与者");
                state.Step=10;RequireScene(SceneNpcLocation("qinxiaoman")=="xiaozhen","秦小满未到剧情地点");
                state.Step=12;RequireScene(SceneNpcLocation("zhouyan")=="duanjianya","修为不足时提前赴约");DailyActionService.AddCultProgress(state,DailyActionService.CultNeed);
                RequireScene(SceneNpcLocation("zhouyan")=="qingxuan_hou","满足剧情门槛后未赴约");
                state.Player.Flags["action_scene_v1_active"]=new FlagValue("as_expedition_division");
                RequireScene(SceneNpcLocation("sun7")=="qingxuan_outer","行动支线没有安排参与者到场");ActionSceneService.Continue(state);
                state.Player.Flags["action_scene_v1_active"]=new FlagValue("");
                RequireScene(SceneNpcLocation("sun7")=="lingtian","行动支线结束没有回驻地");
                records.Add("全地区人物唯一、固定驻地、剧情赴约/门槛/回驻地、原驻地缺席、异地差事隐藏、读档恢复、行动支线参与者 PASS");

                _sceneHubProbe=true;_dialogueProbe=true;
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();_mode=UiMode.Free;_root.Rng=new StorySequenceRng(20);
                state=_root.State;int step=state.Step;QueueAutomaticStory();
                RequireScene(!TryAutomaticStory()&&state.Step==step,"错误地点自动触发剧情");
                OnMoveTo("lingtian");RequireScene(TryAutomaticStory()&&DialogueActive&&state.Step==step,"抵达灵田没有自动剧情，或打开即推进节点");
                for(int i=0;i<3;i++){RefreshAll(null);yield return null;}
                RequireScene(state.Step==step&&((StorySequenceRng)_root.Rng).Calls==0,"重绘剧情消耗骰子或推进剧情");
                CaptureBattleProbe(Path.Combine(directory,"automatic-arrival.png"));
                PauseDialogue();RequireScene(!TryAutomaticStory()&&_mode==UiMode.Free,"暂歇后立即弹回剧情");
                OnMoveTo("lingtian");RequireScene(TryAutomaticStory(),"重新抵达无法续读");
                OnChooseMainline("e1_lingtian",_content.Events[0].Options[0].Id);
                if(_settlementWindow!=null&&_settlementWindow.activeSelf)ContinueSettlement();
                RequireScene(_mode==UiMode.Free&&state.Player.Location=="lingtian","结算返回跳转剧情或擅自传送");
                state=_root.State;RequireScene(state.Step>step,"回应没有推进剧情");
                OnMoveTo("qingxuan_outer");RequireScene(!TryAutomaticStory(),"刚结算即连弹下一段剧情");
                _saveSvc.SaveToSlot(3,state,_root.Log,_slots);StartNewGame();LoadSlot(3);
                RequireScene(!TryAutomaticStory(),"读档绕过剧情间隔");
                OnEndDay();RequireScene(TryAutomaticStory()&&DialogueActive,"翌日没有自动续接剧情");
                CaptureBattleProbe(Path.Combine(directory,"automatic-next-day.png"));
                records.Add("地点触发、打开零结算、重复刷新零骰、暂歇、重返续读、隔日续接、存读档保持间隔 PASS");
                Debug.Log("[场景自动剧情验收] PASS "+Screen.width+"x"+Screen.height);
            }
            finally
            {
                File.WriteAllLines(Path.Combine(directory,"验收.txt"),records);
                _sceneHubProbe=false;_dialogueProbe=false;ResetDialogue();
                _slots=store;UseSlot=slot;_hasActiveSlot=active;_root.Rng=rng;
            }
        }
    }
}
