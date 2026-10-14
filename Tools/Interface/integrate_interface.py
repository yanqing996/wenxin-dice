from pathlib import Path
p=Path(r'D:\Unity6_Migration\Assets\Scripts\UI\DemoGameBootstrap.cs')
s=p.read_text(encoding='utf-8')
s=s.replace('private const int UseSlot = 1;', 'private int UseSlot = 1;')
s=s.replace('_slots = new PlayerPrefsSlotStore();', '_slots = AutomatedRun ? (ISlotStore)new InMemorySlotStore() : new PlayerPrefsSlotStore();\n            _hasActiveSlot = AutomatedRun;')
s=s.replace('            StartNewGame();\n\n            // Player', '            StartNewGame();\n            if (!AutomatedRun) OpenSaveSlots(false);\n\n            // Player',1)
s=s.replace('_bgImage = MakeImage(canvasGo.transform, "ArtBackground", InkBg);','_bgImage = MakeImage(canvasGo.transform, "ArtBackground", Color.white);\n            _bgImage.raycastTarget = false;')
s=s.replace('new Vector2(370, 130), new Vector2(-430, -70)', 'new Vector2(36, 110), new Vector2(-766, -90)')
s=s.replace('var centerPanel = MakePanel(canvasGo.transform, "CenterPanel", PanelMid);','var centerPanel = MakePanel(canvasGo.transform, "CenterPanel", new Color(.055f, .065f, .07f, .84f));')
s=s.replace('Vector2.zero, new Vector2(0, 130));\n            BuildBottomButtons','Vector2.zero, new Vector2(0, 90));\n            BuildBottomButtons')
s=s.replace('            InitializeMusic(canvasGo.transform);','            InitializeInterface(canvasGo.transform, topPanel, centerPanel, bottomPanel, leftPanel, rightPanel);\n            InitializeMusic(canvasGo.transform);',1)
s=s.replace('MakeBottomButton(parent, "人物", 3f, () => { _mode = UiMode.Sheet; RefreshEventArea(); });','MakeBottomButton(parent, "人物", 3f, OpenAttributes);')
s=s.replace('MakeBottomButton(parent, "取回旧局", 7f, OnLoad);','MakeBottomButton(parent, "取回旧局", 7f, () => OpenSaveSlots(false));')
s=s.replace('MakeBottomButton(parent, "另起一局", 8f, StartNewGame);','MakeBottomButton(parent, "另起一局", 8f, () => OpenSaveSlots(true));')
s=s.replace('            MakeBottomButton(parent, "乐坊", 9f, OpenMusic);','            MakeBottomButton(parent, "乐坊", 9f, OpenMusic);\n            MakeBottomButton(parent, "同门", 10f, OpenPeers);\n            MakeBottomButton(parent, "行迹", 11f, OpenJournal);')
s=s.replace('label, 25, onClick);','label, 22, onClick);')
s=s.replace('float w = 168f, gap = 18f, left = 30f;', 'float w = 140f, gap = 16f, left = 30f;')
s=s.replace('new Vector2(x, 25), new Vector2(x + w, 105)', 'new Vector2(x, 18), new Vector2(x + w, 74)')
s=s.replace('            _root.Reset();\n            _mode = UiMode.Mainline;', '            _root.Reset();\n            ClearTransientUi();\n            CloseDetails();\n            _mode = UiMode.Mainline;',1)
s=s.replace('            _curNpcId = npcId;', '            _peersWindow.SetActive(false);\n            _curNpcId = npcId;',1)
s=s.replace('            ActionResult r = _playerSvc.ChooseOption(', '            bool answeringQuiz = _root.State.Phase == "quiz";\n            ActionResult r = _playerSvc.ChooseOption(',1)
s=s.replace('            RefreshAll(null);\n        }\n\n        /// <summary>\n        /// 筑基之问', '            RefreshAll(null);\n            if (answeringQuiz && r.Status != ResultStatus.Blocked) PersistQuestionnaire();\n        }\n\n        /// <summary>\n        /// 筑基之问',1)
s=s.replace('private void OnAdvanceTime(int days)\n        {', 'private void OnAdvanceTime(int days)\n        {\n            if (_root.State.Phase == "quiz") return;')
s=s.replace('            RefreshAll(null);\n        }\n\n        private void OnLoad()', '            RefreshAll(null);\n            if (_root.State.Phase == "quiz") _quizNotice.text = r.Status == ResultStatus.Succeeded ? "问卷进度已保存到档位 " + UseSlot : "保存失败：" + r.Reason;\n        }\n\n        private void OnLoad()',1)
s=s.replace('            _mode = UiMode.Mainline;\n            RefreshAll("已取回档位', '            ClearTransientUi();\n            CloseDetails();\n            _mode = _root.State.Phase == "quiz" || _root.State.Player.Breakthrough != null ? UiMode.Mainline : UiMode.Free;\n            RefreshAll("已取回档位',1)
s=s.replace('            RefreshLog();\n            if (resultOverride', '            RefreshLog();\n            SyncInterface();\n            if (resultOverride',1)
a=s.index('            _topText.text = t.Year')
b=s.index('\n        }',a)
s=s[:a]+'''            _topText.fontSize = 24;
            _topText.text = t.Year + "年" + t.Month + "月" + t.Day + "日"
                + "  ｜  " + LocName(p.Location)
                + "  ｜  " + _cultivation.CultDisplay(p.Cultivation, _content)
                + "  ｜  行动 " + DailyActionService.ApLeft(st) + "/" + DailyActionService.ApPerDay
                + "  ｜  灵石 " + stone + "  ｜  档位 " + UseSlot;'''+s[b:]
s=s.replace('            GameState st = _root.State;\n\n            if (_mode == UiMode.Combat)', '            GameState st = _root.State;\n            if (st.Phase == "quiz") { RenderQuestionnaire(); return; }\n\n            if (_mode == UiMode.Combat)',1)
a=s.index('            switch (locId)',s.index('private static string BgArtOf'))
b=s.index('\n        }',a)
s=s[:a]+'            return "bg_waimen"; // All current locations share the approved version-4 illustration.'+s[b:]
s=s.replace('private string CheckOptionsVisible()\n        {','private string CheckOptionsVisible()\n        {\n            if (_root.State.Phase == "quiz")\n            {\n                if (_quizButtons.Count != _playerSvc.CurrentEvent(_root.State, _content).Options.Count) return "问卷选项数量不正确";\n                foreach (var go in _quizButtons) if (!go.activeSelf) return "问卷选项不可见";\n                return null;\n            }')
# Earlier system-specific tests must now enter the world through the questionnaire.
for method in ['RunAcceptanceV08','RunAcceptanceV09','RunAcceptanceV095','RunAcceptanceV110','RunAcceptanceV120']:
    a=s.index('public string '+method+'()')
    b=s.index('                StartNewGame();',a)
    s=s[:b]+s[b:].replace('                StartNewGame();','                StartNewGame();\n                CompleteQuestionnaireForTest();',1)
# The full regression checks the dedicated page, then completes onboarding before interacting with NPCs.
a=s.index('public string RunAcceptance()')
b=s.index('                var musicFailure',a)
s=s[:b]+'''                var interfaceFailure = RunInterfaceAcceptance();
                if (interfaceFailure != null) return interfaceFailure;
'''+s[b:]
s=s.replace('                // —— 2. NPC 记住玩家', '                CompleteQuestionnaireForTest();\n\n                // —— 2. NPC 记住玩家',1)
# Screenshots may target intro, world, attributes or peers without modifying real saves.
s=s.replace('            // Optional screenshot for the built-player migration acceptance workflow.', '''            var uiArgs = Environment.GetCommandLineArgs();
            int uiPage = Array.IndexOf(uiArgs, "--ui-preview");
            if (uiPage >= 0 && uiPage + 1 < uiArgs.Length) PrepareInterfacePreview(uiArgs[uiPage + 1]);
            if (Array.IndexOf(uiArgs, "--music-player-open") >= 0) OpenMusic();
            // Optional screenshot for the built-player migration acceptance workflow.''',1)
# Full regression starts on intro independently of the screenshot preview mode.
s=s.replace('                var st = _root.State;\n\n                // —— 1. 主线选择', '                var st = _root.State;\n\n                // —— 1. 主线选择',1)
p.write_text(s,encoding='utf-8')
p=Path(r'D:\Unity6_Migration\Assets\Scripts\UI\DemoGameBootstrap.Interface.cs')
s=p.read_text(encoding='utf-8-sig').replace('using System.Text;','using System.Text;\nusing System.Text.Json;')
s=s.replace('var saved=_saveSvc.FromJson(json);\n                        description=saved.State.Phase=="quiz"?"初印象进行中 · 已答 "+saved.State.Step+" / "+_content.Quiz.Count:"已完成初印象 · 可以继续游戏";', 'using (var document=JsonDocument.Parse(json))\n                        {\n                            var saved=document.RootElement.GetProperty("S");\n                            description=saved.GetProperty("phase").GetString()=="quiz"?"初印象进行中 · 已答 "+saved.GetProperty("step").GetInt32()+" / "+_content.Quiz.Count:"已完成初印象 · 可以继续游戏";\n                        }')
p.write_text(s,encoding='utf-8')
print('Interface integration saved.')
