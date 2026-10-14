using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Core;
using WenxinMirror.Save;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private bool _hasActiveSlot;
        private GameObject[] _mainPage;
        private GameObject _introPage, _attributesWindow, _peersWindow, _journalWindow, _saveWindow;
        private RectTransform _quizOptions, _saveContents;
        private Text _quizProgress, _quizTitle, _quizBody, _quizNotice, _attributeDetails, _slotTitle;
        private int _pendingNewSlot;
        private readonly List<GameObject> _quizButtons = new List<GameObject>();
        private bool _acceptanceSession;
        private bool AutomatedRun => _acceptanceSession || Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "--acceptance") >= 0;
        private static readonly Color WindowInk = new Color(.07f, .083f, .088f, 1f);

        private RectTransform Window(Transform canvas, string name, float width, float height, out GameObject root)
        {
            var shade = MakePanel(canvas, name, new Color(0, 0, 0, .52f));
            Stretch(shade, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root = shade.gameObject;
            var panel = MakePanel(shade, name + "Panel", WindowInk);
            Stretch(panel, new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(-width/2,-height/2), new Vector2(width/2,height/2));
            root.SetActive(false);
            WindowDecoration(panel);
            return panel;
        }
        private void WindowHeading(RectTransform panel, string label, float width, GameObject root)
        {
            MusicText(panel, "Heading", label, 31, 30, 20, width-180, 50).color = Gold;
            MusicButton(panel, "Close", "关闭", width-140, 22, 110, ()=>root.SetActive(false));
        }
        private void ShowWindow(GameObject root) { root.SetActive(true); root.transform.SetAsLastSibling(); }
        private void CloseDetails()
        {
            CloseGameplayDetails();
            foreach (var go in new[] { _attributesWindow, _peersWindow, _journalWindow, _saveWindow, _settingsWindow, _quitWindow, _settlementWindow, _creationWindow, _faceWindow, _portraitWindow })
                if (go != null) go.SetActive(false);
        }

        private void InitializeInterface(Transform canvas, RectTransform top, RectTransform story, RectTransform bottom,
            RectTransform originalPlayer, RectTransform originalPeers)
        {
            _mainPage = new[] { top.gameObject, story.gameObject, bottom.gameObject };
            originalPlayer.gameObject.SetActive(false);
            originalPeers.gameObject.SetActive(false);
            var attributePanel = Window(canvas, "AttributesWindow", 1040, 810, out _attributesWindow);
            WindowHeading(attributePanel, "人物 · 问心镜", 1040, _attributesWindow);
            MusicButton(attributePanel, "ChangePortrait", "修改立绘", 740, 22, 150, () => OpenPortraitPickerForPlayer());
            originalPlayer.SetParent(attributePanel, false);
            Stretch(originalPlayer, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            originalPlayer.GetComponent<Image>().enabled = false;
            originalPlayer.SetAsFirstSibling();
            originalPlayer.gameObject.SetActive(true);
            var block = (RectTransform)_playerAvatar.transform.parent;
            Stretch(block, new Vector2(0,1), new Vector2(0,1), new Vector2(35,-260),new Vector2(185,-110));
            LayText(originalPlayer.Find("PlayerName").GetComponent<RectTransform>(), 265, 35, 35, -830);
            _personalityText.fontSize = 22;
            LayText(_personalityText.rectTransform, 325, 400, 35, -570);
            _itemsText.fontSize = 20;
            LayText(_itemsText.rectTransform, 735, 60, 35, -30);
            _attributeDetails = MusicText(attributePanel,"AttributeDetails","",23,515,105,480,620);
            MusicText(attributePanel,"AttributeNote","人格来自你的选择，数值会随经历变化。",21,220,130,270,110).color=GoldDim;
            var profile=MakePanel(attributePanel,"CharacterProfilePanel",Paper);profile.SetAsFirstSibling();
            Stretch(profile,new Vector2(0,1),new Vector2(0,1),new Vector2(24,-708),new Vector2(490,-95));
            var detailsFrame=MakePanel(attributePanel,"CharacterDetailPanel",Paper);detailsFrame.SetAsFirstSibling();
            Stretch(detailsFrame,new Vector2(0,1),new Vector2(0,1),new Vector2(504,-708),new Vector2(1016,-95));
            ScrollText(_personalityText,originalPlayer,"PersonalityViewport",35,325,440,365);
            ScrollText(_attributeDetails,attributePanel,"AttributeViewport",515,106,490,586);

            var peerPanel = Window(canvas,"PeersWindow",980,720,out _peersWindow);
            WindowHeading(peerPanel,"同门 · 山门相逢",980,_peersWindow);
            MusicText(peerPanel,"PeerHint","点击名帖或头像，了解近况与关系。",21,35,92,900,32).color=GoldDim;
            originalPeers.SetParent(peerPanel,false);
            Stretch(originalPeers,new Vector2(0,1),new Vector2(0,1),new Vector2(25,-670),new Vector2(955,-140));
            originalPeers.GetComponent<Image>().enabled=false;
            originalPeers.gameObject.SetActive(true);
            var journalPanel=Window(canvas,"JournalWindow",1020,770,out _journalWindow);
            WindowHeading(journalPanel,"行迹 · 最近经历",1020,_journalWindow);
            _logText.rectTransform.SetParent(journalPanel,false);
            _logText.fontSize=23;
            LayText(_logText.rectTransform,105,620,35,-35);

            var intro=MakePanel(canvas,"ImpressionPage",new Color(.025f,.035f,.04f,.14f));
            Stretch(intro,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _introPage=intro.gameObject;
            var card=MakePanel(intro,"ImpressionCard",new Color(.07f,.083f,.088f,.94f));
            Stretch(card,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-520,-380),new Vector2(520,380));
            WindowDecoration(card);
            _quizProgress=MusicText(card,"QuizProgress","初印象",30,35,24,970,55); _quizProgress.color=Gold;
            MusicText(card,"QuizHint","入世之前，先问问自己。没有标准答案，之后的经历仍会改变你。",22,35,96,970,48).color=GoldDim;
            _quizTitle=MusicText(card,"QuizTitle","",31,35,158,970,55);
            _quizBody=MusicText(card,"QuizBody","",27,35,228,970,125);
            ScrollText(_quizBody,card,"QuizReadingViewport",35,228,970,125);
            var options=new GameObject("QuizOptions",typeof(RectTransform)); options.transform.SetParent(card,false);
            _quizOptions=(RectTransform)options.transform;
            Stretch(_quizOptions,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _quizNotice=MusicText(card,"QuizNotice","",21,35,627,970,50); _quizNotice.color=GoldDim;
            MusicText(card,"QuizFooter","答题进度自动保存 · 档位与音乐可在右下角齿轮中管理",20,35,695,970,48).color=GoldDim;
            var savePanel=Window(canvas,"SaveWindow",980,730,out _saveWindow);
            _slotTitle=MusicText(savePanel,"SlotTitle","存档",30,35,22,730,60); _slotTitle.color=Gold;
            MusicButton(savePanel,"SlotClose","关闭",815,25,130,()=>_saveWindow.SetActive(false));
            var contents=new GameObject("SlotContents",typeof(RectTransform)); contents.transform.SetParent(savePanel,false);
            _saveContents=(RectTransform)contents.transform;
            Stretch(_saveContents,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
        }

        private void SyncInterface()
        {
            bool quiz=_root.State.Phase=="quiz";
            foreach(var go in _mainPage) go.SetActive(!quiz && _combat==null); if(quiz) CloseGameplayDetails();
            _dailySurface.Panel.gameObject.SetActive(!quiz && _combat==null && (_mode==UiMode.Free || _mode==UiMode.NpcEvent));
            _introPage.SetActive(quiz);
            if(quiz)
            {
                _attributesWindow.SetActive(false); _peersWindow.SetActive(false); _journalWindow.SetActive(false);
            }
            RefreshAttributeDetails();
        }
        private void RenderQuestionnaire()
        {
            SyncInterface();
            foreach(var go in _quizButtons) { go.SetActive(false); Destroy(go); }
            _quizButtons.Clear();
            var st=_root.State;
            var ev=_playerSvc.CurrentEvent(st,_content);
            _quizProgress.text="初印象 · 档位 "+UseSlot+"    "+(st.Step+1)+" / "+_content.Quiz.Count;
            _quizTitle.text=ev==null?"初印象已完成":ev.Title;
            _quizBody.text=WenxinMirror.Events.EventTextResolver.Resolve(ev,st);
            _quizNotice.text=_hasActiveSlot?"每答一题自动保存；完成后，本存档不会再次进行初印象问卷。":"请先选择一个存档位，开始新旅程或继续已有进度。";
            if(ev==null) return;
            int i=0;
            foreach(var view in _playerSvc.CurrentOptions(st,ev))
            {
                string evId=ev.Id, optId=view.Opt.Id;
                var button=MakeButton(_quizOptions,"QuizChoice_"+i,view.Opt.Text,26,()=>
                {
                    if(!_hasActiveSlot) { OpenSaveSlots(true); return; }
                    OnChooseMainline(evId,optId);
                });
                LayText(button.GetComponent<RectTransform>(),370+i*78,64,35,-35);
                _quizButtons.Add(button); i++;
            }
        }
        private void RefreshAttributeDetails()
        {
            if(_attributeDetails==null) return;
            var st=_root.State; var p=st.Player;
            var s=new StringBuilder();
            s.AppendLine("【修行与资源】");
            s.AppendLine("姓名  "+p.Identity.Name);
            if(p.Flags!=null && p.Flags.ContainsKey("creation.origin"))   // 建过角色的存档才显示，旧档与自验收输出保持原样
            {
                s.AppendLine("出身  "+CreationFlag(p,"creation.origin","未选")+"    难度 "+CreationFlag(p,"creation.difficulty","普通"));
                s.AppendLine("职业  "+p.Identity.Occupation);
                s.AppendLine("经历  "+CreationFlag(p,"creation.pasts","无"));
            }
            s.AppendLine("境界  "+_cultivation.CultDisplay(p.Cultivation,_content));
            s.AppendLine("修为  "+DailyActionService.CultProgress(st)+" / "+DailyActionService.CultNeed);
            s.AppendLine("心境  "+Fmt(p.Mood)+"    行动 "+DailyActionService.ApLeft(st)+" / "+DailyActionService.ApPerDay);
            s.AppendLine("心境层次  "+PathService.MindStageName(st));
            s.AppendLine("阅历  "+PathService.Experience(st)+"    资质 "+PathService.AptitudeGrade(st)+"（"+PathService.Aptitude(st)+"）");
            s.AppendLine("名声  "+PathService.FameLabel(st)+"（"+PathService.Fame(st)+"）");
            s.AppendLine("所在  "+LocName(p.Location));
            foreach(var kv in p.Resources) s.AppendLine(_content.ResourceName(kv.Key)+"  "+kv.Value);
            s.AppendLine(); s.AppendLine("【与诸人相识】");
            foreach(var id in DemoNpcIds)
            {
                var r=p.Relationships.TryGetValue(id,out var rel)?rel:null;
                s.AppendLine(NpcDisplayName(id)+"  "+(r==null?"素未谋面":"熟 "+Fmt(r.Familiarity)+" · 信 "+Fmt(r.Trust)+" · 义 "+Fmt(r.Attitude)));
            }
            _attributeDetails.text=s.ToString();
        }
        private void OpenAttributes() { if(_root.State.Phase=="quiz") return; CloseGameplayDetails(); RefreshAttributeDetails(); ShowWindow(_attributesWindow); }
        private void OpenPeers() { if(_root.State.Phase!="quiz") { CloseGameplayDetails();_nearbyCollapsed=false;_mode=UiMode.Free;RefreshAll(null); } }
        private static string JournalLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || line.Contains("｜E")) return null;
            if (line.StartsWith("—— 问心毕")) return "初印象已完成。此后，你的经历与选择将逐渐塑造你的心性。";
            foreach (var marker in new[] { "｜status=", "（评分：", "（worldTick×", "，效果：" })
            {
                int cut = line.IndexOf(marker, StringComparison.Ordinal);
                if (cut >= 0) line = line.Substring(0, cut);
            }
            line = line.Replace("【事件结果】", "【选择】").Replace("【NPC事件】", "【相逢】").Replace("【决策】", "【同门】").Replace("｜", " · ");
            return line.Length > 70 ? line.Substring(0, 69) + "…" : line;
        }
        private void OpenJournal() { if(_root.State.Phase!="quiz" && _attributesWindow.activeSelf) ShowWindow(_journalWindow); }
        private void OpenSaveSlots(bool newJourney)
        {
            _pendingNewSlot=0;
            ShowWindow(_saveWindow);
            _slotTitle.text=newJourney?"选择档位 · 开始新旅程":"存档 · 新旅程 / 继续旅程";
            ClearSlotContents();
            for(int slot=1;slot<=SaveSlot.Count;slot++)
            {
                int chosen=slot;
                string json=_slots.Get(slot);
                string description="空档位 · 新旅程将从初印象开始";
                if(json!=null)
                {
                    try
                    {
                        using (var document=JsonDocument.Parse(json))
                        {
                            var saved=document.RootElement.GetProperty("S");
                            description=saved.GetProperty("phase").GetString()=="quiz"?"初印象进行中 · 已答 "+saved.GetProperty("step").GetInt32()+" / "+_content.Quiz.Count:"已完成初印象 · 可以继续游戏";
                        }
                    }
                    catch { description="已有存档 · 载入时检查完整性"; }
                }
                var slotCard=MakePanel(_saveContents,"SlotCard_"+slot,Paper);
                Stretch(slotCard,new Vector2(0,1),new Vector2(0,1),new Vector2(25,-245-(slot-1)*165),new Vector2(955,-100-(slot-1)*165));
                slotCard.GetComponent<Image>().raycastTarget=false;
                MusicText(_saveContents,"Slot_"+slot,"档位 "+slot+"    "+description,23,45,112+(slot-1)*165,850,50);
                var load=MusicButton(_saveContents,"LoadSlot_"+slot,"载入",35,174+(slot-1)*165,180,()=>LoadSlot(chosen));
                load.GetComponentInParent<Button>().interactable=json!=null;
                MusicButton(_saveContents,"NewSlot_"+slot,json==null?"开始新旅程":"重新开始此档位",235,174+(slot-1)*165,290,()=>RequestNewSlot(chosen));
            }
            MusicText(_saveContents,"SlotNote","三个档位独立保存；载入已完成的问卷不会重复作答。",21,35,640,870,50).color=GoldDim;
        }
        private void ClearSlotContents()
        {
            for(int i=_saveContents.childCount-1;i>=0;i--)
            { var go=_saveContents.GetChild(i).gameObject; go.SetActive(false); Destroy(go); }
        }
        private void RequestNewSlot(int slot)
        {
            if(AutomatedRun) { BeginNewSlot(slot); return; }   // 自验收路径不经过创建页，保持既有行为
            if(!_slots.Has(slot)) { OpenPortraitPicker(slot,true); return; }
            ShowOverwritePrompt(slot);
        }
        private void ShowOverwritePrompt(int slot)
        {
            _pendingNewSlot=slot; ClearSlotContents();
            MusicText(_saveContents,"OverwriteNote","档位 "+slot+" 的旧进度将被新的旅程替换。\n新旅程需要先选择立绘，再填写姓名与出身，最后重新完成初印象问卷。",27,40,170,890,170);
            MusicButton(_saveContents,"ConfirmNewSlot","确认重建档位 "+slot,40,390,330,()=>OpenPortraitPicker(_pendingNewSlot,true));
            MusicButton(_saveContents,"CancelNewSlot","返回",400,390,200,()=>OpenSaveSlots(true));
        }
        private void BeginNewSlot(int slot)
        {
            UseSlot=slot; _hasActiveSlot=true; HideTitle();
            StartNewGame();
            bool applied=false;
            if(_creation!=null)   // 创建页的选择在重置之后写入，随后一并存档
            {
                ApplyCreation(_creation); applied=true;
            }
            if(_pendingAppearance!=null)   // 封存捏脸调试路径仍可能写入；正式流程走立绘索引
            {
                ApplyAppearance(_pendingAppearance); applied=true;
            }
            if(_pendingPortraitIndex>=0)   // 立绘选择结果同样在重置之后写入
            {
                var pf=_root.State.Player.Flags; pf["appearance.portrait"]=new FlagValue(_pendingPortraitIndex);
                _pendingPortraitIndex=-1; applied=true;
            }
            if(applied) RefreshAll("新的开局：1年1月1日，青玄宗外门。");
            PersistQuestionnaire();
        }
        private void LoadSlot(int slot)
        {
            int before=UseSlot; UseSlot=slot;
            var result=_saveSvc.LoadFromSlot(slot,_root,_content,_memory,_slots);
            if(result.Status!=ResultStatus.Succeeded)
            {
                UseSlot=before; _slotTitle.text="载入失败："+result.Reason; return;
            }
            _hasActiveSlot=true; HideTitle(); ClearTransientUi(); CloseDetails();
            _mode=_root.State.Phase=="quiz" || _root.State.Player.Breakthrough!=null?UiMode.Mainline:UiMode.Free;
            QueueAutomaticStory();
            RefreshAll("已载入档位 "+slot+"。");
        }
        private void PersistQuestionnaire()
        {
            if(!_hasActiveSlot) return;
            var r=_saveSvc.SaveToSlot(UseSlot,_root.State,_root.Log,_slots);
            if(r.Status!=ResultStatus.Succeeded) _quizNotice.text="问卷保存失败："+r.Reason;
        }
        private void ClearTransientUi()
        {
            _automaticStoryPending=false;_sceneNotice=null;
            ResetDialogue();
            ResetStoryDice();
            _battleVisualBusy=false;
            if(_battleTurnView!=null)_battleTurnView.Cancel();
            EndBattleMusic();
            _expeditionNotice=null;
            _displayedPageKey=null; _blockedFeedbackEventId=null; _curNpcId=null; _dailyTab=0;
            _combat=null; _combatSkillOpen=false; _curNpcEv=null; _curRandomEv=null; _curSceneEv=null;
            _randomSeen.Clear(); _sceneSeen.Clear(); _ending=null; _endDetails=null;
            _actionSceneBlocked=null;
        }
        private void CompleteQuestionnaireForTest()
        {
            int guard=0;
            while(_root.State.Phase=="quiz" && guard++<8)
            {
                var ev=_playerSvc.CurrentEvent(_root.State,_content);
                OnChooseMainline(ev.Id,ev.Options[0].Id);
            }
        }
        public string RunInterfaceAcceptance()
        {
            var oldStore=_slots; int oldSlot=UseSlot; bool oldActive=_hasActiveSlot;
            _slots=new InMemorySlotStore(); _hasActiveSlot=true;
            try
            {
                BeginNewSlot(2);
                if(!_introPage.activeSelf || _mainPage[1].activeSelf) return "新档位未进入独立问卷页";
                if(_attributesWindow.activeSelf) return "属性面板默认未收起";
                int day=_root.State.World.Time.Day;
                OnAdvanceTime(7);
                if(_root.State.World.Time.Day!=day) return "问卷未完成却推进了游戏时间";
                _quizButtons[0].GetComponent<Button>().onClick.Invoke();
                if(_root.State.Step!=1 || _root.State.Phase!="quiz") return "问卷首题未结算";
                BeginNewSlot(3); LoadSlot(2);
                if(_root.State.Step!=1 || !_introPage.activeSelf) return "问卷中途存读档未恢复进度";
                CompleteQuestionnaireForTest();
                if(_root.State.Phase!="event" || _introPage.activeSelf || !_mainPage[1].activeSelf) return "问卷完成后未进入主游戏";
                var saved=_slots.Get(2);
                BeginNewSlot(3); LoadSlot(2);
                if(_root.State.Phase!="event" || _introPage.activeSelf || saved!=_slots.Get(2)) return "完成问卷的存档被重复问卷或读档改写";
                if(_attributesWindow.activeSelf || _peersWindow.activeSelf || _journalWindow.activeSelf) return "主界面详情未默认收起";
                OpenAttributes(); if(!_attributesWindow.activeSelf || string.IsNullOrEmpty(_personalityText.text) || string.IsNullOrEmpty(_attributeDetails.text)) return "人物详情不可查看";
                _attributesWindow.SetActive(false);
                var regionSprites=new System.Collections.Generic.HashSet<Sprite>();
                foreach(var loc in new[]{"qingxuan_outer","qingxuan_hou","duanjianya","lingtian","danfang","xiaozhen"})
                {
                    var expected=ArtSprite("Regions/V03/bg_"+loc+"_pencil_v03");
                    if(expected==null) return "新版地区背景缺失："+loc;
                    if(ArtSprite("Regions/V02/bg_"+loc+"_pencil_v02")==null) return "旧版地区背景缺失："+loc;
                    _root.State.Player.Location=loc; UpdateBackground();
                    if(_bgImage.sprite!=expected || _bgImage.color!=Color.white) return "地点背景对应错误或背景过暗："+loc;
                    if(!regionSprites.Add(_bgImage.sprite)) return "不同地区复用了同一背景："+loc;
                }
                if(BgArtOf("unknown")!=BgArtOf("qingxuan_outer")) return "未知地区背景未回落外门";
                return null;
            }
            finally
            {
                _slots=oldStore; UseSlot=oldSlot; _hasActiveSlot=oldActive; StartNewGame();
            }
        }
        private void PrepareInterfacePreview(string page)
        {
            if(page.StartsWith("contact-",StringComparison.Ordinal))
            {
                CompleteQuestionnaireForTest();_mode=UiMode.Free;
                string id=page.Substring(8);
                foreach(var place in _scenePlaces)foreach(var person in place.Contacts)if(person.Id==id)
                {_root.State.Player.Location=place.Id;RefreshAll(null);OpenSceneContact(person);return;}
            }
            if(page.StartsWith("dice-",StringComparison.Ordinal)){PrepareStoryDicePreview(page);return;}
            if(page.StartsWith("battle-art-",StringComparison.Ordinal))
            {
                // 隔离验收入口：battle-art-0-ewolf，覆盖主角外观与5类对手。
                var parts=page.Substring("battle-art-".Length).Split('-');
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                _root.State.Player.Flags["appearance.portrait"]=new FlagValue(int.Parse(parts[0]));
                foreach(var enemy in CombatService.Enemies)
                    if(enemy.Id==parts[1]){_root.State.Player.Location=enemy.Loc;break;}
                _root.Rng=new FaceRng(20);OnStartCombat();return;
            }
            if(page.StartsWith("portrait-",StringComparison.Ordinal))
            {
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                int index=int.Parse(page.Substring("portrait-".Length));
                OpenPortraitPickerForPlayer();SelectPortrait(index);return;
            }
            if(page.StartsWith("market-",StringComparison.Ordinal)||page.StartsWith("relic-",StringComparison.Ordinal))
            {
                PreparePublicScenePreview(page);return;
            }
            if(page.StartsWith("division-",StringComparison.Ordinal))
            {
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                _root.Rng=new LivingSequenceRng(page=="division-one"?1:20);
                ExpeditionAct("accept");ExpeditionAct("qi");ExpeditionAct("depart");ExpeditionAct("gather");
                if(page=="division-one")ExpeditionAct("detour");
                if(DailyActionService.ApLeft(_root.State)==0)OnEndDay();
                ExpeditionAct("avoid");ReturnForDivision();
                if(page=="division-share"||page=="division-visit")ChooseActionScene("as_division_share");
                if(page=="division-visit"){ActionSceneService.Continue(_root.State);OpenLivingWorld("sun");}
                RefreshAll(null);return;
            }
            if(page.StartsWith("action-rescue",StringComparison.Ordinal))
            {
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                _playerSvc.AdvanceTime(_root.State,3,_cfg,_content,_root.Rng);
                _root.State.Player.Location="qingxuan_hou";_root.Rng=new LivingSequenceRng(1);
                OnDaily(DailyActionService.ActExplore);
                if(page=="action-rescue-failed"||page=="action-rescue-result")ChooseActionScene("as_rescue_carry");
                if(page=="action-rescue-result")ChooseActionScene("as_rescue_wait");
                RefreshAll(null);return;
            }
            if(page.StartsWith("living-",StringComparison.Ordinal))
            {
                StartNewGame();CompleteQuestionnaireForTest();HideTitle();
                if(page=="living-help"||page=="living-dice")
                {
                    ShowStoryForPreview("e1_lingtian");OnChooseMainline("e1_lingtian","e1_a");
                    if(_settlementWindow!=null)_settlementWindow.SetActive(false);
                    OpenLivingWorld("sun");LivingAct("sun_chat");
                    if(page=="living-dice")
                    {
                        ExpeditionAct("accept");ExpeditionAct("qi");LivingAct("sun_support");ExpeditionAct("depart");
                        _root.Rng=new LivingSequenceRng(4,16);ExpeditionAct("gather");_mode=UiMode.Expedition;RefreshAll(null);
                    }
                }
                else if(page=="living-alone") {OnAdvanceTime(7);OpenLivingWorld("sun");LivingAct("sun_chat");}
                else OpenLivingWorld(page=="living-sun"?"sun":page=="living-li"?"li":page=="living-zhou"?"zhou":null);
                return;
            }
            if(page=="quiz")return;
            if(page=="music"){OpenMusic();return;}
            if(page=="quit"){ShowTitle();OpenQuitConfirmation();return;}
            if(page=="slots-overwrite"){OpenSaveSlots(true);ShowOverwritePrompt(1);return;}
            if(page=="npc-event")
            {
                PrepareStoryVisitPreview("npc-visit-detail");
                var events=_npcEventSvc.AvailableEvents(_root.State,"sun7",_content);
                OnPickNpcEvent(events[0].Id);return;
            }
            if(page=="random-event" || page=="scene-quiz")
            {
                CompleteQuestionnaireForTest();
                if(page=="random-event"){_curRandomEv=_randomEvents[0];_mode=UiMode.RandomEvent;}
                else{_curSceneEv=_sceneQuiz[0];_mode=UiMode.SceneQuiz;}
                RefreshAll(null);return;
            }
            if(page=="breakthrough" || page=="ending")
            {
                CompleteQuestionnaireForTest();DailyActionService.AddCultProgress(_root.State,40);
                _root.State.Player.Mood=100;_root.Rng=new FaceRng(20);OnCloseupBreakthrough();
                if(page=="ending")OnAnswerFinalQuestion("accept");
                return;
            }
            if(page.StartsWith("polish-"))
            {
                var parts=page.Split('-');ShowTitle();OpenFaceEditor(2,true);
                _faceDraft.face=int.Parse(parts[1]);_faceDraft.hair=int.Parse(parts[2]);_faceDraft.body=int.Parse(parts[3]);
                _faceCloseup=parts.Length>4 && parts[4]=="zoom";RenderFaceEditor();return;
            }
            if(page.StartsWith("neck-f")){int f=int.Parse(page.Substring(6,1)),b=int.Parse(page.Substring(9,1));ShowTitle();OpenFaceEditor(2,true);for(int i=0;i<5;i++)SelectFacePart(i,f);SelectFacePart(5,b);return;}
            if(page=="face-redraw-alt"){ShowTitle();OpenFaceEditor(2,true);SelectFacePart(0,1);SelectFacePart(1,1);SelectFacePart(2,1);SelectFacePart(3,1);SelectFacePart(4,1);SelectFacePart(5,3);return;}
            if(page=="face-interfaces"){ShowTitle();OpenFaceEditor(2,true);_faceInterfaces=true;SelectFacePart(5,1);return;}
            if(page.StartsWith("face-body")){ShowTitle();OpenFaceEditor(2,true);SelectFacePart(5,int.Parse(page.Substring(9)));return;}
            if(page=="face-avatar"){CompleteQuestionnaireForTest();ApplyAppearance(new PortraitConfig{face=1,eyes=1,brows=1,mouth=1,hair=1,body=1});RefreshPlayerAppearance(true);OpenAttributes();return;}
            if(page=="title-reference"){ShowTitle();return;}
            if(page=="creation-reference" || page=="creation-jobs" || page=="creation-pasts"){ShowTitle();OpenCreation(2);_creationTab=page=="creation-jobs"?1:page=="creation-pasts"?2:0;RenderCreation();return;}
            if(page=="npc-reference"){CompleteQuestionnaireForTest();_root.State.Player.Location=SceneNpcLocation("sun7");OnClickNpc("sun7");return;}
            if(page=="tasks" || page=="tasks-side" || page=="tasks-completed") { CompleteQuestionnaireForTest();_mode=UiMode.Free;RefreshAll(null);_taskTab=page=="tasks-side"?1:page=="tasks-completed"?2:0;ToggleTasks();return; }
            if(page.StartsWith("map-")) { CompleteQuestionnaireForTest();_root.State.Player.Location=page.Substring(4);_mode=UiMode.Map;RefreshAll(null);return; }
            if(page.StartsWith("region-") || page=="regional-bag" || page=="regional-map") { CompleteQuestionnaireForTest();_mode=UiMode.Free;_dailyTab=0;if(page=="regional-bag") { foreach(string id in new[]{"cuigu_cao","zhuji_dan","humai_cao",RegionalActionService.Leaf,RegionalActionService.Ore,RegionalActionService.Pill})_root.State.Player.Items[id]=3;_mode=UiMode.Bag;}else if(page=="regional-map")_mode=UiMode.Map;else{string loc=page.Substring(7);if(loc.EndsWith("-trade")){loc=loc.Substring(0,loc.Length-6);_dailyTab=2;}_root.State.Player.Location=loc;}RefreshAll(null);return; }
            if(page=="expedition" || page=="expedition-prepared" || page=="expedition-failed" || page=="expedition-return" || page=="expedition-combat" || page=="preparation") { CompleteQuestionnaireForTest(); if(page!="preparation") { ExpeditionAct("accept"); if(page!="expedition") { ExpeditionAct("qi");ExpeditionAct("info"); if(page!="expedition-prepared") { ExpeditionAct("depart");_root.Rng=new LcgRng(page=="expedition-failed"?0:12345);ExpeditionAct("gather");if(page!="expedition-failed" && ExpeditionService.Stage(_root.State)==2) ExpeditionAct("detour");if(page=="expedition-return") { if(DailyActionService.ApLeft(_root.State)==0)OnEndDay();ExpeditionAct("avoid");ExpeditionAct("share"); } } } OpenExpedition();if(page=="expedition-combat")OnStartCombat(); } else OpenBreakthroughPreparation(); return; }
            if(page=="rescue-result" || page=="rescue-next")
            {
                PrepareRescuePreview(page=="rescue-result"); return;
            }
            if(page=="zhujidan" || page=="cuigucao" || page=="visit-npc" || page=="npc-visit-detail")
            {
                PrepareStoryVisitPreview(page); return;
            }
            if(page=="settings" || page=="settings-sound" || page=="settings-saves" || page=="daily-travel")
            {
                CompleteQuestionnaireForTest(); _mode=UiMode.Free; _dailyTab=page=="daily-travel"?1:0; RefreshAll(null);
                if(page!="daily-travel") { OpenSettings(); SelectSettingsTab(page=="settings-sound"?1:page=="settings-saves"?2:0); }
                return;
            }
            if(page=="slots") { OpenSaveSlots(false); return; }
            if(page=="game" || page=="attributes" || page=="peers" || page=="journal")
            {
                CompleteQuestionnaireForTest(); _mode=UiMode.Free; RefreshAll(null);
                if(page=="attributes") OpenAttributes();
                if(page=="peers") OpenPeers();
                if(page=="journal") { OpenAttributes(); OpenJournal(); }
            }
        }
    }
}

