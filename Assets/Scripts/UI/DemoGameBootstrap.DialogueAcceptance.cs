using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using EventSystem = UnityEngine.EventSystems.EventSystem;
using WenxinMirror.Data;
using WenxinMirror.State;
using WenxinMirror.Systems;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _dialogueFailure;
        private IEnumerator RunDialogueProbeSafe()
        {
            var routine=RunDialogueProbe();
            while(true)
            {
                bool next;object current=null;
                try{next=routine.MoveNext();if(next)current=routine.Current;}
                catch(Exception ex){_dialogueFailure=ex.ToString();Debug.LogError("[任务对话验收] "+ex);break;}
                if(!next)break;yield return current;
            }
            (routine as IDisposable).Dispose();
        }
        private void RequireDialogue(bool condition,string message)
        {if(!condition)throw new InvalidOperationException(message);}
        private void ValidateDialogueLayout()
        {
            Canvas.ForceUpdateCanvases();
            foreach(var group in _sceneFocusGroups)RequireDialogue(group.alpha==0&&!group.blocksRaycasts&&!group.interactable,"对话后方场景仍可见或可点击");
            foreach(var text in new[]{_dialogueBody,_dialogueTitle,_dialogueSpeaker,_dialogueGoal})
                if(text.gameObject.activeInHierarchy)RequireDialogue(text.preferredHeight<=text.rectTransform.rect.height+2,text.name+"文字溢出");
            foreach(var button in _dialogueWindow.GetComponentsInChildren<Button>())
            {
                var text=button.GetComponentInChildren<Text>();
                RequireDialogue(text.preferredHeight<=text.rectTransform.rect.height+2,button.name+"选项溢出："+text.text);
                var corners=new Vector3[4];button.GetComponent<RectTransform>().GetWorldCorners(corners);
                RequireDialogue(corners[0].x>=0&&corners[0].y>=0&&corners[2].x<=Screen.width+1&&corners[2].y<=Screen.height+1,button.name+"超出屏幕");
            }
        }
        private IEnumerator RunDialogueProbe()
        {
            var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"--dialogue-probe");string dir=args[at+1];Directory.CreateDirectory(dir);
            var records=new List<string>();var store=_slots;var rng=_root.Rng;bool active=_hasActiveSlot;
            _slots=new InMemorySlotStore();_hasActiveSlot=true;_dialogueProbe=true;
            try
            {
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                var st=_root.State;var counting=new StorySequenceRng(20);_root.Rng=counting;
                int ap=DailyActionService.ApLeft(st),mem=st.World.Memory.EventMemories.Count;double stones=st.Player.Resources["spiritStone"];
                foreach(var ev in _content.Events)
                {
                    RequireDialogue(ev.Guide!=null&&ev.Dialogue.Count>1,"缺少任务引导或对话 "+ev.Id);
                    ShowStoryForPreview(ev.Id);yield return null;
                    RequireDialogue(DialogueActive,"未进入对话 "+ev.Id);
                    for(int i=0;i<_dialogueLines.Count;i++)
                    {
                        _dialogueIndex=i;RenderDialogueLine();yield return null;ValidateDialogueLayout();
                        var line=_dialogueLines[i];bool speaking=!string.IsNullOrEmpty(line.Speaker)&&line.Speaker!="narrator";
                        RequireDialogue(_dialogueHero.gameObject.activeSelf==speaking,"独白仍显示主角 "+ev.Id);
                        if(speaking)
                        {
                            RequireDialogue(_dialogueHero.sprite!=null&&_dialogueNpc.sprite!=null,"对话立绘缺失 "+ev.Id);
                            RequireDialogue(_dialogueNpc.rectTransform.localScale.x==-1&&_dialogueHero.rectTransform.anchorMin==Vector2.zero&&_dialogueNpc.rectTransform.anchorMin==Vector2.right,"下角立绘或NPC镜像未应用");
                            RequireDialogue(line.Speaker=="player"?_dialogueHero.color.r>_dialogueNpc.color.r:_dialogueNpc.color.r>_dialogueHero.color.r,"说话者未高亮 "+ev.Id);
                        }
                        RequireDialogue(i==_dialogueLines.Count-1?_dialogueChoices.childCount>0:_dialogueChoices.GetComponentsInChildren<Button>().Length==0,"阅读期间提前出现选项 "+ev.Id);
                        if(ev.Id=="e1_lingtian"&&i<3||ev.Id=="e3_duanjianya"&&i==0||ev.Id=="e2_cuigucao"&&i==_dialogueLines.Count-1)
                            CaptureBattleProbe(Path.Combine(dir,ev.Id+"-"+i+".png"));
                    }
                    records.Add(ev.Id+" PASS 任务来由/目标/准备/下一步、逐句阅读、独白隐藏、高亮、选择布局");
                }
                RequireDialogue(counting.Calls==0&&DailyActionService.ApLeft(st)==ap&&st.World.Memory.EventMemories.Count==mem&&st.Player.Resources["spiritStone"]==stones,"阅读产生费用、记忆或随机数");
                _taskTab=0;var gate=CurrentTaskEntries();RequireDialogue(!StoryGateOpen(st)&&gate[0].ActionLabel=="查看修行准备","道心任务未提供准备引导");
                gate[0].Open();RequireDialogue(_mode==UiMode.Preparation&&!DialogueActive&&counting.Calls==0,"修为不足未进入准备页或提前掷骰");
                records.Add("修为门槛、任务准备入口、零提前判定 PASS");
                ShowStoryForPreview("e1_lingtian");_dialogueIndex=2;RenderDialogueLine();PauseDialogue();
                RequireDialogue(!DialogueActive&&_mode==UiMode.Free,"暂歇未退出对话");OnAdvanceStory();
                RequireDialogue(_dialogueIndex==2,"暂歇返回丢失阅读位置");
                _dialogueInputAt=Time.unscaledTime+1;AdvanceDialogue();RequireDialogue(_dialogueIndex==2,"连续输入保护失效");
                _dialogueInputAt=0;AdvanceDialogue();RequireDialogue(_dialogueIndex==3,"继续未推进一句");
                records.Add("阅读零消耗、暂歇续读、防连点 PASS");
                foreach(var ev in _content.NpcEvents)
                {
                    _curNpcId=ev.ActorId;_curNpcEv=ev;_mode=UiMode.NpcEvent;RefreshEventArea();yield return null;
                    for(int i=0;i<_dialogueLines.Count;i++){_dialogueIndex=i;RenderDialogueLine();yield return null;ValidateDialogueLayout();}
                    records.Add(ev.Id+" PASS NPC问答与选择");
                }
                foreach(var ev in _actionScenes)if(ev.Dialogue!=null)
                {
                    StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                    _root.State.Player.Flags["action_scene_v1_active"]=new FlagValue(ev.Id);
                    _root.State.Player.Flags["action_scene_v1_result_event"]=new FlagValue("");
                    _curSceneEv=ev;_mode=UiMode.SceneQuiz;RefreshAll(null);yield return null;
                    for(int i=0;i<_dialogueLines.Count;i++)
                    {
                        _dialogueIndex=i;RenderDialogueLine();yield return null;ValidateDialogueLayout();
                        if(_dialogueLines[i].Speaker=="ahe"||_dialogueLines[i].Speaker=="luping")
                        {RequireDialogue(_dialogueNpc.sprite!=null,"新增人物立绘缺失");if(i==1)CaptureBattleProbe(Path.Combine(dir,ev.Id+"-npc.png"));}
                    }
                    records.Add(ev.Id+" PASS 行动支线问答、专属人物、选择布局");
                }
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                ShowStoryForPreview("e3_duanjianya");_dialogueIndex=_dialogueLines.Count-1;RenderDialogueLine();_storyDiceProbe=true;
                yield return null;
                _dialogueInputAt=0;
                var choice=_dialogueChoices.Find("DialogueChoice_0").GetComponent<Button>();
                var hits=new List<RaycastResult>();var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,choice.transform.position)};
                EventSystem.current.RaycastAll(pointer,hits);RequireDialogue(hits.Count>0&&hits[0].gameObject.GetComponentInParent<Button>()==choice,"对话选项鼠标命中被遮挡");
                choice.onClick.Invoke();RequireDialogue(StoryDiceActive&&!DialogueActive,"选择未进入骰子层");CancelStoryDice();yield return null;
                RequireDialogue(DialogueActive&&_dialogueIndex==_dialogueLines.Count-1,"骰子取消未返回回应页");
                CaptureBattleProbe(Path.Combine(dir,"dice-cancel-return.png"));_storyDiceProbe=false;
                records.Add("真实选项命中、骰子取消返回 PASS");
                _taskTab=0;var entries=CurrentTaskEntries();RequireDialogue(entries.Count==1&&!entries[0].Title.Contains("未到达"),"主线任务提前泄露未来列表");
                PauseDialogue();ToggleTasks();yield return null;CaptureBattleProbe(Path.Combine(dir,"quest-guide.png"));
                _tasksWindow.SetActive(false);_mode=UiMode.Free;RefreshAll(null);yield return null;
                CaptureBattleProbe(Path.Combine(dir,"daily-guide.png"));
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();ShowStoryForPreview("e1_lingtian");
                _dialogueIndex=_dialogueLines.Count-1;RenderDialogueLine();yield return null;_dialogueInputAt=0;
                var first=_dialogueChoices.Find("DialogueChoice_0").GetComponent<Button>();first.onClick.Invoke();first.onClick.Invoke();
                RequireDialogue(_root.State.Step==1,"实际回应重复提交或未推进任务");
                if(_settlementWindow!=null)_settlementWindow.SetActive(false);
                OnSave();StartNewGame();LoadSlot(UseSlot);OnAdvanceStory();yield return null;
                RequireDialogue(_root.State.Step==1&&_dialogueKey=="story:e2_cuigucao"&&_dialogueIndex==0,"读档对话串页或丢失任务进度");
                RequireDialogue(_root.State.Player.Location=="qingxuan_outer","任务未引导到实际地点");
                records.Add("真实回应仅推进一次、任务读档与对话状态重建 PASS");
                _root.State.Player.Location="qingxuan_outer";VisitNpcForTest("sun7");OnPickNpcEvent("ne_sun7_xujiu");
                _dialogueIndex=_dialogueLines.Count-1;RenderDialogueLine();yield return null;_dialogueInputAt=0;
                _dialogueChoices.Find("DialogueChoice_0").GetComponent<Button>().onClick.Invoke();
                RequireDialogue(_dialogueReply&&DialogueActive,"NPC未回应所选做法");
                int afterMemory=_root.State.World.Memory.EventMemories.Count;
                for(int i=0;i<_dialogueLines.Count;i++){_dialogueIndex=i;RenderDialogueLine();yield return null;ValidateDialogueLayout();}
                RequireDialogue(afterMemory==_root.State.World.Memory.EventMemories.Count,"阅读NPC回应重复结算");
                CaptureBattleProbe(Path.Combine(dir,"npc-reply.png"));records.Add("NPC选择后逐句回应、阅读不重复结算 PASS");
                ResetDialogue();_mode=UiMode.Free;RefreshAll(null);yield return null;
                foreach(var group in _sceneFocusGroups)RequireDialogue(group.alpha==1&&group.blocksRaycasts&&group.interactable,"对话结束未恢复场景");
                SetResult("已抵 断剑崖。");yield return null;
                RequireDialogue(_sceneToast!=null&&_sceneToast.alpha>0,"通知没有显示");
                CaptureBattleProbe(Path.Combine(dir,"notice-visible.png"));
                RefreshAll(null);yield return new WaitForSecondsRealtime(4.2f);
                RequireDialogue(_sceneToast==null&&_sceneNotice==null,"通知没有按时消退或刷新延长了计时");
                RefreshAll(null);yield return null;RequireDialogue(_sceneToast==null,"过期通知在刷新后复活");
                CaptureBattleProbe(Path.Combine(dir,"notice-cleared.png"));
                OpenSceneContact(CurrentScenePlace.Contacts[0]);ShowSceneGreeting();yield return null;ValidateDialogueLayout();
                CaptureBattleProbe(Path.Combine(dir,"greeting-focus.png"));
                FinishSceneConversation();yield return null;
                RequireDialogue(SceneContactActive,"寒暄结束未返回人物菜单");
                foreach(var group in _sceneFocusGroups)RequireDialogue(group.alpha==0,"人物菜单后方场景未隐藏");
                _sceneContactWindow.SetActive(false);yield return null;
                foreach(var group in _sceneFocusGroups)RequireDialogue(group.alpha==1,"人物菜单关闭未恢复场景");
                records.Add("对话/人物菜单专注层、场景交互恢复、通知自动消退与刷新不复活 PASS");
                _dialogueProbe=false;ResetDialogue();
                string failure=RunLivingEditorSuite();RequireDialogue(failure==null,"完整回归："+failure);
                records.Add("任务聚焦、日常下一步、原完整回归 PASS");
                Debug.Log("[任务对话验收] PASS "+Screen.width+"x"+Screen.height);
            }
            finally
            {File.WriteAllLines(Path.Combine(dir,"验收.txt"),records);_dialogueProbe=false;_storyDiceProbe=false;ResetDialogue();ResetStoryDice();_slots=store;_hasActiveSlot=active;_root.Rng=rng;}
        }
    }
}
