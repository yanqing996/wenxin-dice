using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.Events;
using WenxinMirror.Save;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    /// <summary>
    /// Demo 启动引导（最小可玩 Demo 唯一入口，非核心系统）。
    /// 职责：Awake 时加载内容数据（+ V1.0 演示层注入：主线 13 / NPC 事件 12 / 随机 10 / 敌人 5）
    ///       → 组装既有冻结系统（与 Parity CheckS11 同一构造范式）
    ///       → GameRoot.Reset 新开局 → 全代码生成 UGUI（觅长生式水墨配色 + 楷体，无美术资源无动画）。
    /// 玩法闭环：主线（问心+13事件）→ 突破判定 → 筑基之问 → 结局 → 自由观察
    ///           + NPC 事件（NpcEventService，S13）+ 随机遭遇（RunEventOption 管线，V1.0）
    ///           + 时间推进（NPC 自主行动）+ 存档/读档。
    /// 本类只做 UI 编排与接线，不新增任何规则/系统/状态字段；
    /// 骰子行 / 反馈旁白 / NPC 反应 / 结局明细全部只读既有状态（表示层）。
    /// </summary>
    public sealed partial class DemoGameBootstrap : MonoBehaviour
    {
        // ── 运行核心（全部为既有冻结系统）──
        private ContentDatabase _content;
        private PrototypeConfig _cfg;
        private GameRoot _root;
        private MemorySystem _memory;
        private RelationshipSystem _relationship;
        private CultivationSystem _cultivation;
        private EventSystem _eventSys;          // V1.0：随机事件走 RunEventOption 需直接引用
        private PlayerActionService _playerSvc;
        private NpcEventService _npcEventSvc;
        private SaveService _saveSvc;
        private ISlotStore _slots;

        // ── UI ──
        private Font _font;
        private Text _topText;          // 顶栏：时间/境界/地点/心境/资源
        private Text _personalityText;  // 左栏：身份/三维/人格/心魔
        private Text _itemsText;        // 左栏：行囊（物品）
        private Image _bgImage;         // 全屏地点背景（美术可选，缺失退化为纯色）
        private Image _playerAvatar;    // 玩家头像（验收断言用）
        private readonly Dictionary<string, Image> _npcAvatars = new Dictionary<string, Image>();
        private readonly Dictionary<string, Sprite> _artCache
            = new Dictionary<string, Sprite>();   // 美术贴图缓存（含 null = 已查缺失）
        private AudioSource _bgm;       // 背景音乐源（循环）
        private string _curBgmName;     // 当前 BGM 名（避免重复切换）
        private readonly Dictionary<string, AudioClip> _sfxCache
            = new Dictionary<string, AudioClip>();   // 音效缓存（含 null = 已查缺失）
        private Text _stageText;        // 中央：阶段标签（问心问卷 / 事件 N/M / 筑基 / 结局）
        private Text _eventTitle;       // 中央：事件标题
        private Text _reactionLine;     // 中央：当前事件 NPC 的反应（只读缓存）
        private Text _eventText;        // 中央：事件正文
        private Text _diceLine;         // 中央：最近一次骰子判定
        private Text _feedbackLine;     // 中央：旁白 / 心魔低语 / 受阻
        private Text _resultText;       // 中央：最近一次结果
        private Transform _optionHost;  // 中央：选项按钮容器（手工堆叠）
        private readonly List<Text> _npcLabels = new List<Text>();  // NPC 方块下的行动摘要
        private Text _logText;          // 右栏：最近 LOG

        // ── UI 子状态（纯表示层）──
        private enum UiMode { Mainline, Free, NpcList, NpcEvent, Map, Bag, Sheet, Combat, RandomEvent, SceneQuiz, Expedition, Preparation, LivingWorld }
        private UiMode _mode = UiMode.Mainline;
        private string _curNpcId;
        private NpcEventDefinition _curNpcEv;
        private CombatState _combat;                 // V0.95 战斗态（瞬态，不入档）
        private bool _combatSkillOpen;               // 战斗页技能子页
        private List<EventDefinition> _randomEvents; // V1.0 随机事件表（演示层）
        private EventDefinition _curRandomEv;        // 当前遭遇的随机事件
        private readonly HashSet<string> _randomSeen = new HashSet<string>();   // 本次会话已遭遇（防重复）

        // ── V1.1 情境问心（Part 2 · 场景选择题，强证据；演示层）──
        private List<EventDefinition> _sceneQuiz;    // 情境问心表（演示层注入）
        private List<EventDefinition> _actionScenes;
        private EventDefinition _curSceneEv;         // 当前遭遇的情境问心
        private readonly HashSet<string> _sceneSeen = new HashSet<string>();   // 本次会话已遭遇（防重复）

        // ── 结局展示缓存（纯表示层；读档后由状态重建）──
        private EndingResult _ending;
        private List<string> _endDetails;
        private string _endRealmBefore = "炼气九层";   // Demo 玩家恒以炼气九层入门
        private double _endMoodBefore;

        private int UseSlot = 1;

        /// <summary>情境问心触发概率（演示层常量，§5.3）。</summary>
        private const double SceneQuizChance = 0.25;

        // ════════════════════════════════════════════════════════════════
        // 觅长生式配色（纯代码，零美术资源）
        // ════════════════════════════════════════════════════════════════
        private static readonly Color InkBg      = new Color(0.055f, 0.050f, 0.043f);   // 相机底色 · 玄墨
        private static readonly Color PanelTop   = new Color(0.094f, 0.086f, 0.071f);   // 顶栏
        private static readonly Color PanelSide  = new Color(0.110f, 0.102f, 0.086f, 0.97f);
        private static readonly Color PanelMid   = new Color(0.071f, 0.066f, 0.055f, 0.94f);
        private static readonly Color Gold        = new Color(0.788f, 0.663f, 0.349f);   // #c9a959 标题金
        private static readonly Color GoldDim     = new Color(0.620f, 0.520f, 0.300f);
        private static readonly Color Ivory       = new Color(0.910f, 0.863f, 0.753f);   // #e8dcc0 正文米色
        private static readonly Color Dim         = new Color(0.478f, 0.459f, 0.416f);   // #7a756a 次要
        private static readonly Color DiceGold    = new Color(0.847f, 0.706f, 0.416f);   // #d8b46a 骰面金
        private static readonly Color WhisperRed  = new Color(0.627f, 0.361f, 0.361f);   // #a05c5c 心魔赤
        private static readonly Color MirrorJade  = new Color(0.604f, 0.663f, 0.608f);   // #9aa99b 镜面青
        private static readonly Color BtnBg        = new Color(0.165f, 0.137f, 0.098f);
        private static readonly Color BtnGold      = new Color(0.855f, 0.780f, 0.580f);

        // ════════════════════════════════════════════════════════════════
        // 启动
        // ════════════════════════════════════════════════════════════════

        private void Awake()
        {
            // 楷体优先（觅长生式书卷气），系统无楷体时逐级回退
            _font = Font.CreateDynamicFontFromOSFont(
                new[] { "KaiTi", "楷体", "STKaiti", "SimKai", "Microsoft YaHei UI", "Microsoft YaHei", "SimHei" }, 28);
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Camera cam = Camera.main;
            if (cam != null) cam.backgroundColor = InkBg;

            LoadContentAndSystems();
            BuildUi();
            StartNewGame();
            if (!AutomatedRun) ShowTitle();   // 启动即停在标题页；自验收路径保持原样
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--startup-smoke")>=0) StartCoroutine(StartupSmokeRunner());

            // Player 构建产物自验收模式：WenxinMirror.exe --acceptance
            if (!Application.isEditor
                && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--acceptance") >= 0)
            {
                Application.runInBackground = true; // Keep automated acceptance running in hidden windows.
                StartCoroutine(PlayerAcceptanceRunner());
            }
        }

        /// <summary>Player 自验收：跑主流程验收钩子，PASS 退出码 0 / FAIL 退出码 1（PLAY PASS 证据）。</summary>
        private System.Collections.IEnumerator PlayerAcceptanceRunner()
        {
            yield return new WaitForSeconds(2f);   // 等首帧 UI 稳定
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--scene-hub-probe")>=0)
            {yield return RunSceneHubProbe();Application.Quit(_sceneHubFailure==null?0:1);yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--dialogue-probe")>=0)
            {yield return RunDialogueProbeSafe();Application.Quit(_dialogueFailure==null?0:1);yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--story-dice-probe")>=0)
            {yield return RunStoryDiceProbeSafe();if(_storyDiceFailure!=null)Debug.LogError("[剧情骰子验收] FAIL："+_storyDiceFailure);Application.Quit(_storyDiceFailure==null?0:1);yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--battle-animation-probe")>=0)
            {
                yield return RunBattleTurnProbe();
                if(_battleProbeFailure!=null)Debug.LogError("[战斗回合动画验收] FAIL："+_battleProbeFailure);
                Application.Quit(_battleProbeFailure==null?0:1);yield break;
            }
            if(TryRunExpeditionResumeProbe(out var resumeError)) { if(resumeError!=null)Debug.LogError(resumeError);Application.Quit(resumeError==null?0:1);yield break; }
            bool captureOnly=Array.IndexOf(Environment.GetCommandLineArgs(),"--capture-only")>=0;
            if(!captureOnly)
            {
            yield return VerifySettingsDisplay();
            if(_settingsDisplayFailure!=null) { Debug.LogError(_settingsDisplayFailure); Application.Quit(1); yield break; }
            yield return VerifyMusicPlayback();
            if (_musicPlaybackFailure != null)
            {
                Debug.LogError("[音乐验收] FAIL：" + _musicPlaybackFailure);
                Application.Quit(1);
                yield break;
            }
            }
            var uiArgs = Environment.GetCommandLineArgs();
            int uiPage = Array.IndexOf(uiArgs, "--ui-preview");
            if (uiPage >= 0 && uiPage + 1 < uiArgs.Length) PrepareInterfacePreview(uiArgs[uiPage + 1]);
            if (Array.IndexOf(uiArgs, "--music-player-open") >= 0) OpenMusic();
            // Optional screenshot for the built-player migration acceptance workflow.
            var acceptanceArgs = System.Environment.GetCommandLineArgs();
            int screenshotArg = System.Array.IndexOf(acceptanceArgs, "--acceptance-screenshot");
            if (screenshotArg >= 0 && screenshotArg + 1 < acceptanceArgs.Length)
            {
                string screenshotPath = Path.GetFullPath(acceptanceArgs[screenshotArg + 1]);
                Directory.CreateDirectory(Path.GetDirectoryName(screenshotPath));
                // Render to a texture so visual acceptance also works with a hidden window.
                Camera screenshotCamera = Camera.main;
                if (screenshotCamera == null) throw new System.InvalidOperationException("Screenshot camera missing");
                var capture = new RenderTexture(Screen.width, Screen.height, 24);
                capture.Create();
                var oldTarget = screenshotCamera.targetTexture;
                var oldActive = RenderTexture.active;
                var canvases = FindObjectsByType<Canvas>();
                var oldModes = new RenderMode[canvases.Length];
                var oldCameras = new Camera[canvases.Length];
                var oldDistances = new float[canvases.Length];
                screenshotCamera.targetTexture = capture;
                for (int i = 0; i < canvases.Length; i++)
                {
                    oldModes[i] = canvases[i].renderMode;
                    oldCameras[i] = canvases[i].worldCamera;
                    oldDistances[i] = canvases[i].planeDistance;
                    if (oldModes[i] == RenderMode.ScreenSpaceOverlay)
                    {
                        canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                        canvases[i].worldCamera = screenshotCamera;
                        canvases[i].planeDistance = screenshotCamera.nearClipPlane + 1f;
                    }
                }
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                screenshotCamera.Render();
                RenderTexture.active = capture;
                var image = new Texture2D(capture.width, capture.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, capture.width, capture.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(screenshotPath, image.EncodeToPNG());
                Destroy(image);
                screenshotCamera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = oldModes[i];
                    canvases[i].worldCamera = oldCameras[i];
                    canvases[i].planeDistance = oldDistances[i];
                }
                capture.Release();
                Destroy(capture);
                Canvas.ForceUpdateCanvases();
                Debug.Log("[Player截图] " + screenshotPath);
            }
            yield return MeasurePlayerPerformance();
            if(captureOnly)
            {
                string visualError=CheckOptionsVisible();
                Debug.Log("[Player视觉验收] "+(visualError==null?"PASS：当前页面实际布局与截图；本次未重复主流程、显示超时和音频专项":"FAIL："+visualError));
                Application.Quit(visualError==null?0:1);yield break;
            }
            string err = Array.IndexOf(acceptanceArgs,"--living-acceptance")>=0 ? RunLivingEditorSuite() : RunAcceptance();
            Debug.Log("[Player验收] " + (err == null
                ? "PASS：进入→选择→人格变化→NPC 记忆→时间推进→NPC 行动→再互动→保存→读取→继续 全流程通过"
                : "FAIL：" + err));
            Application.Quit(err == null ? 0 : 1);
        }

        /// <summary>加载 Assets/Data（编辑器路径），打包构建时回退 StreamingAssets/Data。</summary>
        private void LoadContentAndSystems()
        {
            string dataDir = Path.Combine(Application.dataPath, "Data");
            if (!Directory.Exists(dataDir))
                dataDir = Path.Combine(Application.streamingAssetsPath, "Data");
            _content = ContentDatabase.LoadFromDataDirectory(dataDir);
            InjectDemoContent(dataDir);   // V1.0：演示层内容注入（主线 13 / NPC 事件 12 / 随机 10）
            _scenePlaces=JsonSerializer.Deserialize<List<ScenePlace>>(File.ReadAllText(Path.Combine(dataDir,"Scenes/region-contacts.json")),ContentDatabase.JsonOptions);
            _scenePresence=new ScenePresenceService(_scenePlaces);
            _cfg = _content.Config;

            // —— 系统组装（与 Parity CheckS11 同一范式，0 新增系统）——
            _memory = new MemorySystem();
            _relationship = new RelationshipSystem(_memory);
            var personality = new PersonalitySystem();
            _cultivation = new CultivationSystem(_memory);
            var npcReaction = new NpcReactionSystem();
            var dice = new DiceSystem();

            var appliers = new EffectApplierRegistry();
            appliers.Register(new EvidenceApplier(personality));
            appliers.Register(new FlagApplier());
            appliers.Register(new MoodApplier());
            appliers.Register(new ResourceApplier());
            appliers.Register(new ItemApplier());
            appliers.Register(new LocationApplier());
            appliers.Register(new CultivationApplier(_cultivation));
            appliers.Register(new RealmApplier(_cultivation));

            var checks = new CheckRegistry();
            checks.Register("breakthrough", new BreakthroughCheckRunner(_cultivation));

            var ctxProviders = new ContextProviderRegistry();
            ctxProviders.Register("fn:e2_a.ctxFn", new E2ACtxProvider());

            _root = new GameRoot(null, _cfg, _content, new LcgRng(LcgRng.PlayerFullRunSeed));

            var eventSystem = new EventSystem(appliers, checks, _memory, _relationship,
                npcReaction, _cultivation, dice, ctxProviders, _root.Log);
            _eventSys = eventSystem;   // V1.0：随机事件管线复用同一实例（统一掷骰流）
            var worldTick = new WorldTickSystem(_root.Log);

            _playerSvc = new PlayerActionService(eventSystem, worldTick, personality, _cultivation, _root.Log);
            _npcEventSvc = new NpcEventService(_memory, _relationship, _root.Log);
            _saveSvc = new SaveService();
            _slots = AutomatedRun ? (ISlotStore)new InMemorySlotStore() : new PlayerPrefsSlotStore();
            _hasActiveSlot = AutomatedRun;
        }

        // ── V1.0 演示层内容注入 ──────────────────────────────────────
        // mainline-extra / npc-extra / random-events 三表为纯新增内容（不在 S3 Export 八表内，
        // Parity 工程 LoadFromDataDirectory 不加载它们 → 冻结断言（Events==5、AvailableEvents 口径）零影响。
        // 注入方式：重建 ContentDatabase（Events/NpcEvents 追加至运行时表尾），核心对象原样复用。

        private void InjectDemoContent(string dataDir)
        {
            string evDir = Path.Combine(dataDir, "Events");
            List<EventDefinition> mainline = LoadExtraList<EventDefinition>(Path.Combine(evDir, "mainline-extra.json"));
            _randomEvents = LoadExtraList<EventDefinition>(Path.Combine(evDir, "random-events.json"));
            _sceneQuiz = LoadExtraList<EventDefinition>(Path.Combine(evDir, "scene-quiz.json"));
            _actionScenes = LoadExtraList<EventDefinition>(Path.Combine(evDir, "action-scenes.json"));
            List<NpcEventDefinition> npcExtra = LoadExtraList<NpcEventDefinition>(Path.Combine(evDir, "npc-extra.json"));

            if (mainline.Count == 0 && npcExtra.Count == 0
                && (_randomEvents == null || _randomEvents.Count == 0)
                && (_sceneQuiz == null || _sceneQuiz.Count == 0))
                return;   // 演示层内容缺失 → 退化为 V0.95 形态，核心内容不受影响

            var events = new List<EventDefinition>(baseCount(_content.Events) + mainline.Count);
            foreach (var e in _content.Events) events.Add(e);
            events.AddRange(mainline);

            var npcEvents = new List<NpcEventDefinition>(baseCount(_content.NpcEvents) + npcExtra.Count);
            foreach (var e in _content.NpcEvents) npcEvents.Add(e);
            npcEvents.AddRange(npcExtra);

            _content = new ContentDatabase(events, _content.Quiz, _content.Realms, _content.Resources,
                _content.Items, _content.Locations, _content.PlayerInit, _content.NpcInit,
                _content.Config, npcEvents, _content.LivingWorld);
        }

        private static int baseCount<T>(IReadOnlyList<T> list) { return list == null ? 0 : list.Count; }

        /// <summary>读演示层内容表：缺失/损坏返回空表（不阻断启动；核心表不受影响）。</summary>
        private static List<T> LoadExtraList<T>(string path)
        {
            try
            {
                if (!File.Exists(path)) return new List<T>();
                return JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), ContentDatabase.JsonOptions)
                       ?? new List<T>();
            }
            catch (Exception)
            {
                return new List<T>();
            }
        }

        // ════════════════════════════════════════════════════════════════
        // UI 构建（全代码生成：水墨配色 + 楷体；无美术/无动画）
        // ════════════════════════════════════════════════════════════════

        private void BuildUi()
        {
            // EventSystem（UGUI 输入，非本工程 EventSystem——UnityEngine 同名物，用全名）
            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var esGo = new GameObject("UGUIEventSystem");
                esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            var canvasGo = new GameObject("DemoCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // —— 全屏地点背景（最先创建 → 渲染在最底层；美术缺失时纯色透出）——
            _bgImage = MakeImage(canvasGo.transform, "ArtBackground", Color.white);
            _bgImage.raycastTarget = false;
            Stretch(_bgImage.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // 背景贴图由 StartNewGame→RefreshAll→UpdateBackground 落地（此处 State 尚未创建）

            // —— 顶栏（题名 + 时间/境界/地点/心境/资源）——
            var topPanel = MakePanel(canvasGo.transform, "TopBar", PanelTop);
            Stretch(topPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), Vector2.zero);
            var brand = MakeText(topPanel, "Brand", 26, TextAnchor.MiddleLeft);
            brand.text = "「问心骰」";
            brand.color = Gold;
            Stretch(brand.rectTransform, new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(24, 0), new Vector2(168, 0));
            var motto = MakeText(topPanel, "Motto", 17, TextAnchor.MiddleLeft);
            motto.text = "观其行·知其心";
            motto.color = GoldDim;
            Stretch(motto.rectTransform, new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(178, 0), new Vector2(306, 0));
            _topText = MakeText(topPanel, "TopText", 26, TextAnchor.MiddleLeft);
            _topText.color = Ivory;
            Stretch(_topText.rectTransform, new Vector2(0, 0), new Vector2(1, 1),
                new Vector2(320, 0), new Vector2(-24, 0));

            // —— 左栏：玩家方块 + 身份/三维 + 人格/心魔 + 行囊 ——
            var leftPanel = MakePanel(canvasGo.transform, "LeftPanel", PanelSide);
            Stretch(leftPanel, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 130), new Vector2(370, -70));
            BuildPlayerBlock(leftPanel);
            _personalityText = MakeText(leftPanel, "PersonalityText", 24, TextAnchor.UpperLeft);
            _personalityText.color = Ivory;
            Stretch(_personalityText.rectTransform, new Vector2(0, 0), new Vector2(1, 1),
                new Vector2(22, 150), new Vector2(-22, -270));
            _itemsText = MakeText(leftPanel, "ItemsText", 22, TextAnchor.UpperLeft);
            _itemsText.color = GoldDim;
            Stretch(_itemsText.rectTransform, new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(22, 30), new Vector2(-22, 120));

            // —— 中央：事件区 ——
            var centerPanel = MakePanel(canvasGo.transform, "CenterPanel", new Color(.055f, .065f, .07f, .84f));
            Stretch(centerPanel, new Vector2(0, 0), new Vector2(1, 1), new Vector2(36, 110), new Vector2(-766, -90));

            _stageText = MakeText(centerPanel, "StageText", 21, TextAnchor.UpperCenter);
            _stageText.color = GoldDim;
            LayText(_stageText.rectTransform, 18, 36, 60, -60);

            _eventTitle = MakeText(centerPanel, "EventTitle", 36, TextAnchor.UpperCenter);
            _eventTitle.color = Gold;
            LayText(_eventTitle.rectTransform, 58, 74, 30, -30);

            _reactionLine = MakeText(centerPanel, "ReactionLine", 24, TextAnchor.UpperLeft);
            _reactionLine.color = MirrorJade;
            _reactionLine.text = "";
            LayText(_reactionLine.rectTransform, 136, 68, 40, -40);

            _eventText = MakeText(centerPanel, "EventText", 26, TextAnchor.UpperLeft);
            _eventText.color = Ivory;
            LayText(_eventText.rectTransform, 208, 276, 40, -40);

            _diceLine = MakeText(centerPanel, "DiceLine", 25, TextAnchor.UpperLeft);
            _diceLine.color = DiceGold;
            _diceLine.text = "";
            LayText(_diceLine.rectTransform, 490, 84, 40, -40);

            _feedbackLine = MakeText(centerPanel, "FeedbackLine", 24, TextAnchor.UpperLeft);
            _feedbackLine.text = "";
            LayText(_feedbackLine.rectTransform, 576, 84, 40, -40);

            var optionHost = new GameObject("OptionHost", typeof(RectTransform));
            optionHost.transform.SetParent(centerPanel, false);
            _optionHost = optionHost.transform;
            // 选项按钮以中心区顶部为锚手工堆叠，宿主必须铺满整个中心区
            Stretch((RectTransform)_optionHost, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _resultText = MakeText(centerPanel, "ResultText", 26, TextAnchor.LowerLeft);
            _resultText.color = new Color(0.93f, 0.85f, 0.62f);
            Stretch(_resultText.rectTransform, new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(30, 16), new Vector2(-30, 66));

            // —— 右栏：NPC 方块 + 行迹 ——
            var rightPanel = MakePanel(canvasGo.transform, "RightPanel", PanelSide);
            Stretch(rightPanel, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-430, 130), new Vector2(0, -70));
            BuildNpcBlocks(rightPanel);
            _logText = MakeText(rightPanel, "LogText", 21, TextAnchor.UpperLeft);
            _logText.color = new Color(0.68f, 0.73f, 0.66f);
            Stretch(_logText.rectTransform, new Vector2(0, 0), new Vector2(1, 1),
                new Vector2(18, 18), new Vector2(-16, -336));

            // —— 底栏：操作按钮 ——
            var bottomPanel = MakePanel(canvasGo.transform, "NavigationRail", Color.clear);
            Stretch(bottomPanel,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            bottomPanel.GetComponent<Image>().raycastTarget=false;
            BuildBottomButtons(bottomPanel);

            InitializeInterface(canvasGo.transform, topPanel, centerPanel, bottomPanel, leftPanel, rightPanel);
            InitializeMusic(canvasGo.transform);
            InitializeSettings(canvasGo.transform);
            InitializeFunctionalWindows(canvasGo.transform, centerPanel);
            BuildReferenceHud(topPanel);
            BuildCreationScreen(canvasGo.transform);
            BuildFaceEditor(canvasGo.transform);    // 捏脸页（已封存：仅供调试页与自验收入口打开）
            BuildPortraitPicker(canvasGo.transform); // 立绘选择页（新档与修改立绘的正式入口）
            BuildTitleScreen(canvasGo.transform);   // 标题页最后创建 → 渲染在最上层
            // StartNewGame → RefreshAll 在状态初始化后组合主角头像。
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--music-player-open") >= 0) OpenMusic();
        }

        private void PlayBgm(string name)
        {
            if (_bgm == null) return;
            if(name=="bgm_battle")BeginBattleMusic();else EndBattleMusic();
        }
        /// <summary>播一声 UI 音效（缺失静默跳过）。</summary>
        private void PlaySfx(string name)
        {
            AudioClip c;
            if (!_sfxCache.TryGetValue(name, out c))
            {
                c = Resources.Load<AudioClip>("Audio/" + name);
                _sfxCache[name] = c;
            }
            if (c == null) return;
            if (_uiSfx == null) InitializeUiAudio();
            if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
            _uiSfx.PlayOneShot(c, _sfxVolume);
            _lastUiSound = name; _uiSoundCount++;
        }

        /// <summary>玩家方块（青玉占位块）+ 头像 + 名字。</summary>
        private void BuildPlayerBlock(RectTransform parent)
        {
            var block = MakeColorBlock(parent, "PlayerBlock", new Color(0.33f, 0.53f, 0.50f));
            Stretch(block, new Vector2(0, 1), new Vector2(0, 1), new Vector2(125, -220), new Vector2(245, -100));
            var av = MakeImage(block.transform, "PlayerAvatar", Color.white);
            Stretch(av.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            av.sprite = ArtSprite(PortraitSpriteName(0));   // 构建期用默认立绘，状态就绪后由 RefreshPlayerPortrait 按存档刷新
            av.preserveAspect = true;
            _playerAvatar = av;
            // 主角头像改用整图立绘（2026-10-12）；捏脸 DIY 组合封存，调试页仍可打开。
            RegisterPlayerPortraitImage(av, true);
            var name = MakeText(parent, "PlayerName", 25, TextAnchor.MiddleCenter);
            name.text = "你";
            name.color = Ivory;
            Stretch(name.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(100, -254), new Vector2(270, -222));
        }

        private static readonly string[] DemoNpcIds = { "sun7", "liqing", "chenmo", "zhouyan", "wushuang", "qinxiaoman" };
        private static readonly Color[] DemoNpcColors =
        {
            new Color(0.55f, 0.40f, 0.22f),   // 孙七 · 琥珀
            new Color(0.32f, 0.47f, 0.35f),   // 李青 · 苍青
            new Color(0.42f, 0.32f, 0.47f),   // 陈墨 · 黛紫
            new Color(0.30f, 0.38f, 0.48f),   // 周砚 · 黛青（内门）
            new Color(0.52f, 0.36f, 0.30f),   // 吴霜 · 暖赭
            new Color(0.40f, 0.47f, 0.28f)    // 秦小满 · 苔绿
        };

        /// <summary>六个 NPC 色块（2 行 3 列）+ 名字 + 两行摘要；点方块进入互动。</summary>
        private void BuildNpcBlocks(RectTransform parent)
        {
            for (int i = 0; i < DemoNpcIds.Length; i++)
            {
                string npcId = DemoNpcIds[i];
                int col = i % 3, row = i / 3;
                float x0 = 14 + col * 300;
                float blockTop = -18f-row*260;
                float blockBot = blockTop - 112f;
                float nameTop = blockBot - 12f, nameBot = nameTop - 34f;
                float sumTop = nameBot - 8f, sumBot = sumTop - 65f;
                var card=MakePanel(parent,"PeerCard_"+npcId,Paper);
                Stretch(card,new Vector2(0,1),new Vector2(0,1),new Vector2(x0,-244-row*260),new Vector2(x0+280,-row*260));
                var cardButton=card.gameObject.AddComponent<Button>();
                cardButton.onClick.AddListener(()=>{PlaySfx("ui_click");OnClickNpc(npcId);});

                var block = MakeColorBlock(parent, "NpcBlock_" + npcId, DemoNpcColors[i]);
                block.GetComponent<Image>().enabled=false;
                Stretch(block, new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(x0+84, blockBot), new Vector2(x0 + 196, blockTop));
                var av = MakeImage(block.transform, "NpcAvatar_" + npcId, Color.white);
                Stretch(av.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                av.sprite = ArtSprite("av_" + npcId);
                av.preserveAspect = true;
                _npcAvatars[npcId] = av;
                av.enabled = false;   // 占位底图保持禁用，立绘由 NpcAppearance 新建子层显示
                NpcAppearance(av.transform,npcId,true);
                var btn = block.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() => { PlaySfx("ui_click"); OnClickNpc(npcId); });

                var nm = MakeText(parent, "NpcName_" + npcId, 25, TextAnchor.MiddleCenter);
                nm.color = Gold;
                // 名字静态不变，创建时直接落地
                nm.text = NpcDisplayName(npcId);
                Stretch(nm.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(x0+10, nameBot), new Vector2(x0+270, nameTop));

                var lb = MakeText(parent, "NpcLabel_" + npcId, 18, TextAnchor.UpperCenter);
                lb.color = new Color(0.72f, 0.74f, 0.68f);
                Stretch(lb.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(x0+12, sumBot), new Vector2(x0+268, sumTop));
                _npcLabels.Add(lb);
            }
        }

        private string NpcDisplayName(string npcId)
        {
            foreach (var init in _content.NpcInit)
            {
                if (init.Id == npcId)
                    return init.Identity != null ? init.Identity.Name : npcId;
            }
            return npcId;
        }

        private void BuildBottomButtons(RectTransform parent)
        {
            MakeBottomButton(parent,"背包 · B",0,()=>ToggleFunctional(UiMode.Bag));
            MakeBottomButton(parent,"任务 · J",1,ToggleTasks);
            MakeBottomButton(parent,"地图 · M",2,()=>ToggleFunctional(UiMode.Map));
        }
        private void MakeBottomButton(RectTransform parent, string label, float slot, Action onClick)
        {
            string caption=label.Split(' ')[0];
            var go=MakeButton(parent,"Btn_"+label,caption,26,()=> { if(_combat!=null) { _mode=UiMode.Combat;RefreshEventArea();return; } onClick(); });
            if(slot<2)Stretch(go.GetComponent<RectTransform>(),new Vector2(0,1),new Vector2(0,1),new Vector2(464,-100-slot*80),new Vector2(536,-28-slot*80));
            else Stretch(go.GetComponent<RectTransform>(),new Vector2(1,0),new Vector2(1,0),new Vector2(-224,28),new Vector2(-136,116));
            go.GetComponent<PaperButtonSkin>().SetRound();
            var captionText=go.GetComponentInChildren<Text>();captionText.fontSize=23;
            Stretch(captionText.rectTransform,Vector2.zero,Vector2.one,new Vector2(6,6),new Vector2(-6,-6));
            _navigationButtons[(int)slot]=go.GetComponent<Button>();
        }
        // ════════════════════════════════════════════════════════════════
        // 交互流程
        // ════════════════════════════════════════════════════════════════

        private void StartNewGame()
        {
            _root.Reset();
            LivingWorldService.Initialize(_root.State,_cfg,_content.LivingWorld);
            ClearTransientUi();
            CloseDetails();
            _mode = UiMode.Mainline;
            _ending = null;
            _endDetails = null;
            RefreshAll("新的开局：1年1月1日，青玄宗外门。");
        }

        private void OnClickNpc(string npcId)
        {
            if (string.IsNullOrEmpty(npcId) || !_root.State.Npcs.ContainsKey(npcId)) { OpenPeers(); return; }
            if(SceneNpcLocation(npcId)!=_root.State.Player.Location){SetResult("请前往"+LocName(SceneNpcLocation(npcId))+"与其相见。");return;}
            _peersWindow.SetActive(false);
            _curNpcId = npcId;
            if(LivingWorldService.Enabled(_root.State)&&(npcId=="sun7"||npcId=="liqing"||npcId=="zhouyan"))
                LivingWorldService.Act(_root.State,(npcId=="sun7"?"sun":npcId=="liqing"?"li":"zhou")+"_chat",_cfg,_content,_memory,_relationship);
            _mode = UiMode.NpcList;
            RefreshEventArea();
        }

        private void OnPickNpcEvent(string evId)
        {
            _curNpcEv = _npcEventSvc.FindEvent(_content, evId);
            if (_curNpcEv == null) return;
            _mode = UiMode.NpcEvent;
            RefreshEventArea();
        }

        /// <summary>主线事件选项。</summary>
        private void OnChooseMainline(string evId, string optId)
        {
            if(TryStoryDice(_playerSvc.CurrentEvent(_root.State,_content),optId,()=>OnChooseMainline(evId,optId)))return;
            bool answeringQuiz = _root.State.Phase == "quiz";
            var resolvedEvent = _playerSvc.CurrentEvent(_root.State, _content);
            string chosenText = "";
            if (resolvedEvent != null)
                foreach (var option in resolvedEvent.Options)
                    if (option.Id == optId) { chosenText = option.Text; break; }
            ActionResult r = _playerSvc.ChooseOption(_root.State, evId, optId, _cfg, _content, _root.Rng,_storyAssist,!AutomatedRun||_storyDiceProbe);
            _lastStoryRoll=r;
            if (r == null) { SetResult("该选项当前不可用（非法调用）"); return; }
            if (r.Status == ResultStatus.Succeeded) PlaySfx("ui_success");
            else if (r.Status == ResultStatus.Failed) PlaySfx("ui_fail");

            _blockedFeedbackEventId = r.Status == ResultStatus.Blocked ? evId : null;
            string resultMessage = r.Status == ResultStatus.Blocked ? "受阻：" + r.Reason
                : "结果：" + (r.Status == ResultStatus.Succeeded ? "成功" : "失败")
                    + (string.IsNullOrEmpty(r.Reason) ? "" : "（" + r.Reason + "）");
            if (r.Status != ResultStatus.Blocked)
            {
                if(!answeringQuiz)AutomaticStoryService.Completed(_root.State);
                QueueAutomaticStory();
                // 自由主线：预设问心（quiz）留在问卷；进入 event 后每答一拍回到自由行止
                // （末拍触发突破时留在主线以展示突破卡）
                _mode = _root.State.Phase == "quiz" || _root.State.Player.Breakthrough != null
                    ? UiMode.Mainline : UiMode.Free;
            }
            RefreshAll(resultMessage);
            if (!answeringQuiz && r.Status != ResultStatus.Blocked && resolvedEvent != null)
                ShowMainlineSettlement(resolvedEvent.Title, chosenText);
            if (answeringQuiz && r.Status != ResultStatus.Blocked) PersistQuestionnaire();
            if(!answeringQuiz && r.Status!=ResultStatus.Blocked && _hasActiveSlot)PersistQuestionnaire();
        }

        /// <summary>
        /// 筑基之问自答（= JS renderEnding 的入口）：先快照境界/心境（表示层展示用），
        /// 再委托 PlayerActionService.AnswerFinalQuestion（冻结编排），缓存结局展示数据。
        /// </summary>
        private void OnAnswerFinalQuestion(string ans)
        {
            GameState st = _root.State;
            if(st.Player.AcceptAns!=null) { _mode=UiMode.Mainline;RefreshAll(null);return; }
            _endRealmBefore = st.Player.Cultivation.Realm;
            _endMoodBefore = JsNum.R1(st.Player.Mood);

            EndingResult r = _playerSvc.AnswerFinalQuestion(st, ans, _cfg, _content);
            if (r.Status == ResultStatus.Blocked)
            {
                SetResult("受阻：" + r.Reason);
                return;
            }
            _ending = r;
            _endDetails = BuildEndingDetails(ans);
            SetResult("结局已定——");
            _mode = UiMode.Mainline;
            RefreshAll(null);
            if(_hasActiveSlot) PersistQuestionnaire();
        }

        /// <summary>NPC 事件选项（S13）。</summary>
        private void OnChooseNpcEvent(string optId)
        {
            string response=null,spoken=null;
            foreach(var option in _curNpcEv.Options)if(option.Id==optId){response=option.Reply;spoken=option.Text;break;}
            ActionResult r = _npcEventSvc.RunNpcEvent(_root.State, _curNpcId, _curNpcEv, optId, _cfg, _content);
            if (r == null) { SetResult("该选项当前不可用（非法调用）"); return; }
            if (r.Status == ResultStatus.Succeeded)
            {
                PlaySfx("ui_success");
                PathService.AddFame(_root.State, 1);   // V1.2：与人为善，名声渐起（演示层）
            }

            string message = (r.Status == ResultStatus.Succeeded ? "NPC 反应：成功" : "互动受阻：" + r.Reason);
            _mode = UiMode.NpcList;   // 回到该 NPC 的事件列表（可再次互动）
            RefreshAll(message);
            if(r.Status==ResultStatus.Succeeded&&response!=null&&(!AutomatedRun||_dialogueProbe))ShowNpcDialogueReply(_curNpcId,spoken,response);
        }

        private void OnAdvanceTime(int days)
        {
            if(ActionSceneService.Pending(_root.State)){RefreshEventArea();return;}
            if (_root.State.Phase == "quiz") return;
            _playerSvc.AdvanceTime(_root.State, days, _cfg, _content, _root.Rng);
            DailyActionService.AfterTimeAdvance(_root.State);   // 新的一天：行动点回满（V0.8）
            _mode = UiMode.Free;QueueAutomaticStory();
            RefreshAll(null);
        }

        // ════════════════════════════════════════════════════════════════
        // V0.8 日常行止（DailyActionService 纯接线）
        // ════════════════════════════════════════════════════════════════

        /// <summary>日常行止面板（每日行动循环：行动 → 结束行动 → WorldTick → 次日）。</summary>
        private void RenderDailyPanel(GameState st)
        {
            RenderCategorizedDaily(st);
        }

        /// <summary>执行一项每日行动（AP 不足 / 条件不符 → 只给提示，零副作用）。</summary>
        private void OnDaily(string act)
        {
            if(ActionSceneService.Pending(_root.State)){RefreshEventArea();return;}
            if (DailyActionService.ApLeft(_root.State) <= 0)
            {
                SetResult("今日已无余力——结束行动，推进一日再作道理。");
                RefreshEventArea();
                return;
            }
            if(TryDailyDice(act,()=>OnDaily(act)))return;
            string msg = DailyActionService.Do(_root.State, act, _content, _root.Rng,out var dailyCheck);
            _lastStoryRoll=new ActionResult{Check=dailyCheck,Status=msg==null?ResultStatus.Blocked:dailyCheck?.Ok==false?ResultStatus.Failed:ResultStatus.Succeeded,Reason=msg??"此处不可为"};
            if (msg == null)
            {
                SetResult("此处不可为（或缺足本钱）。");
                RefreshEventArea();
                return;
            }
            // V1.2 入世历练：每次行动累积阅历（可能推动「心境层次」，与境界解耦）
            string mindUp = PathService.AddExperience(_root.State, 1);
            if (act == DailyActionService.ActTradeSell || act == DailyActionService.ActTradeBuy)
                PathService.AddFame(_root.State, 1);   // V1.2：守信交易，小有口碑
            if(ActionSceneService.Contact(_root.State,act,mindUp!=null?msg+"　｜　"+mindUp:msg,_cfg,_actionScenes))
            {if(_hasActiveSlot)PersistQuestionnaire();RefreshAll(null);return;}
            if (!LivingWorldService.Enabled(_root.State) && TryTriggerSceneQuiz()) return;
            if (!LivingWorldService.Enabled(_root.State) && TryTriggerRandomEvent()) return;
            PlaySfx("ui_page");
            RefreshAll(mindUp != null ? msg + "　｜　" + mindUp : msg);
            QueueAutomaticStory();
        }

        // ── V1.0 随机事件（复用冻结 RunEventOption 管线，零新系统）──

        /// <summary>
        /// 行动成功后 20% 概率遭遇随机事件（从未触发池中掷一）。
        /// 命中 → 进入 RandomEvent 页（返回 true）；未命中 / 池空 → false。
        /// </summary>
        private bool TryTriggerRandomEvent()
        {
            if (_randomEvents == null || _randomEvents.Count == 0) return false;
            if (_root.Rng.NextUnit() >= 0.2) return false;
            var pool = new List<EventDefinition>();
            foreach (var e in _randomEvents)
                if (!_randomSeen.Contains(e.Id)&&!_root.State.Player.Flags.ContainsKey("side_done_"+e.Id)) pool.Add(e);
            if (pool.Count == 0) return false;
            _curRandomEv = pool[(int)(_root.Rng.NextUnit() * pool.Count)];
            _randomSeen.Add(_curRandomEv.Id);
            _mode = UiMode.RandomEvent;
            RefreshAll("行至半途，忽有一事……");
            return true;
        }

        /// <summary>随机事件选项：走冻结 RunEventOption 完整管线（condition→预检→判定→应用→记忆）。</summary>
        private void OnChooseRandom(string optId)
        {
            if(TryStoryDice(_curRandomEv,optId,()=>OnChooseRandom(optId)))return;
            if (_curRandomEv == null) return;
            EventOption opt = null;
            foreach (EventOption o in _curRandomEv.Options)
                if (o.Id == optId) { opt = o; break; }
            if (opt == null) return;

            ActionResult r = _playerSvc.RunSideOption(_root.State, _curRandomEv, opt, _cfg, _content, _root.Rng,_storyAssist);
            _lastStoryRoll=r;
            if (r.Status == ResultStatus.Blocked)
            {
                RefreshAll("受阻：" + r.Reason + "。可改选其他办法，或暂且避开。");
                return;
            }
            if (r.Status == ResultStatus.Succeeded) PlaySfx("ui_success");
            else if (r.Status == ResultStatus.Failed) PlaySfx("ui_fail");
            string tail;
            if (r.Status == ResultStatus.Blocked) tail = "受阻：" + r.Reason;
            else if (r.Check != null) tail = "（骰 " + r.Check.Roll + (r.Check.Ok == true ? "，事成" : "，未成") + "）";
            else tail = "";
            _curRandomEv = null;
            _mode = UiMode.Free;
            RefreshAll("遇事已了 " + tail);
        }

        /// <summary>结束行动：推进一日（WorldTick / NPC 自主行动）→ 次日 AP 回满。</summary>
        private void OnEndDay()
        {
            if(ActionSceneService.Pending(_root.State)){RefreshEventArea();return;}
            _playerSvc.AdvanceTime(_root.State, 1, _cfg, _content, _root.Rng);
            DailyActionService.AfterTimeAdvance(_root.State);
            _mode=UiMode.Free;QueueAutomaticStory();
            RefreshAll("是夜，收功静卧。宗门内外，诸人各行其是。（新的一天，行动已回满）");
        }

        // ── V0.95 最小战斗（CombatService 纯接线；战斗态瞬态不入档）──

        /// <summary>开战：先手骰 → 进入战斗页（切战斗曲）。</summary>
        private void OnStartCombat()
        {
            if(_combat!=null) { _mode=UiMode.Combat;RefreshEventArea();return; }
            string blocked = CombatService.StartBlockReason(_root.State, _root.State.Player.Location);
            if(blocked!=null) { SetResult(blocked);RefreshEventArea();return; }
            CombatState c = CombatService.Start(_root.State, _root.State.Player.Location, _root.Rng);
            if (c == null) { SetResult("此地无敌可战。"); RefreshEventArea(); return; }
            _combat = c;
            _combatSkillOpen = false;
            PlaySfx("ui_dice");
            PlayBgm("bgm_battle");
            _mode = UiMode.Combat;
            RefreshAll(null);
        }

        /// <summary>战斗行动：结算整回合（行动 → 对方回应 → 状态结算）。</summary>
        private void OnCombatAct(string act)
        {
            if (_combat == null || _combat.Over || _battleVisualBusy) return;
            string line = CombatService.PlayerAct(_root.State, _combat, act, _root.Rng);
            if (line == null) return;
            if((!AutomatedRun||_battleProbeAnimation) && _battleTurnView!=null)
            {
                _battleVisualBusy=true;
                foreach(var button in _optionHost.GetComponentsInChildren<Button>())button.interactable=false;
                _battleTurnView.Play(_combat.VisualEvents,()=>
                {
                    _battleVisualBusy=false;
                    if(_combat==null)return;
                    if(_combat.Over){_combatSkillOpen=false;EndBattleMusic();}
                    RefreshEventArea();
                });return;
            }
            if (_combat.Over) { _combatSkillOpen = false; EndBattleMusic(); }
            RefreshEventArea();
        }

        /// <summary>战斗收尾：结算落状态（心境/掉落）→ 回日常行止（恢复原曲 + 胜负音）。</summary>
        private void OnCombatFinish()
        {
            if (_combat == null || !_combat.Over) return;
            if (_combat.Outcome == "win") PlaySfx("ui_success");
            else if (_combat.Outcome == "lose") PlaySfx("ui_fail");
            string msg = CombatService.ApplyResult(_root.State, _combat);
            bool expeditionBattle=ExpeditionService.Stage(_root.State)==3 && _combat.EnemyId=="ewolf";
            ExpeditionService.FinishCombat(_root.State,_combat);
            _combat = null;
            _combatSkillOpen = false;
            PlayBgm("bgm_sect");
            _mode = UiMode.Free;
            if(expeditionBattle) _mode=UiMode.Expedition;
            RefreshAll(msg ?? "战斗了结。");
            if(expeditionBattle && _hasActiveSlot) PersistQuestionnaire();
        }

        /// <summary>地图移动（不耗行动）。合法性 = 核心地点表 ∪ 演示层扩展表。</summary>
        private void OnMoveTo(string locId)
        {
            if(ActionSceneService.Pending(_root.State)){RefreshEventArea();return;}
            if (_content.LocationById(locId) == null && DemoExtraLoc(locId) == null)
            {
                SetResult("去不得。");
                RefreshEventArea();
                return;
            }
            DailyActionService.Move(_root.State, locId);
            _mode=UiMode.Free;_dailyTab=0;
            QueueAutomaticStory();
            RefreshAll("已抵 " + LocName(locId) + "。");
        }

        /// <summary>底栏「修炼」快捷键：就地打坐一次（任意界面可用）。</summary>
        private void OnQuickCultivate()
        {
            if (DailyActionService.ApLeft(_root.State) <= 0)
            {
                SetResult("今日已无余力——结束行动，推进一日再作道理。");
                RefreshAll(null);
                return;
            }
            if(TryDailyDice(DailyActionService.ActCultivate,OnQuickCultivate))return;
            string msg = DailyActionService.Do(_root.State, DailyActionService.ActCultivate, _content, _root.Rng,out var dailyCheck);
            _lastStoryRoll=new ActionResult{Check=dailyCheck,Status=dailyCheck?.Ok==true?ResultStatus.Succeeded:ResultStatus.Failed,Reason=msg};
            RefreshAll(msg ?? "此处不可修炼。");
        }

        private string LocDesc(string locId)
        {
            LocationDef loc = _content.LocationById(locId);
            if (loc != null && !string.IsNullOrEmpty(loc.Desc)) return loc.Desc;
            var extra = DemoExtraLoc(locId);
            return extra != null && !string.IsNullOrEmpty(extra.Desc) ? extra.Desc : "";
        }

        // ── V0.8 演示层地点扩展 ──────────────────────────────────────
        // 核心 locations.json 属冻结内容导出（Parity S3 与 HTML 等价），不可增改；
        // 故演示用新增地点放在本表（演示层），运行时与核心表合并，仅本 UI 使用。

        private static readonly LocationDef[] DemoExtraLocs =
        {
            new LocationDef { Id = "lingtian", Name = "青玄宗·灵田", Type = "sect",
                Desc = "宗门灵田，外门弟子劳作之所，灵气滋养稻谷" },
            new LocationDef { Id = "danfang", Name = "青玄宗·丹房", Type = "sect",
                Desc = "炼丹重地，丹香隐隐，闲人免进" },
            new LocationDef { Id = "xiaozhen", Name = "青溪镇", Type = "town",
                Desc = "山下山溪镇集，凡人与散修杂处，米铺杂货皆有" }
        };

        private static LocationDef DemoExtraLoc(string locId)
        {
            foreach (LocationDef l in DemoExtraLocs) if (l.Id == locId) return l;
            return null;
        }

        /// <summary>地点显示名：核心表优先，否则查演示层扩展表。</summary>
        private string LocName(string locId)
        {
            string n = _content.LocationName(locId);
            var extra = DemoExtraLoc(locId);
            if(extra!=null) return extra.Name;
            return !string.IsNullOrEmpty(n) ? n : locId;
        }

        /// <summary>地图全集：核心地点 + 演示层扩展（当前地点排序置顶无必要，按表序）。</summary>
        private System.Collections.Generic.IEnumerable<LocationDef> AllLocs()
        {
            foreach (LocationDef l in _content.Locations) yield return l;
            foreach (LocationDef l in DemoExtraLocs) yield return l;
        }

        private static int ResOf(GameState st, string key)
        {
            int v;
            return st.Player.Resources.TryGetValue(key, out v) ? v : 0;
        }

        private void OnSave()
        {
            if(_combat!=null) { SetResult("战斗尚未结算，先离开战场再保存。"); return; }
            SaveResult r = _saveSvc.SaveToSlot(UseSlot, _root.State, _root.Log, _slots);
            SetResult(r.Status == ResultStatus.Succeeded
                ? "已封存到档位 " + UseSlot
                : "封存失败：" + r.Reason);
            RefreshAll(null);
            if (_root.State.Phase == "quiz") _quizNotice.text = r.Status == ResultStatus.Succeeded ? "问卷进度已保存到档位 " + UseSlot : "保存失败：" + r.Reason;
        }

        private void OnLoad()
        {
            SaveResult r = _saveSvc.LoadFromSlot(UseSlot, _root, _content, _memory, _slots);
            if (r.Status != ResultStatus.Succeeded)
            {
                SetResult("取回失败：" + r.Reason);
                RefreshAll(null);
                return;
            }
            ClearTransientUi();
            CloseDetails();
            _mode = _root.State.Phase == "quiz" || _root.State.Player.Breakthrough != null ? UiMode.Mainline : UiMode.Free;
            RefreshAll("已取回档位 " + UseSlot + "，此局如昨。");
        }

        // ════════════════════════════════════════════════════════════════
        // 刷新
        // ════════════════════════════════════════════════════════════════

        private void RefreshAll(string resultOverride)
        {
            EnsureEndingCached();   // 读档/新局后，结局缓存与状态对齐（纯表示层）
            UpdateBackground();     // 地点可能已变，同步全屏背景
            RefreshStatus();
            RefreshPlayerAppearance();   // 封存的捏脸组合：列表已空，函数直接返回
            RefreshPlayerPortrait(true); // 载入/新建后，主角头像跟随存档立绘索引
            RefreshPersonality();
            RefreshNpcLabels();
            RefreshEventArea();
            RefreshLog();
            SyncInterface();
            if (resultOverride != null) SetResult(resultOverride);
        }

        private void RefreshStatus()
        {
            GameState st = _root.State;
            PlayerState p = st.Player;
            GameTime t = st.World.Time;
            int lingGu = p.Resources.TryGetValue("lingGu", out var lg) ? lg : 0;
            int stone = p.Resources.TryGetValue("spiritStone", out var ss) ? ss : 0;
            _topText.fontSize = 24;
            _topText.text = t.Year + "年" + t.Month + "月" + t.Day + "日"
                + "  ｜  " + LocName(p.Location)
                + "  ｜  " + _cultivation.CultDisplay(p.Cultivation, _content)
                + "  ｜  行动 " + DailyActionService.ApLeft(st) + "/" + DailyActionService.ApPerDay
                + "  ｜  灵石 " + stone + "  ｜  档位 " + UseSlot;
            RefreshReferenceHud(st);
        }

        private void RefreshPersonality()
        {
            PlayerState p = _root.State.Player;
            var s = new System.Text.StringBuilder();
            s.AppendLine("【" + p.Identity.Faction + " · " + p.Identity.Occupation + "】");
            s.AppendLine("根骨 " + p.Ability.GenGu + "　神识 " + p.Ability.ShenShi + "　悟性 " + p.Ability.WuXing);
            s.AppendLine();
            s.AppendLine("【问心镜 · 三轴】");
            s.AppendLine();
            foreach (string a in JsNames.AxisOrder)
            {
                PersonalityAxis ax = JsNames.AxisFromJs(a);
                AxisState axs = p.Personality.Axes[ax];
                bool established = axs.C >= _cfg.EstablishC;
                bool conflicted = p.Personality.Conflicted.ContainsKey(ax);
                string mark = (established ? "立·" : "") + (axs.Doubt > 0 ? "疑·" : "") + (conflicted ? "悖" : "");
                s.AppendLine(a + (string.IsNullOrEmpty(mark) ? "" : "（" + mark + "）"));
                s.AppendLine("　倾向 " + FmtSigned(axs.T) + "　可信 " + Fmt(axs.C)
                    + (axs.Doubt > 0 ? "　怀疑期 " + axs.Doubt : ""));
            }
            s.AppendLine();
            s.AppendLine("【心魔】" + Fmt(p.Personality.Demon));
            _personalityText.text = s.ToString();

            // 行囊
            var sb = new System.Text.StringBuilder("【行囊】");
            if (p.Items.Count == 0)
            {
                sb.Append("（空空如也）");
            }
            else
            {
                bool first = true;
                foreach (var kv in p.Items)
                {
                    if (kv.Value <= 0) continue;
                    if (!first) sb.Append(" ｜ ");
                    first = false;
                    sb.Append(_content.ItemName(kv.Key)).Append("×").Append(kv.Value);
                }
                if (first) sb.Append("（空空如也）");
            }
            _itemsText.text = sb.ToString();
        }

        private void RefreshNpcLabels()
        {
            GameState st = _root.State;
            for (int i = 0; i < DemoNpcIds.Length; i++)
            {
                NpcState n = st.Npcs[DemoNpcIds[i]];
                string l1 = "心" + Fmt(n.Mood) + (n.LastDecision != null ? "·行" : "");
                string l2 = "（陌生）";
                RelationshipState rel;
                if (n.Relationships.TryGetValue("player", out rel))
                    l2 = "熟" + Fmt(rel.Familiarity) + "信" + Fmt(rel.Trust) + "义" + Fmt(rel.Attitude);
                _npcLabels[i].text = l1 + "\n" + l2;
            }
        }

        // ── V0.9 NPC 档案（纯只读表示层，数据全部来自既有状态）──

        /// <summary>演示层目标 id → 显示名（核心数据不动）。</summary>
        private static readonly Dictionary<string, string> GoalNames = new Dictionary<string, string>
        {
            { "keep_identity", "稳固修行" }, { "cure_cough", "调理咳嗽" }, { "gather_resources", "积攒资源" },
            { "gather", "采集资源" }, { "cultivate", "潜心修炼" }, { "rest", "休养生息" },
            { "breakthrough", "冲击瓶颈" }, { "heal", "疗伤养体" }, { "enlighten", "求索顿悟" },
            { "grow", "精进修为" }, { "friends", "结交同门" }, { "profit", "经营牟利" },
            { "network", "经营人脉" }, { "stockpile", "囤积物资" }, { "save", "攒钱度日" },
            { "gossip", "打听消息" }, { "bond", "维系情谊" }, { "survive", "安身立命" },
            { "belong", "寻个归宿" }, { "steady", "稳扎稳打" }, { "stock", "储备用度" },
            { "ties", "经营关系" }, { "getby", "勉强度日" }
        };

        private static string GoalTypeName(GoalType t)
        {
            switch (t)
            {
                case GoalType.Cultivation: return "修行";
                case GoalType.Resource: return "资源";
                case GoalType.Recovery: return "调养";
                case GoalType.Social: return "交际";
                default: return "";
            }
        }

        private static string GoalName(Goal g)
        {
            string nm;
            if (!GoalNames.TryGetValue(g.Id, out nm)) nm = g.Id;
            return nm + "（" + GoalTypeName(g.Type) + "·权重 " + g.Priority + "）";
        }

        /// <summary>该 NPC 最近一条亲历记忆（EventMemories 时间序，倒序扫描）。</summary>
        private string RecentMemoryLine(string npcId)
        {
            List<EventMemory> list = _root.State.World.Memory.EventMemories;
            for (int i = list.Count - 1; i >= 0 && i >= list.Count - 60; i--)
            {
                if (list[i].Involved != null && list[i].Involved.Contains(npcId))
                {
                    GameTime t = list[i].Time;
                    string when = (t.Year + "年" + t.Month + "月" + t.Day + "日");
                    return list[i].Text + "（" + when + "）";
                }
            }
            return null;
        }

        /// <summary>NPC 档案正文（境界/身份/心性/所愿/与君关系/近日行动/近事）。</summary>
        private string BuildNpcDossier(NpcState n, string npcId)
        {
            var s = new System.Text.StringBuilder();
            s.AppendLine(n.Identity.Name + " · " + n.Identity.Occupation + " · " + n.Identity.Faction
                + " · " + (n.Life.Age.HasValue ? "年方 " + n.Life.Age.Value : ""));
            s.AppendLine(n.Cultivation.Realm + " · 灵根 " + (n.InnateTraits != null ? n.InnateTraits.SpiritRoot : "？"));
            if (n.Personality != null)
                s.AppendLine("心性：慈悲 " + n.Personality.Compassion + " ｜ 谨慎 " + n.Personality.Caution
                    + " ｜ 世故 " + n.Personality.Worldliness);
            s.AppendLine("心境 " + Fmt(n.Mood));
            if (n.Goals != null && n.Goals.Primary != null)
                s.AppendLine("所愿：" + GoalName(n.Goals.Primary));
            RelationshipState rel;
            if (n.Relationships.TryGetValue("player", out rel))
                s.AppendLine("与君：熟 " + Fmt(rel.Familiarity) + " 信 " + Fmt(rel.Trust) + " 义 " + Fmt(rel.Attitude)
                    + (rel.Debt > 0 ? " 欠 " + Fmt(rel.Debt) : "")
                    + (rel.Grievance > 0 ? " 怨 " + Fmt(rel.Grievance) : ""));
            else
                s.AppendLine("与君：尚无往来");
            if (n.LastDecision != null)
                s.AppendLine("近日：" + n.LastDecision.Action + "→" + n.LastDecision.TargetName
                    + (string.IsNullOrEmpty(n.LastDecision.Day) ? "" : "（" + n.LastDecision.Day + "）"));
            string mem = RecentMemoryLine(npcId);
            if (mem != null) s.AppendLine("近事：" + mem);
            return s.ToString();
        }

        /// <summary>按当前 UI 子模式渲染事件区（主线含 事件/突破/结局 三态）。</summary>
        private void RefreshEventArea()
        {
            var actionScene=ActionSceneService.Visible(_root.State,_actionScenes);
            if(actionScene!=null){_mode=UiMode.SceneQuiz;_curSceneEv=actionScene;}
            PrepareFunctionalSurface();
            ResetResultForPage();
            ClearOptions();
            try
            {
            GameState st = _root.State;
            ConfigureReferenceSurface();
            RefreshReferenceHud(st);
            if (st.Phase == "quiz") { RenderQuestionnaire(); return; }

            if (_mode == UiMode.Expedition) { RenderExpedition(st); return; }
            if (_mode == UiMode.LivingWorld) { RenderLivingWorld(st); return; }
            if (_mode == UiMode.Preparation) { RenderBreakthroughPreparation(st); return; }
            if (_mode == UiMode.Combat)
            {
                if (_combat == null) { _mode = UiMode.Free; RefreshEventArea(); return; }
                RenderReferenceCombat(st);return;
            }

            if (_mode == UiMode.RandomEvent)
            {
                if (_curRandomEv == null) { _mode = UiMode.Free; RefreshEventArea(); return; }
                _stageText.text = "遇事 · " + LocName(st.Player.Location);
                _eventTitle.text = _curRandomEv.Title;
                _eventTitle.color = Gold;
                _diceLine.text = "";
                _feedbackLine.text = "";
                _reactionLine.text = "";
                _eventText.text = EventTextResolver.Resolve(_curRandomEv, st);
                SetBody(136, 300, 26);
                float yR = 450;
                foreach (EventOption o in _curRandomEv.Options)
                {
                    string optId = o.Id;
                    MakeOptionButton(o.Text, ref yR, () => OnChooseRandom(optId));
                }
                yR += 8;
                MakeOptionButton("［暂且避开］", ref yR, () =>
                {
                    _curRandomEv = null;
                    _mode = UiMode.Free;
                    RefreshAll(null);
                });
                return;
            }

            if (_mode == UiMode.SceneQuiz)
            {
                RenderSceneQuizPanel(st);
                return;
            }

            if (_mode == UiMode.NpcList)
            {
                if (string.IsNullOrEmpty(_curNpcId) || !st.Npcs.TryGetValue(_curNpcId, out var n))
                {
                    _curNpcId = null;
                    _mode = UiMode.Free;
                    RefreshEventArea(); OpenPeers(); return;
                }
                RenderReferenceNpc(st);return;
            }

            if (_mode == UiMode.NpcEvent)
            {
                _stageText.text = "市井 · 人物";
                _eventTitle.text = _curNpcEv.Title;
                _eventTitle.color = Gold;
                _diceLine.text = "";
                _feedbackLine.text = "";
                _eventText.text = _curNpcEv.Text;
                SetBody(136, 300, 26);
                float y = 450;
                foreach (NpcEventOption o in _curNpcEv.Options)
                {
                    string optId = o.Id;
                    MakeOptionButton(o.Text, ref y, () => OnChooseNpcEvent(optId));
                }
                y += 8;
                MakeOptionButton("［返回］", ref y, () => { _mode = UiMode.NpcList; RefreshEventArea(); });
                return;
            }

            if (_mode == UiMode.Free)
            {
                RenderDailyPanel(st);
                return;
            }

            if (_mode == UiMode.Map) { RenderSpatialMap(st); return; }

            if (_mode == UiMode.Bag) { RenderRegionalBag(st); return; }

            if (_mode == UiMode.Sheet)
            {
                _stageText.text = "人物";
                _eventTitle.text = "此身";
                _eventTitle.color = Gold;
                _diceLine.text = "";
                _feedbackLine.text = "";
                _reactionLine.text = "";
                SetBody(120, 336, 24);
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("【" + st.Player.Identity.Faction + " · " + st.Player.Identity.Occupation + "】"
                    + st.Player.Identity.Name);
                sb.AppendLine("根骨 " + st.Player.Ability.GenGu + "　神识 " + st.Player.Ability.ShenShi
                    + "　悟性 " + st.Player.Ability.WuXing);
                sb.AppendLine("修为 " + _cultivation.CultDisplay(st.Player.Cultivation, _content)
                    + "　心境 " + Fmt(st.Player.Mood));
                // V1.2：心境层次（心线，与境界解耦）／资质／名声
                sb.AppendLine("心境层次 " + PathService.MindStageName(st) + "　阅历 " + PathService.Experience(st)
                    + (PathService.ExpToNext(st) > 0 ? "（距下一层次 " + PathService.ExpToNext(st) + "）" : "（已至道心）"));
                sb.AppendLine("资质 " + PathService.AptitudeGrade(st) + "（" + PathService.Aptitude(st) + "）"
                    + "　名声 " + PathService.FameLabel(st) + "（" + PathService.Fame(st) + "）");
                sb.AppendLine("所在 " + LocName(st.Player.Location));
                sb.AppendLine();
                sb.AppendLine("【与诸人相识】");
                foreach (var kv in st.World.Actors)
                {
                    var rel = st.Player.Relationships.TryGetValue(kv.Key, out var r) ? r : null;
                    sb.AppendLine("· " + kv.Value.Identity.Name + "　"
                        + (rel != null ? "熟 " + Fmt(rel.Familiarity) + "　信 " + Fmt(rel.Trust)
                            + "　义 " + Fmt(rel.Attitude) : "素未谋面"));
                }
                _eventText.text = sb.ToString();
                float yS = 470;
                MakeOptionButton("［返回］", ref yS, () =>
                {
                    _mode = st.Player.AcceptAns != null ? UiMode.Free : UiMode.Mainline;
                    RefreshEventArea();
                });
                return;
            }

            // —— 主线：结局 → 突破 → 剧情节点（自由主线：突破由「闭关」独立触发）——
            if (st.Player.AcceptAns != null)
            {
                RenderEndingCard();
                return;
            }

            if (st.Player.Breakthrough != null)
            {
                RenderBreakthroughCard();
                return;
            }

            EventDefinition ev = _playerSvc.CurrentEvent(st, _content);
            if (ev != null)
            {
                _stageText.text = st.Phase == "quiz"
                    ? "入道问心 · 预设"
                    : "行走世间 · 剧情 " + (st.Step + 1) + " / " + ActiveEventCount(st);
                _eventTitle.text = ev.Title;
                _eventTitle.color = Gold;

                // NPC 反应（只读缓存，render 无副作用）
                NpcReaction react = st.CurrentNpcReaction;
                if (react != null && !string.IsNullOrEmpty(ev.Npc))
                {
                    NpcState n;
                    st.Npcs.TryGetValue(ev.Npc, out n);
                    string npcName = n != null ? n.Identity.Name : "旁人";
                    _reactionLine.text = "【" + npcName + "的反应】" + react.Tone + react.Text;
                }
                else _reactionLine.text = "";

                _eventText.text = EventTextResolver.Resolve(ev, st);
                SetBody(208, string.IsNullOrEmpty(_feedbackLine.text)?220:150, 26);
                LayText(_diceLine.rectTransform, 454, 42, 40, -40);
                LayText(_feedbackLine.rectTransform, 366, 74, 40, -40);

                float y = 450;
                IReadOnlyList<PlayerOptionView> views = _playerSvc.CurrentOptions(st, ev);
                foreach (PlayerOptionView v in views)
                {
                    string evId = ev.Id;
                    string optId = v.Opt.Id;
                    MakeOptionButton(v.Opt.Text + (v.Opt.Days > 0 ? "（占用" + v.Opt.Days + "天）" : "") + (v.Available ? "" : "（前置不足）"),
                        ref y, () => OnChooseMainline(evId, optId), v.Available);
                }
                y += 18;
                MakeOptionButton("［外出 · 日常行止］", ref y, () => { _mode = UiMode.Free; RefreshEventArea(); });
                return;
            }

            // 无剧情节点且尚未突破（自由主线正常流程下不可达，保险展示；不自动掷骰）
            _stageText.text = "筑基 · 四层评分";
            _eventTitle.text = DailyActionService.CultReady(st)?"静候冲关":"尚不能突破";
            _eventTitle.color = Dim;
            _diceLine.text = "";
            _feedbackLine.text = "";
            _reactionLine.text = "";
            _eventText.text = DailyActionService.CultReady(st)?"世事暂告一段落，修为已圆满。准备好后闭关，点击青玉骰，让气机定下这一关的结果。":"修为未圆满，火候未到。请先「修炼」或「服丹」积蓄修为，再行闭关。";
            SetBody(136, 200, 26);
            float yOpen = 350;
            if(DailyActionService.CultReady(st))MakeOptionButton("闭关 · 开始气机判定",ref yOpen,OnCloseupBreakthrough);
            MakeOptionButton("［行走世间（自由行止）］", ref yOpen, () => { _mode = UiMode.Free; RefreshEventArea(); });
            }
            finally
            {
                Canvas.ForceUpdateCanvases();
                var reading=_eventText.GetComponentInParent<GuofengScrollText>(true);
                if(reading!=null)reading.Fit();
                ThemeVisibleWindows();
                SyncDialogue();
            }
        }

        /// <summary>当前阶段参与流程的事件数（= ActiveSeq 的 condition 过滤，仅用于阶段标签显示）。</summary>
        private int ActiveEventCount(GameState st)
        {
            var seq = st.Phase == "quiz" ? _content.Quiz : _content.Events;
            int c = 0;
            for (int i = 0; i < seq.Count; i++)
            {
                if (!seq[i].ConditionStatic.HasValue || seq[i].ConditionStatic.Value) c++;
            }
            return c;
        }

        /// <summary>筑基 · 四层评分卡（措辞对齐冻结件 renderBreakthrough）。</summary>
        private void RenderBreakthroughCard()
        {
            GameState st = _root.State;
            BreakthroughSnapshot bt = st.Player.Breakthrough;

            _stageText.text = "筑基 · 四层评分";
            _eventTitle.text = "突破判定";
            _eventTitle.color = Gold;
            _reactionLine.text = "";
            SetBody(226, 210, 25);
            _eventText.text = "";

            // 评分明细 = 冻结件 dice 行
            _diceLine.text = "修为资格：" + _cultivation.CultDisplay(st.Player.Cultivation, _content)
                + " ≥ 门槛" + bt.Gate + "层 ✓\n"
                + "评分 = 基础" + Fmt(_cfg.Breakthrough.BaseRate)
                + " + 修为差(" + bt.CultDiff + ")×" + Fmt(_cfg.Breakthrough.CultivationBonus) + "=" + Fmt(bt.CultBonus)
                + " + 心境(" + JsNum.RoundHalfUp(st.Player.Mood) + ")→" + Fmt(bt.MoodBonus)
                + " + 骰子d20=" + bt.D + "→" + Fmt(bt.DiceBonus)
                + " = " + Fmt(bt.Score) + "%";
            LayText(_diceLine.rectTransform, 136, 84, 40, -40);
            _feedbackLine.text = "";

            // 问心镜观察（= 冻结件 obs 段）
            var obs = new List<string>();
            foreach (string a in JsNames.AxisOrder)
            {
                PersonalityAxis ax = JsNames.AxisFromJs(a);
                AxisState axs = st.Player.Personality.Axes[ax];
                bool conf = st.Player.Personality.Conflicted.ContainsKey(ax);
                if (Math.Abs(axs.T) < 1.5 && !conf) continue;
                obs.Add(DescribeAxis(a, axs.T) + (conf ? "——但镜中也有与此相悖的记忆" : ""));
            }
            _eventText.text = "问心镜在你识海中展开。"
                + (obs.Count > 0 ? "镜中记着：" + string.Join("；", obs) + "。" : "镜面模糊。")
                + "\n\n「回首这一路——你还是当初踏入山门的那个人吗？」";

            float y = 446;
            MakeOptionButton("我始终是我。", ref y, () => OnAnswerFinalQuestion("same"));
            MakeOptionButton("我变了。我认得这个新的自己。", ref y, () => OnAnswerFinalQuestion("accept"));
            MakeOptionButton("……我不知道。别问了。", ref y, () => OnAnswerFinalQuestion("dontknow"));
            MakeOptionButton("我只是被现实逼成这样。", ref y, () => OnAnswerFinalQuestion("forced"));
        }

        /// <summary>结局卡（措辞对齐冻结件 renderEnding）。</summary>
        private void RenderEndingCard()
        {
            GameState st = _root.State;
            EnsureEndingCached();
            EndingResult r = _ending;
            if (r == null) { _eventText.text = "（结局数据缺失）"; return; }

            _stageText.text = "结局";
            _eventTitle.text = r.Title;
            _eventTitle.color = EndingColor(r.Title);
            _reactionLine.text = "";
            _diceLine.text = "";
            _feedbackLine.text = "";

            SetBody(136, 510, 23);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(EndingText(r.Title));
            sb.AppendLine();
            sb.AppendLine("突破评分 " + Fmt(r.Score) + "% ｜ 过程心魔 " + Fmt(st.Player.Personality.Demon)
                + " → 终局 " + Fmt(r.FinalDemon));
            if (_endDetails != null && _endDetails.Count > 0)
                foreach (string d in _endDetails) sb.AppendLine(d);
            else sb.AppendLine("（无未解决矛盾）");
            sb.AppendLine();
            sb.AppendLine("终局画像：");
            List<string> profile = BuildEndingProfile();
            if (profile.Count > 0) foreach (string p in profile) sb.AppendLine(p);
            else sb.AppendLine("（三轴均未形成可信画像）");
            sb.AppendLine();
            bool fail = r.Title == "突破失败" || r.Title == "走火入魔";
            sb.AppendLine("境界落地：" + _endRealmBefore + " → " + st.Player.Cultivation.Realm
                + (fail
                    ? "（心境 " + Fmt(_endMoodBefore) + "→" + Fmt(st.Player.Mood) + "，修为无损；本轮结局已定，可新开旅程）"
                    : "（突破记忆已写入）"));
            sb.Append("蜕变轴数 " + r.Transformed + " ｜ 筑基之问：" + AnsText(r.Ans));
            _eventText.text = sb.ToString();

            float y = 664;
            MakeOptionButton("［再走一遍］", ref y, ()=>OpenSaveSlots(true));
            MakeOptionButton("［行走世间（自由行止）］", ref y, () => { _mode = UiMode.Free; RefreshEventArea(); });
            if(ExpeditionService.Stage(st)>0) MakeOptionButton("［历练复盘 · 查看准备与同门后果］",ref y,OpenExpedition);
        }

        /// <summary>
        /// 结局展示缓存对齐（纯表示层）：读档/切换后由状态重建标题与明细。
        /// 标题分支链与冻结件 renderEnding 一致（只读展示，不触碰任何规则状态）。
        /// </summary>
        private void EnsureEndingCached()
        {
            GameState st = _root.State;
            if (st.Player.AcceptAns == null || st.Player.Breakthrough == null)
            {
                if (st.Player.AcceptAns == null) { _ending = null; _endDetails = null; }
                return;
            }
            string ans = st.Player.AcceptAns;
            if (_ending != null && _ending.Ans == ans) return;

            double score = st.Player.Breakthrough.Score;
            double fd = st.Player.FinalDemon;
            int tr = st.Player.Transformed;
            string title = ResolveEndingTitleForDisplay(fd, tr, ans, score);
            _ending = new EndingResult
            {
                Status = ResultStatus.Succeeded,
                Ans = ans,
                Title = title,
                FinalDemon = fd,
                Transformed = tr,
                Score = score,
                MemoryId = null
            };
            _endDetails = BuildEndingDetails(ans);
            bool fail = title == "突破失败" || title == "走火入魔";
            _endRealmBefore = fail ? st.Player.Cultivation.Realm : "炼气九层";
            _endMoodBefore = fail
                ? JsNum.Clamp(JsNum.R1(st.Player.Mood - _cfg.Breakthrough.FailMood), 0, 100)
                : JsNum.R1(st.Player.Mood);
        }

        /// <summary>结局明细行（= 冻结件 renderEnding 的 details 段，只读重算展示）。</summary>
        private List<string> BuildEndingDetails(string ans)
        {
            var list = new List<string>();
            GameState st = _root.State;
            if(LivingWorldService.Enabled(st)) list.Add(LivingWorldService.Ending(st,_content));
            if(ActionSceneService.Ending(st)!="")list.Add(ActionSceneService.Ending(st));
            PlayerState p = st.Player;
            double factor = ResolveFactorForDisplay(ans);
            foreach (string a in JsNames.AxisOrder)
            {
                PersonalityAxis ax = JsNames.AxisFromJs(a);
                int cAt;
                if (!p.Personality.Conflicted.TryGetValue(ax, out cAt)) continue;
                double quizT;
                p.QuizT.TryGetValue(ax, out quizT);
                AxisState axs = p.Personality.Axes[ax];
                bool flipped = Math.Abs(quizT) >= _cfg.FlipMinQuiz && quizT * axs.T < 0 && axs.C >= _cfg.EstablishC;
                double depth = JsNum.R1(_cfg.DepthBase + cAt * _cfg.DepthPerC);
                if (ans == "accept" && flipped)
                {
                    list.Add(a + "：蜕变已被接纳 → 结清（心魔-" + Fmt(_cfg.AcceptClear) + "）");
                }
                else
                {
                    double add = JsNum.R1(depth * factor);
                    list.Add(a + "：未解决矛盾 +" + Fmt(add) + "（可信度" + cAt + "% × 系数" + Fmt(factor) + "）");
                }
            }
            return list;
        }

        /// <summary>终局画像行（= 冻结件 renderEnding 的 profile 段，只读展示）。</summary>
        private List<string> BuildEndingProfile()
        {
            var list = new List<string>();
            PlayerState p = _root.State.Player;
            foreach (string a in JsNames.AxisOrder)
            {
                PersonalityAxis ax = JsNames.AxisFromJs(a);
                AxisState axs = p.Personality.Axes[ax];
                if (Math.Abs(axs.T) < 2 || axs.C < 35) continue;
                list.Add(a + "轴：" + DescribeAxis(a, axs.T) + "（可信度 " + JsNum.RoundHalfUp(axs.C) + "%）");
            }
            return list;
        }

        /// <summary>= JS describe：轴倾向成语（表示层）。</summary>
        private static string DescribeAxis(string axisJs, double t)
        {
            switch (axisJs)
            {
                case "慈悲": return t < 0 ? "冷面冷心" : "心怀恻隐";
                case "谨慎": return t < 0 ? "行事果决" : "谋定后动";
                default: return t < 0 ? "性情本真" : "深谙人情";
            }
        }

        /// <summary>结局标题分支链（= 冻结件 renderEnding；仅供读档后的表示层重建）。</summary>
        private string ResolveEndingTitleForDisplay(double finalDemon, int transformed, string ans, double score)
        {
            if (finalDemon >= _cfg.EndT1) return "走火入魔";
            if (finalDemon >= _cfg.EndT2) return "带瑕筑基";
            if (ans == "accept" && transformed > 0) return "蜕变道基";
            if (score >= _cfg.Breakthrough.TierClear) return "清净筑基";
            return "突破失败";
        }

        private double ResolveFactorForDisplay(string ans)
        {
            switch (ans)
            {
                case "same": return _cfg.Resolve.Same;
                case "accept": return _cfg.Resolve.Accept;
                case "dontknow": return _cfg.Resolve.DontKnow;
                default: return _cfg.Resolve.Forced;
            }
        }

        private static string EndingText(string title)
        {
            switch (title)
            {
                case "走火入魔": return "心魔在突破瞬间侵入紫府。灵气轰然倒卷——你不肯看的那几张脸，都在裂缝里看你。";
                case "带瑕筑基": return "道基成了，却有一道细纹。你隐约知道那是什么——只是今日，还不想碰它。";
                case "蜕变道基": return "你不是原来那个人了。而你说出这句话的时候，道基自凝，通体清明。承认「我变了」本身就是一种道心。";
                case "清净筑基": return "镜中人影与你重合。灵气如溪水入河，自然而然。";
                default: return "灵气溃散于紫府。问心镜静如止水——道心无碍，只是火候未到。";
            }
        }

        private static Color EndingColor(string title)
        {
            switch (title)
            {
                case "走火入魔": return new Color(0.627f, 0.361f, 0.361f);
                case "带瑕筑基": return new Color(0.722f, 0.518f, 0.361f);
                case "突破失败": return new Color(0.478f, 0.459f, 0.416f);
                default: return new Color(0.788f, 0.663f, 0.349f);
            }
        }

        private static string AnsText(string ans)
        {
            switch (ans)
            {
                case "same": return "我始终是我";
                case "accept": return "我接受新的自己";
                case "dontknow": return "我不知道";
                default: return "被现实逼的";
            }
        }

        private void RefreshLog()
        {
            var seg = new List<string>();
            for (int i = _root.Log.Count - 1; i >= 0 && seg.Count < 200; i--)
            {
                string line = JournalLine(_root.Log[i]);
                if (!string.IsNullOrEmpty(line)) seg.Add(line);
            }
            seg.Reverse();
            _logText.text = seg.Count == 0 ? "旅程初启，往后的经历将记在这里。" : string.Join("\n\n", seg);
        }

        private void SetResult(string text)
        {
            _resultText.text="▶ "+text;_sceneNotice=text;
            _sceneNoticeUntil=Time.unscaledTime+Mathf.Clamp(text.Length*.08f,3.5f,8f);
            if(_mode==UiMode.Free && _dailySurface!=null)RenderSceneNotice();
        }

        // ════════════════════════════════════════════════════════════════
        // 布局与骰子行刷新
        // ════════════════════════════════════════════════════════════════

        /// <summary>每次渲染前按状态刷新骰子行 / 反馈行（只读）。</summary>
        private void RefreshTransientLines()
        {
            // State holds the last resolved action, not the current conversation.
            // Completed results belong to their settlement window; a blocked choice
            // can still show feedback on the unchanged event that produced it.
            _diceLine.text = "";
            _feedbackLine.text = "";
            if (_mode != UiMode.Mainline || _blockedFeedbackEventId == null) return;
            var ev = _playerSvc.CurrentEvent(_root.State, _content);
            var feedback = _root.State.Feedback;
            if (ev == null || ev.Id != _blockedFeedbackEventId || feedback == null) return;
            _feedbackLine.text = "【" + feedback.Type + "】" + feedback.Text;
            _feedbackLine.color = feedback.Type == "心魔" ? WhisperRed : MirrorJade;
        }

        /// <summary>选项按钮手工堆叠（y 为距中央区顶部的像素游标）。</summary>
        private void MakeOptionButton(string label, ref float y, Action onClick, bool available = true)
        {
            bool navigation=label.StartsWith("［") || label.StartsWith("[");
            var go=MakeButton(_optionHost,"Opt_"+label,label,24,onClick,available);
            float height=navigation?42:58;
            LayText(go.GetComponent<RectTransform>(),y,height,60,-60);
            if(navigation)
            {
                if(go.GetComponent<PaperButtonSkin>() == null)
                {
                    go.GetComponent<Image>().color=new Color(.11f,.135f,.14f);
                    go.GetComponentInChildren<Text>().color=MirrorJade;
                }
            }
            else
            {
                var text=go.GetComponentInChildren<Text>();text.alignment=TextAnchor.MiddleLeft;
                Stretch(text.rectTransform,Vector2.zero,Vector2.one,new Vector2(26,4),new Vector2(-20,-4));
                var accent=MakePanel(go.transform,"ChoiceAccent",available?ThemeJade:Dim);
                accent.GetComponent<Image>().raycastTarget=false;
                Stretch(accent,new Vector2(0,0),new Vector2(0,1),new Vector2(9,12),new Vector2(12,-12));
            }
            y+=navigation?60:76;
        }

        /// <summary>
        /// 双列紧凑选项按钮（V0.8 日常行止 / 地图面板专用）：col 0=左列 1=右列，
        /// 右列落位后 y 前进一行。按钮多时高度减半，避免堆出中心区可见范围。
        /// </summary>
        private void MakeGridButton(string label, int col, ref float y, Action onClick, bool available = true)
        {
            const float h = 48f;
            var go = MakeButton(_optionHost, "Opt_" + label, label, 22, onClick, available);
            var rt = go.GetComponent<RectTransform>();
            if (col == 0)
            {
                rt.anchorMin = new Vector2(0, 1);
                rt.anchorMax = new Vector2(0.5f, 1);
                rt.offsetMin = new Vector2(48, -y - h);
                rt.offsetMax = new Vector2(-16, -y);
            }
            else
            {
                rt.anchorMin = new Vector2(0.5f, 1);
                rt.anchorMax = new Vector2(1, 1);
                rt.offsetMin = new Vector2(16, -y - h);
                rt.offsetMax = new Vector2(-48, -y);
                y += h + 10;
            }
        }

        private void ClearOptions()
        {
            for (int i = _optionHost.childCount - 1; i >= 0; i--)
            {
                GameObject go = _optionHost.GetChild(i).gameObject;
                go.SetActive(false);   // 立即隐藏：Destroy 延迟到帧末，否则旧按钮会与新面板内容同帧并存，出现"上下文本不符"
                Destroy(go);
            }
            RefreshTransientLines();
        }

        /// <summary>正文区重设（top = 距顶部像素，height = 高度）。</summary>
        private void SetBody(float top, float height, int fontSize)
        {
            var reading=_eventText.GetComponentInParent<GuofengScrollText>(true);
            RectTransform viewport;
            if(reading==null)
                viewport=ScrollText(_eventText,(RectTransform)_eventText.transform.parent,"ReadingViewport",40,top,100,height);
            else viewport=(RectTransform)reading.transform;
            LayText(viewport,top,height,40,-40);
            _eventText.fontSize = fontSize;
            _eventText.lineSpacing = 1.25f;
        }

        /// <summary>顶部锚定文本布局：从 top 起占 height 高。</summary>
        private static void LayText(RectTransform rt, float top, float height, float marginXMin, float marginXMax)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = new Vector2(marginXMin, -top - height);
            rt.offsetMax = new Vector2(marginXMax, -top);
        }

        // ════════════════════════════════════════════════════════════════
        // UI 小工具
        // ════════════════════════════════════════════════════════════════

        private static string Fmt(double v) { return JsNum.ToJsString(JsNum.R1(v)); }
        private static string FmtSigned(double v)
        {
            double r = JsNum.R1(v);
            return (r > 0 ? "+" : "") + JsNum.ToJsString(r);
        }

        private RectTransform MakePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            if(FramedPanel(name))go.AddComponent<GuofengPanelSkin>().SetDark(DarkPanel(name));
            return go.GetComponent<RectTransform>();
        }

        private Text MakeText(RectTransform parent, string name, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            if(_bodyFont==null)_bodyFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei"},24) ?? _font;
            t.font = size >= 29 ? _font : _bodyFont;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private RectTransform MakeColorBlock(RectTransform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go.GetComponent<RectTransform>();
        }

        /// <summary>无交互 Image（raycast 关闭，不挡按钮点击；美术层专用）。</summary>
        private Image MakeImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>加载 Resources/Art 下贴图并缓存为 Sprite；缺失缓存 null（美术可选，不阻断游戏）。</summary>
        private Sprite ArtSprite(string artName)
        {
            if (_artCache.TryGetValue(artName, out var cached)) return cached;
            Sprite sp = null;
            var tex = Resources.Load<Texture2D>("Art/" + artName);
            if (tex != null)
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            _artCache[artName] = sp;
            return sp;
        }

        /// <summary>地点 → 背景图名（未知地点回落外门）。</summary>
        private static string BgArtOf(string locId)
        {
            switch (locId)
            {
                case "qingxuan_hou": return "Regions/V03/bg_qingxuan_hou_pencil_v03";
                case "duanjianya": return "Regions/V03/bg_duanjianya_pencil_v03";
                case "lingtian": return "Regions/V03/bg_lingtian_pencil_v03";
                case "danfang": return "Regions/V03/bg_danfang_pencil_v03";
                case "xiaozhen": return "Regions/V03/bg_xiaozhen_pencil_v03";
                default: return "Regions/V03/bg_qingxuan_outer_pencil_v03";
            }
        }

        /// <summary>按当前地点同步全屏背景（美术缺失时保持纯色底）。</summary>
        private void UpdateBackground()
        {
            if (_bgImage == null || _root == null || _root.State == null) return;
            _bgImage.sprite = ArtSprite(BgArtOf(_root.State.Player.Location)) ?? ArtSprite("bg_waimen");
        }

        /// <summary>背包物品行：40×40 图标 + 名称文本；行占 [y-44, y]，调用后 y 前进 48。</summary>
        private void MakeBagItemRow(string artName, string label, ref float y)
        {
            var row = new GameObject("BagRow_" + artName, typeof(RectTransform));
            row.transform.SetParent(_optionHost, false);
            var rowRt = (RectTransform)row.transform;
            var icon = MakeImage(rowRt, "Icon", Color.white);
            icon.sprite = ArtSprite(artName);
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(60, -44), new Vector2(100, -4));
            var t = MakeText(rowRt, "Label", 26, TextAnchor.MiddleLeft);
            t.color = Ivory;
            t.text = label;
            Stretch(t.rectTransform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(112, -42), new Vector2(700, -2));
            Stretch(rowRt, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(0, y - 44), new Vector2(0, y));
            y -= 48;
        }

        private GameObject MakeButton(Transform parent, string name, string label, int size, Action onClick, bool available = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = available ? BtnBg : new Color(0.12f, 0.10f, 0.08f);
            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            // UGUI ColorTint 与 Image.color 相乘：>1 提亮、<1 压暗
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.55f, 1.42f, 1.18f);
            colors.pressedColor = new Color(0.55f, 0.50f, 0.42f);
            btn.colors = colors;
            btn.onClick.AddListener(() => { PlaySfx("ui_click"); onClick(); });
            btn.interactable = true;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            var t = txtGo.GetComponent<Text>();
            t.font = size >= 29 ? _font : _bodyFont; t.fontSize = size; t.text = label;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = available ? BtnGold : Dim;
            t.raycastTarget = false;
            Stretch(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var skin = go.AddComponent<PaperButtonSkin>();
            bool primary=name=="TitleNew" || name=="CreationStart" || name=="FaceConfirm" || name=="SaveAndQuit" || name=="ContinueStory" || name=="ApplyDisplay" || name=="KeepDisplay";
            skin.Configure(img,t,btn,available,primary,_mode==UiMode.Combat && parent==_optionHost);
            Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 4), new Vector2(-14, -4));
            return go;
        }

        /// <summary>锚点拉伸 + 边距（offsetMin/Max 以像素计）。</summary>
        private static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        // ════════════════════════════════════════════════════════════════
        // 无头验收（测试钩子，仅 Editor 批处理调用）
        // ════════════════════════════════════════════════════════════════

        /// <summary>
        /// 无头验收驱动（仅 Editor 批处理调用，测试钩子，非游戏系统）。
        /// 验收顺序：主线选择→人格变化→NPC 记住→时间推进（NPC 行动）
        /// →再次互动（含 blocked）→保存→新游戏→读取→继续
        /// →（S14 补）走完全部主线→突破快照→筑基之问→结局落地→结局后世界继续运转。
        /// 返回 null = 通过；否则返回失败原因。
        /// </summary>
        /// <summary>
        /// V0.8 无头验收（日常行止闭环）：地图移动 / AP 耗尽与拒绝 / 结束行动推进 /
        /// 小镇双向交易 / 存读档复原（地点·AP·资源·时间）/ 四面板渲染与按钮可见性。
        /// 独立于 RunAcceptance（各自 StartNewGame，不互扰）。
        /// </summary>
        public string RunAcceptanceV08()
        {
            try
            {
                StartNewGame();
                CompleteQuestionnaireForTest();
                var st = _root.State;

                // —— 1. 初始 AP 与地图移动 ——
                if (DailyActionService.ApLeft(st) != DailyActionService.ApPerDay)
                    return "初始 AP ≠ " + DailyActionService.ApPerDay;
                if (_content.LocationById("lingtian") != null || DemoExtraLoc("lingtian") == null)
                    return "灵田应在演示层扩展表";
                DailyActionService.Move(st, "lingtian");
                if (st.Player.Location != "lingtian") return "移动未落地";
                if (_content.LocationById("no_such_loc") != null || DemoExtraLoc("no_such_loc") != null)
                    return "非法地点 id 不应存在于任何表";

                // —— 2. 三次采集耗尽 AP；AP=0 拒绝 ——
                int gu0 = ResOf(st, "lingGu");
                for (int i = 0; i < DailyActionService.ApPerDay; i++)
                {
                    if (DailyActionService.Do(st, DailyActionService.ActGather, _content, _root.Rng) == null)
                        return "第 " + (i + 1) + " 次采集被拒";
                }
                if (ResOf(st, "lingGu") <= gu0) return "采集未产出灵谷";
                if (DailyActionService.ApLeft(st) != 0) return "三次行动后 AP 未清零";
                if (DailyActionService.Do(st, DailyActionService.ActGather, _content, _root.Rng) != null)
                    return "AP=0 时行动应被拒绝";

                // —— 3. 结束行动：推进一日 + NPC 自主行动 + AP 回满 ——
                var t0 = st.World.Time;
                OnEndDay();
                if (st.World.Time.Equals(t0)) return "结束行动未推进时间";
                if (DailyActionService.ApLeft(st) != DailyActionService.ApPerDay) return "次日 AP 未回满";
                bool acted = false;
                foreach (string id in DemoNpcIds)
                    if (_root.State.Npcs[id].LastDecision != null) { acted = true; break; }
                if (!acted) return "结束一日后无 NPC 行动快照";

                // —— 4. 小镇双向交易 ——
                DailyActionService.Move(st, "xiaozhen");
                st.Player.Resources["lingGu"] = 8;
                st.Player.Resources["spiritStone"] = 0;
                if (DailyActionService.Do(st, DailyActionService.ActTradeSell, _content, _root.Rng) == null)
                    return "小镇以谷换石被拒";
                if (ResOf(st, "spiritStone") != 1 || ResOf(st, "lingGu") != 4)
                    return "以谷换石数值错误（应 8谷→4谷+1石）";
                if (DailyActionService.Do(st, DailyActionService.ActTradeBuy, _content, _root.Rng) == null)
                    return "小镇以石换谷被拒";
                if (ResOf(st, "lingGu") != 8 || ResOf(st, "spiritStone") != 0) return "以石换谷数值错误";

                // —— 5. 存档 → 动状态 → 读档：地点 / AP / 资源 / 时间复原 ——
                string loc0 = st.Player.Location;
                var t1 = st.World.Time;
                int ap0 = DailyActionService.ApLeft(st);   // 3 - 2 次交易 = 1
                OnSave();
                DailyActionService.Move(st, "danfang");
                st.Player.Resources["lingGu"] = 0;
                StartNewGame();
                OnLoad();
                var st2 = _root.State;
                if (st2.Player.Location != loc0) return "读档后地点不一致";
                if (DailyActionService.ApLeft(st2) != ap0) return "读档后 AP 不一致";
                if (ResOf(st2, "lingGu") != 8) return "读档后灵谷不一致";
                if (!st2.World.Time.Equals(t1)) return "读档后时间不一致";

                // —— 6. 四面板渲染 + 按钮可见性 ——
                _mode = UiMode.Map; RefreshEventArea();
                _mode = UiMode.Bag; RefreshEventArea();
                _mode = UiMode.Sheet; RefreshEventArea();
                _mode = UiMode.Free; RefreshEventArea();
                if (_optionHost.childCount == 0) return "日常行止面板未渲染行动按钮";
                string vis = CheckOptionsVisible();
                if (vis != null) return "日常行动按钮越界：" + vis;

                return null;
            }
            catch (Exception e)
            {
                return "V08 验收异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
            }
        }

        /// <summary>
        /// V0.9 无头验收（最小 NPC 世界）：6 NPC 块渲染 / 新 NPC 个人事件互动（周砚·吴霜·秦小满）
        /// / 互动后记忆与关系变化 / 推演 3 日六 NPC 全部自主行动 / 档案页（境界+近事）
        /// / 存读档六 NPC 状态逐项复原。独立开局，不互扰。
        /// </summary>
        public string RunAcceptanceV09()
        {
            try
            {
                StartNewGame();
                CompleteQuestionnaireForTest();
                GameState st = _root.State;

                // —— 1. 6 NPC 块渲染 ——
                if (_npcLabels.Count != 6) return "NPC 摘要块数 ≠ 6（实得 " + _npcLabels.Count + "）";
                for (int i = 0; i < 6; i++)
                {
                    if (string.IsNullOrEmpty(_npcLabels[i].text)) return "NPC 摘要块 " + i + " 未渲染";
                    if (st.Npcs[DemoNpcIds[i]] == null) return "世界中缺 NPC：" + DemoNpcIds[i];
                }

                // —— 2. 周砚个人事件：关系 + 记忆 ——
                var zy = st.Npcs["zhouyan"];
                double zyRel0 = RelSum(zy);
                int zyMem0 = zy.Memory.EventMemoryIds.Count;
                VisitNpcForTest("zhouyan");
                var zyList = _npcEventSvc.AvailableEvents(st, "zhouyan", _content);
                // V1.0 起 demo 运行时注入第 2 个事件（ne_zhouyan_cishu），此处只要求冻结事件仍在表首段
                bool hasShidao = false;
                foreach (var e in zyList) if (e.Id == "ne_zhouyan_shidao") { hasShidao = true; break; }
                if (!hasShidao) return "周砚个人事件缺失（" + zyList.Count + "）";
                OnPickNpcEvent("ne_zhouyan_shidao");
                OnChooseNpcEvent(_curNpcEv.Options[0].Id);
                if (RelSum(st.Npcs["zhouyan"]) <= zyRel0) return "周砚互动后关系未变化";
                if (st.Npcs["zhouyan"].Memory.EventMemoryIds.Count != zyMem0 + 1)
                    return "周砚未记住此事";

                // —— 3. 吴霜 / 秦小满 各互动一次（须先点选 NPC，actorId 才与事件匹配）——
                double wsRel0 = RelSum(st.Npcs["wushuang"]);
                VisitNpcForTest("wushuang");
                OnPickNpcEvent("ne_wushuang_zengcao");
                OnChooseNpcEvent(_curNpcEv.Options[0].Id);
                if (RelSum(st.Npcs["wushuang"]) <= wsRel0) return "吴霜互动后关系未变化";

                double qxRel0 = RelSum(st.Npcs["qinxiaoman"]);
                VisitNpcForTest("qinxiaoman");
                OnPickNpcEvent("ne_qinxiaoman_douqu");
                OnChooseNpcEvent(_curNpcEv.Options[0].Id);
                if (RelSum(st.Npcs["qinxiaoman"]) <= qxRel0) return "秦小满互动后关系未变化";

                // —— 4. 推演 3 日：6 NPC 全部产生自主行动快照 ——
                OnAdvanceTime(3);
                foreach (string id in DemoNpcIds)
                    if (st.Npcs[id].LastDecision == null)
                        return "推演 3 日后 " + id + " 无自主行动快照";

                // —— 5. 档案页渲染：境界 + 近事（记忆可视化）——
                VisitNpcForTest("zhouyan");
                _mode = UiMode.NpcList;
                RefreshEventArea();
                string visibleDossier="";
                foreach(var text in _optionHost.GetComponentsInChildren<Text>())
                    if(text.name=="NpcDossier")visibleDossier=text.text;
                if (!visibleDossier.Contains("炼气八层"))
                    return "周砚档案未显示境界";
                if (!visibleDossier.Contains("近事："))
                    return "周砚档案未显示近事（NPC 记忆未可视化）";
                if (!visibleDossier.Contains("心性："))
                    return "周砚档案未显示心性三轴";
                string vis = CheckOptionsVisible();
                if (vis != null) return "档案页按钮越界：" + vis;

                // —— 6. 存读档：6 NPC 状态逐项复原 ——
                OnSave();
                var t0 = st.World.Time;
                var mood0 = new double[6]; var rel0 = new double[6]; var mem0 = new int[6];
                for (int i = 0; i < 6; i++)
                {
                    NpcState n = st.Npcs[DemoNpcIds[i]];
                    mood0[i] = n.Mood;
                    rel0[i] = RelSum(n);
                    mem0[i] = n.Memory.EventMemoryIds.Count;
                }
                StartNewGame();
                OnLoad();
                GameState st2 = _root.State;
                for (int i = 0; i < 6; i++)
                {
                    NpcState n = st2.Npcs[DemoNpcIds[i]];
                    if (n.Mood != mood0[i] || RelSum(n) != rel0[i]
                        || n.Memory.EventMemoryIds.Count != mem0[i])
                        return "读档后 NPC 状态不一致：" + DemoNpcIds[i];
                }
                if (!st2.World.Time.Equals(t0)) return "读档后时间不一致";

                return null;
            }
            catch (Exception e)
            {
                return "V09 验收异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
            }
        }

        /// <summary>
        /// V0.95 无头验收（最小战斗）：非法地点拒绝 / 开战先手骰 / 循环攻击至终局
        /// / 结算落状态（胜→掉落+心境，败→心境，逃→心境）/ 技能单次限制 / 逃跑可脱战
        /// / 战斗页按钮可见性 / 战斗态不入档（存读档不受影响）。独立开局，不互扰。
        /// </summary>
        public string RunAcceptanceV095()
        {
            try
            {
                StartNewGame();
                CompleteQuestionnaireForTest();
                GameState st = _root.State;

                // —— 1. 非战斗地点：挑战不可用，Start 零副作用 ——
                if (CombatService.IsCombatZone(st.Player.Location)) return "外门不应是战斗地点";
                if (CombatService.Start(st, "qingxuan_outer", _root.Rng) != null) return "非战斗地点开战应拒绝";
                if (CombatService.PlayerAct(st, null, "attack", _root.Rng) != null) return "空战斗态行动应拒绝";

                // —— 2. 断剑崖开战（饿狼）——
                DailyActionService.Move(st, "duanjianya");
                int ap0 = DailyActionService.ApLeft(st);
                int gu0 = ResOf(st, "lingGu");
                double mood0 = st.Player.Mood;
                OnStartCombat();
                if (_combat == null) return "断剑崖开战失败";
                if (_combat.EnemyId != "ewolf") return "断剑崖敌人应为饿狼";
                if (_combat.Log.Count < 2) return "开战缺先手骰战报";
                if (DailyActionService.ApLeft(st) != ap0 - 1) return "迎战应恰好消耗 1 行动点";

                // —— 3. 战斗页按钮可见性（4 钮；同帧内旧面板按钮尚未帧末销毁，按文本集合断言）——
                var btnNames = new HashSet<string>();
                for (int i = 0; i < _optionHost.childCount; i++)
                {
                    var t = _optionHost.GetChild(i).GetComponentInChildren<Text>();
                    if (t != null && _optionHost.GetChild(i).gameObject.activeInHierarchy) btnNames.Add(_optionHost.GetChild(i).name);
                }
                if (!btnNames.Contains("Opt_攻击") || !btnNames.Contains("Opt_防御")
                    || !btnNames.Contains("Opt_技能") || !btnNames.Contains("Opt_撤退"))
                    return "战斗页按钮缺失：" + string.Join("｜", new List<string>(btnNames).ToArray());
                string vis = CheckOptionsVisible();
                if (vis != null) return "战斗按钮越界：" + vis;

                // —— 4. 攻防推进（若前两拍即分胜负则直接进入收尾）——
                OnCombatAct("attack");
                if (!_combat.Over) OnCombatAct("defend");
                if (!_combat.Over)
                    CombatService.PlayerAct(st, _combat, CombatService.SkillSword, _root.Rng);
                string again = _combat.Over
                    ? null
                    : CombatService.PlayerAct(st, _combat, CombatService.SkillSword, _root.Rng);
                if (again != null && !again.Contains("不能再施")) return "剑气斩应限本场一次";

                // —— 5. 循环攻击至终局（HP<40% 时优先导引术回春）——
                int guard = 0;
                while (!_combat.Over && guard++ < 60)
                {
                    string act = _combat.PlayerHp < _combat.PlayerHpMax * 2 / 5 && !_combat.SkillsUsed.Contains(CombatService.SkillQi)
                        ? CombatService.SkillQi : "attack";
                    CombatService.PlayerAct(st, _combat, act, _root.Rng);
                }
                if (!_combat.Over) return "60 回合内未分胜负";
                if (_combat.Outcome != "win" && _combat.Outcome != "lose") return "纯攻防终局应 win/lose（实得 " + _combat.Outcome + "）";
                string outcome1 = _combat.Outcome;
                if (_combat.Round < 1) return "回合数异常（" + _combat.Round + "）";

                // —— 6. 收尾结算：按结局断言落状态 ——
                OnCombatFinish();
                if (_combat != null) return "收尾后战斗态未清空";
                if (_mode != UiMode.Free) return "收尾后未回日常行止";
                double moodDelta = st.Player.Mood - mood0;
                if (outcome1 == "win")
                {
                    if (ResOf(st, "lingGu") != gu0 + 2) return "胜后未获灵谷掉落";
                    if (moodDelta < 0) return "胜后心境不应下降";
                }
                else if (JsNum.R1(moodDelta) > -0.5) return "败后心境应下降";

                // —— 7. 技能单次（后山入魔修士 18HP：一剑 2d6 ≤ 12，必不秒杀，测试确定）——
                DailyActionService.Move(st, "qingxuan_hou");
                OnStartCombat();
                if (_combat == null || _combat.EnemyId != "edemon") return "后山开战失败";
                CombatService.PlayerAct(st, _combat, CombatService.SkillSword, _root.Rng);
                int skillRound=_combat.Round;
                string again2 = _combat.Over
                    ? null
                    : CombatService.PlayerAct(st, _combat, CombatService.SkillSword, _root.Rng);
                if (again2 != null || _combat.Round!=skillRound) return "已用剑气斩应被拒绝，且不消耗回合";
                int finishGuard=0;
                while(!_combat.Over && finishGuard++<60) CombatService.PlayerAct(st,_combat,"attack",_root.Rng);
                if(!_combat.Over)return "技能验收战斗未结算";
                OnCombatFinish();

                // —— 8. 逃跑可脱战（小镇散修，循环逃跑）——
                DailyActionService.Move(st, "xiaozhen");
                OnStartCombat();
                if (_combat == null || _combat.EnemyId != "erogue") return "小镇开战失败";
                double mood1 = st.Player.Mood;
                guard = 0;
                while (!_combat.Over && guard++ < 50)
                    CombatService.PlayerAct(st, _combat, "flee", _root.Rng);
                if (!_combat.Over || _combat.Outcome != "flee") return "50 次逃跑内未脱战（结局 " + (_combat.Outcome ?? "?") + "）";
                OnCombatFinish();
                if (JsNum.R1(st.Player.Mood - mood1) > -0.5) return "脱战后心境应 −1";

                // —— 9. 战斗态不入档：存读档不受影响 ——
                OnSave();
                var t0 = st.World.Time;
                StartNewGame();
                OnLoad();
                var st2 = _root.State;
                if (!st2.World.Time.Equals(t0)) return "读档后时间不一致";
                if (st2.Player.Location != "xiaozhen") return "读档后地点不一致";

                return null;
            }
            catch (Exception e)
            {
                return "V095 验收异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
            }
        }

        /// <summary>
        /// V1.0 无头验收（第一章内容）：演示层注入计数（主线 13 / NPC 事件 12 / 随机 10 / 敌人 5）
        /// / 主线推进跨过原 5 事件进入新增事件 / 注入 NPC 事件实跑结算 / 随机事件 RunEventOption
        /// 管线（success 落 flag + blocked 零副作用）/ 新增战斗地点可开战 / 存读档含新 flag。
        /// </summary>
        public string RunAcceptanceV100()
        {
            try
            {
                StartNewGame();
                GameState st = _root.State;

                // —— 1. 内容注入计数 ——
                if (_content.Events.Count != 13) return "主线事件应 13（实得 " + _content.Events.Count + "）";
                if (_content.Quiz.Count != 4) return "问卷应 4（实得 " + _content.Quiz.Count + "）";
                if (_content.NpcEvents.Count != 12) return "NPC 事件应 12（实得 " + _content.NpcEvents.Count + "）";
                if (_randomEvents == null || _randomEvents.Count != 10) return "随机事件应 10";
                if (CombatService.Enemies.Length != 5) return "敌人应 5（实得 " + CombatService.Enemies.Length + "）";
                if (CombatService.EnemyAt("lingtian") == null || CombatService.EnemyAt("danfang") == null)
                    return "新增战斗地点（灵田/丹房）未登记";

                // —— 2. 主线推进：跨过原 5 事件（quiz 4 + e1..e5 = 9 步）进入新增 e6 ——
                // 推进判定用 (phase, step) 二元组：quiz_4 完成时 phase 切 event 且 step 重置，不满足 step+1。
                EventDefinition reached = null;
                int guard = 0;
                while (guard++ < 20)
                {
                    EventDefinition ev = _playerSvc.CurrentEvent(st, _content);
                    if (ev == null) return "主线提前走完（步 " + st.Step + "）";
                    if (ev.Id == "e6_fangshi") { reached = ev; break; }
                    var vs = _playerSvc.CurrentOptions(st, ev);
                    bool advanced = false;
                    foreach (var v in vs)
                    {
                        if (!v.Available) continue;
                        string phaseBefore = st.Phase;
                        int stepBefore = st.Step;
                        OnChooseMainline(ev.Id, v.Opt.Id);
                        if (st.Phase != phaseBefore || st.Step != stepBefore) { advanced = true; break; }
                    }
                    if (!advanced) return "事件 " + ev.Id + " 所有可用选项均受阻";
                }
                if (reached == null) return "20 步内未推进到新增主线事件 e6_fangshi";
                bool hasE13 = false;
                foreach (var e in _content.Events) if (e.Id == "e13_dongxin") { hasE13 = true; break; }
                if (!hasE13) return "缺新增主线事件 e13_dongxin";

                // —— 3. NPC 事件计数（demo 运行时口径；Parity S13 断言仍为冻结口径，互不影响）——
                if (_npcEventSvc.AvailableEvents(st, "liqing", _content).Count != 2) return "李青应有 2 事件";
                if (_npcEventSvc.AvailableEvents(st, "chenmo", _content).Count != 2) return "陈墨应有 2 事件";
                if (_npcEventSvc.AvailableEvents(st, "qinxiaoman", _content).Count != 2) return "小满应有 2 事件";
                if (_npcEventSvc.AvailableEvents(st, "sun7", _content).Count != 2) return "孙七应仍 2";
                if (_npcEventSvc.AvailableEvents(st, "wang5", _content).Count != 0) return "王五应仍 0";

                // —— 4. 注入 NPC 事件实跑（陈墨把风 ne_a：陈墨灵谷 +2、心境 +1）——
                DailyActionService.Move(st,"qingxuan_outer"); // 拜访入口要求在外门，前面的主线可能改变地点
                VisitNpcForTest("chenmo");
                OnPickNpcEvent("ne_chenmo_bafeng");
                if (_curNpcEv == null) return "注入 NPC 事件 ne_chenmo_bafeng 未找到";
                int guNpc0 = st.Npcs["chenmo"].Resources.LingGu;
                int guPlayer0=ResOf(st,"lingGu");
                double moodNpc0 = st.Npcs["chenmo"].Mood;
                OnChooseNpcEvent("ne_a");
                if (st.Npcs["chenmo"].Resources.LingGu != guNpc0 - 2 || ResOf(st,"lingGu")!=guPlayer0+2) return "把风报酬未转给玩家";
                if (st.Npcs["chenmo"].Mood != JsNum.Clamp(moodNpc0 + 1, 0, 100)) return "把风结算：陈墨心境未 +1";

                // —— 5. 随机事件 success 路径（r4_a 收贿：spiritStone +2 + flag 落地）——
                EventDefinition randEv = null;
                foreach (var e in _randomEvents) if (e.Id == "r4_shoului") { randEv = e; break; }
                if (randEv == null) return "缺随机事件 r4_shoului";
                _curRandomEv = randEv;
                _mode = UiMode.RandomEvent;
                RefreshEventArea();
                var btns = new HashSet<string>();
                for (int i = 0; i < _optionHost.childCount; i++)
                {
                    var t = _optionHost.GetChild(i).GetComponentInChildren<Text>();
                    if (t != null) btns.Add(t.text);
                }
                if (!btns.Contains("收下灵石，「尽力而为」") || !btns.Contains("［暂且避开］"))
                    return "随机事件页按钮缺失";
                int stone0 = ResOf(st, "spiritStone");
                OnChooseRandom("r4_a");
                if (ResOf(st, "spiritStone") != stone0 + 2) return "收贿灵石未 +2";
                if (!st.Player.Flags.ContainsKey("took_bribe")) return "收贿 flag 未落地";
                if (_mode != UiMode.Free || _curRandomEv != null) return "随机事件后未回日常行止";

                // —— 6. 随机事件 blocked 零副作用（灵谷清零 → r2_a 分谷受阻，世界不变）——
                EventDefinition randGive = null;
                foreach (var e in _randomEvents) if (e.Id == "r2_kuji") { randGive = e; break; }
                if (randGive == null) return "缺随机事件 r2_kuji";
                st.Player.Resources["lingGu"] = 0;
                double mood0 = st.Player.Mood;
                _curRandomEv = randGive;
                _mode = UiMode.RandomEvent;
                RefreshEventArea();
                OnChooseRandom("r2_a");
                if (ResOf(st, "lingGu") != 0) return "blocked 后灵谷被改动";
                if (JsNum.R1(st.Player.Mood - mood0) != 0) return "blocked 后心境被改动";
                if (_mode != UiMode.RandomEvent || _curRandomEv != randGive) return "blocked 后丢失可替代的事件选项";
                OnChooseRandom("r2_b");
                if (_mode != UiMode.Free || _curRandomEv != null) return "blocked 后不能改选拒绝";

                // —— 7. 新增战斗地点：灵田山魈可开战至终局 ——
                OnEndDay(); // 前面的真实合作已消耗行动；独立战斗样例从次日开始。
                DailyActionService.Move(st, "lingtian");
                OnStartCombat();
                if (_combat == null || _combat.EnemyId != "esoul") return "灵田山魈开战失败";
                guard = 0;
                while (!_combat.Over && guard++ < 60)
                    CombatService.PlayerAct(st, _combat, "attack", _root.Rng);
                if (!_combat.Over) return "60 回合内未分胜负（山魈）";
                OnCombatFinish();
                if (_combat != null) return "山魈战后战斗态未清空";

                // —— 8. 存读档：V1.0 新 flag 随档复原 ——
                OnSave();
                var t0 = st.World.Time;
                int stone1 = ResOf(st, "spiritStone");
                StartNewGame();
                OnLoad();
                var st2 = _root.State;
                if (!st2.World.Time.Equals(t0)) return "读档后时间不一致";
                if (ResOf(st2, "spiritStone") != stone1) return "读档后灵石不一致";
                if (!st2.Player.Flags.ContainsKey("took_bribe")) return "读档后 flag 丢失";

                // —— 9. 美术接线：背景/头像/图标加载（美术缺失不阻断游戏，但本轮应已就位）——
                if (ArtSprite("bg_waimen") == null) return "背景图 bg_waimen 未加载";
                if (ArtSprite("av_player") == null) return "头像 av_player 未加载";
                if (ArtSprite("av_sun7") == null) return "头像 av_sun7 未加载";
                if (ArtSprite("ic_zhuji_dan") == null) return "图标 ic_zhuji_dan 未加载";
                if (_bgImage == null || _bgImage.sprite == null) return "全屏背景未接线";
                if (_playerAvatar == null || _playerAvatar.sprite == null) return "玩家头像未接线";
                Image av7;
                if (!_npcAvatars.TryGetValue("sun7", out av7) || av7.sprite == null) return "孙七头像未接线";

                // —— 10. 音频接线：BGM 源 + 音效/乐曲加载（缺失静默不阻断，但本轮应已就位）——
                if (_bgm == null) return "BGM 源未创建";
                var musicFailure = RunMusicAcceptance();
                if (musicFailure != null) return musicFailure;

                if (Resources.Load<AudioClip>("Audio/ui_click") == null) return "音效 ui_click 未加载";
                if (Resources.Load<AudioClip>("Audio/ui_dice") == null) return "音效 ui_dice 未加载";

                return null;
            }
            catch (Exception e)
            {
                return "V100 验收异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
            }
        }

        public string RunAcceptance()
        {
            try
            {
                var portraitFailure=RunPortraitAcceptance();if(portraitFailure!=null)return "整图立绘："+portraitFailure;
                var creationFailure=RunCreationAcceptance();if(creationFailure!=null)return "角色创建："+creationFailure;
                var windowFailure=RunWindowsAcceptance();
                if(windowFailure!=null)return windowFailure;
                var qualityFailure=RunQualityAcceptance();
                if(qualityFailure!=null)return qualityFailure;
                var regionalFailure=RunRegionalAcceptance();
                if(regionalFailure!=null)return regionalFailure;
                var expeditionFailure=RunExpeditionAcceptance();
                if(expeditionFailure!=null) return expeditionFailure;
                var settingsFailure = RunSettingsLayoutAcceptance();
                if(settingsFailure!=null) return settingsFailure;
                var storyVisitFailure = RunStoryAndVisitAcceptance();
                if (storyVisitFailure != null) return storyVisitFailure;
                var outcomeFailure = RunOutcomeContextAcceptance();
                if (outcomeFailure != null) return outcomeFailure;
                var interfaceFailure = RunInterfaceAcceptance();
                if (interfaceFailure != null) return interfaceFailure;
                var musicFailure = RunMusicAcceptance();
                if (musicFailure != null) return musicFailure;
                var st = _root.State;

                // —— 1. 主线选择 ——
                EventDefinition ev = _playerSvc.CurrentEvent(st, _content);
                if (ev == null) return "开局无主线事件";
                var views = _playerSvc.CurrentOptions(st, ev);
                if (views.Count == 0) return "主线事件无选项";
                // 视觉断言：选项按钮必须真实落在中心区可见范围内（防"按钮跑到屏幕外"）
                string visErr = CheckOptionsVisible();
                if (visErr != null) return visErr;
                int stepBefore = st.Step;
                string evId = ev.Id;
                string optId = views[0].Opt.Id;
                OnChooseMainline(evId, optId);
                if (_root.State.Step != stepBefore + 1)
                    return "主线选择后 step 未推进（首选项意外 blocked）";

                CompleteQuestionnaireForTest();

                // —— 2. NPC 记住玩家（孙七·叙旧）——
                var npc = _root.State.Npcs["sun7"];
                double relBefore = RelSum(npc);
                VisitNpcForTest("sun7");
                var list = _npcEventSvc.AvailableEvents(_root.State, "sun7", _content);
                if (list.Count == 0) return "孙七无可互动事件";
                string firstEventId = "ne_sun7_xujiu";
                bool found = false;
                foreach (var e in list) if (e.Id == firstEventId) { found = true; break; }
                if (!found) firstEventId = list[0].Id;
                OnPickNpcEvent(firstEventId);
                if (_curNpcEv == null || _curNpcEv.Options.Count == 0)
                    return "NPC 事件无选项";
                OnChooseNpcEvent(_curNpcEv.Options[0].Id);
                npc = _root.State.Npcs["sun7"];
                if (RelSum(npc) <= relBefore)
                    return "互动后关系数值未增加（NPC 未记住玩家）";

                // —— 3. 时间推进 → NPC 自主行动 ——
                OnAdvanceTime(1);
                bool anyActed = false;
                foreach (string id in DemoNpcIds)
                {
                    if (_root.State.Npcs[id].LastDecision != null) { anyActed = true; break; }
                }
                if (!anyActed) return "推进 1 天后无任何 NPC 产生行动快照";

                // —— 4. 再次互动：先验证 blocked（孙七·种子，灵谷 0）——
                double relBeforeBlocked = RelSum(_root.State.Npcs["sun7"]);
                VisitNpcForTest("sun7");
                var zhongzi = _npcEventSvc.FindEvent(_content, "ne_sun7_zhongzi");
                if (zhongzi != null)
                {
                    _curNpcEv = zhongzi;
                    _mode = UiMode.NpcEvent;
                    OnChooseNpcEvent(zhongzi.Options[0].Id);
                    if (RelSum(_root.State.Npcs["sun7"]) != relBeforeBlocked)
                        return "blocked 互动不应改变关系";
                }
                // 再做一次成功互动
                double relBefore2 = RelSum(_root.State.Npcs["sun7"]);
                OnPickNpcEvent("ne_sun7_xujiu");
                OnChooseNpcEvent(_curNpcEv.Options[0].Id);
                if (RelSum(_root.State.Npcs["sun7"]) <= relBefore2)
                    return "第二次成功互动后关系未继续变化";

                // —— 5. 保存 → 新游戏（制造差异）→ 读取 → 继续 ——
                var savedTime = _root.State.World.Time;
                int savedStep = _root.State.Step;
                string savedPhase = _root.State.Phase;
                double savedMood = JsNum.R1(_root.State.Player.Mood);
                double savedRel = RelSum(_root.State.Npcs["sun7"]);
                OnSave();

                StartNewGame();
                if (_root.State.Step == savedStep && _root.State.Phase == savedPhase && JsNum.R1(_root.State.Player.Mood) == savedMood)
                    return "新游戏未使状态重置，无法验证读档";

                OnLoad();
                if (_root.State.Step != savedStep
                    || JsNum.R1(_root.State.Player.Mood) != savedMood
                    || !_root.State.World.Time.Equals(savedTime)
                    || RelSum(_root.State.Npcs["sun7"]) != savedRel)
                    return "读档后状态与存档不一致";

                // 继续游戏
                OnAdvanceTime(1);
                if (_root.State == null) return "读档后继续推进失败";

                // —— 6. 终局闭环：走完全部主线 → 突破 → 筑基之问 → 结局 ——
                _mode = UiMode.Mainline;
                int guard = 0;
                while (guard++ < 30)
                {
                    EventDefinition ev2 = _playerSvc.CurrentEvent(_root.State, _content);
                    if (ev2 == null) break;
                    var views2 = _playerSvc.CurrentOptions(_root.State, ev2);
                    if (views2.Count == 0) return "事件无选项：" + ev2.Id;
                    int stepBefore2 = _root.State.Step;
                    bool advanced = false;
                    for (int oi = 0; oi < views2.Count && !advanced; oi++)
                    {
                        string e2 = ev2.Id;
                        string o2 = views2[oi].Opt.Id;
                        OnChooseMainline(e2, o2);
                        advanced = _root.State.Step != stepBefore2;
                    }
                    if (!advanced) return "事件所有选项均受阻：" + ev2.Id;
                }
                if (_root.State.Player.Breakthrough == null)
                    return "全部主线后未产生突破快照（突破判定未接入）";
                if (_root.State.Player.AcceptAns != null)
                    return "尚未作答却已有结局";
                if (_root.State.Phase != "event")
                    return "终局阶段异常：" + _root.State.Phase;

                OnAnswerFinalQuestion("accept");
                if (_ending == null || string.IsNullOrEmpty(_ending.Title))
                    return "筑基之问未产出结局";
                if (_root.State.Player.AcceptAns != "accept")
                    return "自答未写入状态";
                bool endFail = _ending.Title == "突破失败" || _ending.Title == "走火入魔";
                string realmAfter = _root.State.Player.Cultivation.RealmId;
                if (!endFail && realmAfter != "zhuji")
                    return "成功结局未跃迁筑基（当前 " + realmAfter + "）";
                if (endFail && realmAfter != "lianqi")
                    return "失败结局不应跃迁（当前 " + realmAfter + "）";
                if (JsNum.R1(_root.State.Player.FinalDemon) != JsNum.R1(_ending.FinalDemon))
                    return "终局心魔未写回状态";

                // 结局后世界继续运转
                OnAdvanceTime(1);
                bool anyActed2 = false;
                foreach (string id in DemoNpcIds)
                {
                    if (_root.State.Npcs[id].LastDecision != null) { anyActed2 = true; break; }
                }
                if (!anyActed2) return "结局后推进 1 天无 NPC 行动";

                return null;
            }
            catch (Exception e)
            {
                return "验收抛出异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
            }
        }

        /// <summary>
        /// 视觉断言（测试钩子）：_optionHost 下全部选项按钮必须落在中心区世界矩形内、尺寸正常。
        /// 用于无头验收发现"宿主未拉伸→按钮堆到屏幕外"这类纯布局问题。
        /// </summary>
        private string CheckOptionsVisible()
        {
            if (_root.State.Phase == "quiz")
            {
                if (_quizButtons.Count != _playerSvc.CurrentEvent(_root.State, _content).Options.Count) return "问卷选项数量不正确";
                foreach (var go in _quizButtons) if (!go.activeSelf) return "问卷选项不可见";
                return null;
            }
            var center = _optionHost.parent as RectTransform;
            if (center == null) return "中心区缺失";
            if (_optionHost.childCount == 0) return "选项未渲染（无按钮）";

            var c = new Vector3[4];
            center.GetWorldCorners(c); // 0 左下 / 1 左上 / 2 右上 / 3 右下
            for (int i = 0; i < _optionHost.childCount; i++)
            {
                if (!_optionHost.GetChild(i).gameObject.activeInHierarchy) continue;
                var rt = _optionHost.GetChild(i) as RectTransform;
                if (_optionHost.GetChild(i).GetComponent<Button>() == null) continue;
                if (rt == null) return "选项不是 RectTransform：" + _optionHost.GetChild(i).name;
                var b = new Vector3[4];
                rt.GetWorldCorners(b);
                double w = rt.rect.width;    // 逻辑尺寸（不经 Canvas 缩放）
                double h = rt.rect.height;
                if (w < 80 || h < 30) return "选项按钮尺寸异常（宽 " + w + " 高 " + h + "）";
                if (b[0].y < c[0].y - 1.0 || b[1].y > c[1].y + 1.0
                    || b[0].x < c[0].x - 1.0 || b[2].x > c[2].x + 1.0)
                    return "选项按钮超出中心区可见范围：" + rt.name;
            }
            return null;
        }

        private static double RelSum(NpcState n)
        {
            RelationshipState rel;
            if (!n.Relationships.TryGetValue("player", out rel)) return 0d;
            return JsNum.R1(rel.Familiarity) + JsNum.R1(rel.Trust) + JsNum.R1(rel.Attitude);
        }

        // ════════════════════════════════════════════════════════════════
        // V1.1 情境问心（Part 2 · 场景选择题，强证据）—— 演示层（不触碰冻结内核）
        // ════════════════════════════════════════════════════════════════

        /// <summary>行动成功后按概率触发「情境问心」（从未触发池抽一）。命中 → 进入 SceneQuiz 页。</summary>
        private bool TryTriggerSceneQuiz()
        {
            if (_sceneQuiz == null || _sceneQuiz.Count == 0) return false;
            if (_root.Rng.NextUnit() >= SceneQuizChance) return false;
            var pool = new List<EventDefinition>();
            foreach (var e in _sceneQuiz)
                if (!_sceneSeen.Contains(e.Id)&&!_root.State.Player.Flags.ContainsKey("side_done_"+e.Id)) pool.Add(e);
            if (pool.Count == 0) return false;
            _curSceneEv = pool[(int)(_root.Rng.NextUnit() * pool.Count)];
            _sceneSeen.Add(_curSceneEv.Id);
            _mode = UiMode.SceneQuiz;
            RefreshAll("行至此处，心底泛起一念……");
            return true;
        }

        /// <summary>情境问心选项：走冻结 RunEventOption（Phase=="event" → 强证据，修正预设认知）。</summary>
        private void OnChooseSceneQuiz(string optId)
        {
            if (_curSceneEv == null) return;
            if(ActionSceneService.Pending(_root.State)&&ActionSceneService.Visible(_root.State,_actionScenes)==_curSceneEv)
            {ChooseActionScene(optId);return;}
            if(TryStoryDice(_curSceneEv,optId,()=>OnChooseSceneQuiz(optId)))return;
            EventOption opt = null;
            foreach (EventOption o in _curSceneEv.Options)
                if (o.Id == optId) { opt = o; break; }
            if (opt == null) return;

            ActionResult r = _playerSvc.RunSideOption(_root.State, _curSceneEv, opt, _cfg, _content, _root.Rng,_storyAssist);
            _lastStoryRoll=r;
            if (r.Status == ResultStatus.Succeeded) PlaySfx("ui_success");
            else if (r.Status == ResultStatus.Failed) PlaySfx("ui_fail");
            string tail = r.Status == ResultStatus.Blocked ? "受阻：" + r.Reason : "（此念已入问心镜）";
            if(r.Status==ResultStatus.Blocked){RefreshAll("受阻："+r.Reason);return;}
            _curSceneEv = null;
            _mode = UiMode.Free;
            RefreshAll("问心已答 " + tail);
        }

        /// <summary>情境问心渲染页。</summary>
        private void RenderSceneQuizPanel(GameState st)
        {
            if(ActionSceneService.Visible(st,_actionScenes)!=null){RenderActionScene(st);return;}
            if (_curSceneEv == null) { _mode = UiMode.Free; RenderDailyPanel(st); return; }
            _stageText.text = "情境问心 · 修正认知";
            _eventTitle.text = _curSceneEv.Title;
            _eventTitle.color = Gold;
            _diceLine.text = "";
            _feedbackLine.text = "";
            _reactionLine.text = "";
            SetBody(136, 300, 26);
            _eventText.text = EventTextResolver.Resolve(_curSceneEv, st);
            float y = 450;
            foreach (EventOption o in _curSceneEv.Options)
            {
                string optId = o.Id;
                MakeOptionButton(o.Text, ref y, () => OnChooseSceneQuiz(optId));
            }
        }

        // ════════════════════════════════════════════════════════════════
        // V1.1 自由主线 · 剧情节点（把冻结 event 序列按自由节奏穿插）
        // ════════════════════════════════════════════════════════════════

        /// <summary>剧情节点闸门：末拍节点需修为圆满才放行（防止剧情跑满自动触发突破）。</summary>
        private bool StoryGateOpen(GameState st)
        {
            if(st.Player.Breakthrough!=null||st.Player.AcceptAns!=null)return true;
            if (st.Phase != "event") return true;
            int count = ActiveEventCount(st);
            if (count > 0 && st.Step >= count - 1) return DailyActionService.CultReady(st);
            return true;
        }

        /// <summary>「闭关 · 冲击筑基」：修为圆满后【直接】冲击筑基（不再强制走剧情选择题）。</summary>
        private void OnCloseupBreakthrough()
        {
            GameState st = _root.State;
            if (st.Player.Breakthrough != null)      // 已判定过：回主线看突破卡（属正常前进一步）
            {
                _mode = UiMode.Mainline;
                RefreshEventArea();
                return;
            }
            if (st.Phase == "quiz")                  // 防御：预设问心未答完，明确提示（旧版此处静默切回选择题）
            {
                SetResult("开局的「入道问心」尚未答完——先答完预设问心，方可闭关冲击筑基。");
                RefreshEventArea();
                return;
            }
            if (!DailyActionService.CultReady(st))
            {
                SetResult("修为未圆满（" + DailyActionService.CultProgress(st) + "/" + DailyActionService.CultNeed
                    + "），需继续修炼或服丹。");
                RefreshEventArea();
                return;
            }
            if(!_storyDiceExecuting && (!AutomatedRun||_storyDiceProbe))
            {OpenStoryDice("闭关冲关","运转周天，冲击筑基",new CheckDef{Dice="d20",Type="breakthrough",Label="气机判定",Preparation="此骰只影响临场评分；不是单看骰点决定成败。"},OnCloseupBreakthrough);return;}
            ActionResult br = _playerSvc.TryBreakthrough(st, _cfg, _content, _root.Rng);
            _lastStoryRoll=br;
            // 未产出突破快照（blocked / 异常）→ 留在日常面板并说明原因，绝不静默切回剧情选择题
            if (br == null || st.Player.Breakthrough == null)
            {
                SetResult(br != null && !string.IsNullOrEmpty(br.Reason)
                    ? "闭关受阻：" + br.Reason
                    : "闭关受阻：气机未聚，暂不可冲击筑基。");
                RefreshEventArea();
                return;
            }
            _mode = UiMode.Mainline;
            RefreshAll("气机涌动，闭关冲关，筑基在望……");
        }

        /// <summary>「行走剧情」：放开下一个剧情节点（可选支线，不触发突破）。</summary>
        private void OnAdvanceStory()
        {
            GameState st = _root.State;
            if (st.Phase == "quiz")                  // 防御：明确提示而非静默切回
            {
                SetResult("开局的「入道问心」尚未答完——先答完预设问心，再来行走剧情。");
                RefreshEventArea();
                return;
            }
            if (!StoryGateOpen(st))
            {
                SetResult("此处剧情需先修为圆满（" + DailyActionService.CultProgress(st) + "/" + DailyActionService.CultNeed
                    + "）。");
                RefreshEventArea();
                return;
            }
            _mode = UiMode.Mainline;
            var destination=_playerSvc.CurrentEvent(st,_content)?.Guide?.Location;
            if(st.Player.Breakthrough==null&&st.Player.AcceptAns==null&&!ActionSceneService.Pending(st)&&destination!=null&&(!AutomatedRun||_dialogueProbe))
                DailyActionService.Move(st,destination);
            RefreshAll(null);
        }

        // ════════════════════════════════════════════════════════════════
        // V1.1 服丹积修（背包可交互）
        // ════════════════════════════════════════════════════════════════

        private static int PillGain(string itemId)
        {
            switch (itemId)
            {
                case "cuigu_cao": return 5;    // 淬骨草
                case "yangqi_dan": return 6;
                case "zhuji_dan": return 20;   // 筑基丹
                default: return 0;
            }
        }

        /// <summary>为背包中可服丹药补「服用」按钮。</summary>
        private void AddPillUseButtons(GameState st, ref float y)
        {
            foreach (var kv in st.Player.Items)
            {
                if (kv.Value <= 0) continue;
                int gain = PillGain(kv.Key);
                if (gain <= 0) continue;
                string itemId = kv.Key;
                MakeOptionButton("服用 " + _content.ItemName(itemId) + "（修为 +" + gain + "）",
                    ref y, () => OnUsePill(itemId));
            }
        }

        private void OnUsePill(string itemId)
        {
            GameState st = _root.State;
            int v;
            if (!st.Player.Items.TryGetValue(itemId, out v) || v <= 0)
            {
                SetResult("此物已尽。");
                RefreshEventArea();
                return;
            }
            int gain = PillGain(itemId);
            if (gain <= 0) { SetResult("此物现在服不得。"); RefreshEventArea(); return; }
            if (DailyActionService.CultReady(st))
            {
                RefreshAll("筑基准备已满，此时服用不会再增加准备，丹药已保留。");
                return;
            }
            st.Player.Items[itemId] = v - 1;
            DailyActionService.AddCultProgress(st, gain);
            PlaySfx("ui_success");
            RefreshAll("服下" + _content.ItemName(itemId) + "，修为 +" + gain
                + "（" + DailyActionService.CultProgress(st) + "/" + DailyActionService.CultNeed + "）。");
        }

        // ════════════════════════════════════════════════════════════════
        // V1.1 无头验收（情境问心 / 修为门槛 / 服丹 / 自由主线末拍闸门）
        // ════════════════════════════════════════════════════════════════

        public string RunAcceptanceV110()
        {
            try
            {
                StartNewGame();
                CompleteQuestionnaireForTest();
                GameState st = _root.State;

                // —— 1. 情境问心内容已注入 ——
                if (_sceneQuiz == null || _sceneQuiz.Count == 0) return "情境问心内容未注入";

                // —— 2. 预设问心（Phase quiz）走完 → event（自由主线）——
                int guard = 0;
                while (st.Phase == "quiz" && guard++ < 30)
                {
                    EventDefinition q = _playerSvc.CurrentEvent(st, _content);
                    if (q == null || q.Options.Count == 0) break;
                    OnChooseMainline(q.Id, q.Options[0].Id);
                }
                if (st.Phase != "event") return "预设问心未推进至 event 阶段";

                // —— 3. 服丹积修 ——
                int c0 = DailyActionService.CultProgress(st);
                st.Player.Items["zhuji_dan"] = 1;
                OnUsePill("zhuji_dan");
                if (DailyActionService.CultProgress(st) != c0 + 20) return "筑基丹修为增量应为 +20";
                if (st.Player.Items["zhuji_dan"] != 0) return "服丹未扣减物品";
                if (DailyActionService.CultReady(st)) return "初始不应修为圆满";

                // —— 4. 情境问心：直接触发并结算（强证据管线）——
                _curSceneEv = _sceneQuiz[0];
                _mode = UiMode.SceneQuiz;
                RefreshEventArea();
                OnChooseSceneQuiz(_sceneQuiz[0].Options[0].Id);
                if (_curSceneEv != null) return "情境问心未清空当前事件";

                // —— 5. 闭关门槛：修为未满 → 直接闭关应被拦下（不进突破页）——
                int c = ActiveEventCount(st);
                OnCloseupBreakthrough();
                if (st.Player.Breakthrough != null) return "修为未圆满却突破了";
                if (_mode == UiMode.Mainline) return "修为未圆满却进入了突破页";

                // —— 6. 剧情末拍闸门（修为未满时应关闭）——
                if (c > 0)
                {
                    st.Step = c - 1;   // 置于末拍
                    if (StoryGateOpen(st)) return "修为未圆满但末拍剧情闸门未关闭";
                }

                // —— 7. 修为补满 → 直接闭关冲击筑基（不再强制剧情选择题）——
                DailyActionService.AddCultProgress(st, DailyActionService.CultNeed);
                if (!DailyActionService.CultReady(st)) return "修为补满后仍未就绪";
                if (c > 0 && !StoryGateOpen(st)) return "修为圆满后末拍剧情闸门仍关闭";
                OnCloseupBreakthrough();
                if (st.Player.Breakthrough == null) return "闭关后未生成突破快照";
                if (_mode != UiMode.Mainline) return "突破后未展示突破卡";

                // —— 8. 修为进度入档可复原 ——
                OnSave();
                StartNewGame();
                OnLoad();
                if (DailyActionService.CultProgress(_root.State) != DailyActionService.CultNeed)
                    return "读档后修为进度未复原";

                return null;
            }
            catch (Exception e)
            {
                return "V110 验收异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
            }
        }

        // ════════════════════════════════════════════════════════════════
        // V1.2 无头验收（心境层次与境界解耦 / 阅历 / 资质 / 名声 / 存档复原）
        // ════════════════════════════════════════════════════════════════

        public string RunAcceptanceV120()
        {
            try
            {
                StartNewGame();
                CompleteQuestionnaireForTest();
                GameState st = _root.State;

                // —— 1. 初始：凡心 · 阅历 0 · 名声 0 · 资质由灵根派生（中品普通 → 5）——
                if (PathService.MindStage(st) != 1) return "初始心境层次应为凡心（1）";
                if (PathService.Experience(st) != 0) return "初始阅历应为 0";
                if (PathService.Fame(st) != 0) return "初始名声应为 0";
                if (PathService.Aptitude(st) != 5) return "灵根「中品普通」资质应为 5";
                if (PathService.ExpToNext(st) != PathService.MindThresholds[1]) return "初始距下一层次阅历应为 12";
                if (DailyActionService.CultReady(st)) return "初始修为不应圆满";

                // —— 2. 入世历练：一次日常行动 → 阅历 +1 ——
                int e0 = PathService.Experience(st);
                OnDaily(DailyActionService.ActCultivate);
                if (PathService.Experience(st) != e0 + 1) return "日常行动未累积阅历";

                // —— 3. 心境层次与境界解耦：只由阅历推动，不改变境界 ——
                if (PathService.AddExperience(st, 12) == null) return "阅历达标未推动心境层次";
                if (PathService.MindStage(st) != 2) return "阅历达标后心境层次应为定心（2）";
                string realmBefore = st.Player.Cultivation.RealmId;
                PathService.AddExperience(st, 100);
                if (PathService.MindStage(st) != PathService.MindMax) return "阅历充裕应至道心（5）";
                if (PathService.ExpToNext(st) != 0) return "已至道心仍报有待进阅历";
                if (st.Player.Cultivation.RealmId != realmBefore) return "心境层次推进不应改变境界";

                // —— 4. 资质只影响修炼速率，不参与境界/突破判定 ——
                if (PathService.ScaleCultGain(3, st) != 3) return "资质 5 时修炼增量应保持基准";
                st.Player.Flags[PathService.FlagAptitude] = new FlagValue(9);
                if (PathService.Aptitude(st) != 9) return "资质旗标覆盖未生效";
                if (PathService.ScaleCultGain(3, st) < 4) return "上品资质应加快修炼";
                st.Player.Flags.Remove(PathService.FlagAptitude);

                // —— 5. 名声（含上下界夹取）——
                PathService.AddFame(st, 30);
                if (PathService.Fame(st) != 30) return "名声累加错误";
                if (PathService.FameLabel(st) != "小有名气") return "名声 30 应显示「小有名气」";
                PathService.AddFame(st, 500);
                if (PathService.Fame(st) != 100) return "名声应夹取到上界 100";

                // —— 6. 新旗标随存读档复原（零 schema 变更的前提：走既有 Flags 通道）——
                int expSaved = PathService.Experience(st);
                OnSave();
                StartNewGame();
                if (PathService.Experience(_root.State) != 0) return "新游戏未重置阅历";
                OnLoad();
                GameState back = _root.State;
                if (PathService.Experience(back) != expSaved) return "读档后阅历未复原";
                if (PathService.MindStage(back) != PathService.MindMax) return "读档后心境层次未复原";
                if (PathService.Fame(back) != 100) return "读档后名声未复原";

                return null;
            }
            catch (Exception e)
            {
                return "V120 验收异常：" + e.GetType().Name + " " + e.Message
                    + (e.StackTrace != null ? "\n" + e.StackTrace : "");
            }
        }
    }

    /// <summary>
    /// PlayerPrefs 档位实现（接入层适配器，非核心系统；对应冻结件 localStorage 的 Unity 落地）。
    /// </summary>
    internal sealed class PlayerPrefsSlotStore : ISlotStore
    {
        public bool Has(int slot) { return PlayerPrefs.HasKey(SaveSlot.Key(slot)); }

        public string Get(int slot)
        {
            return Has(slot) ? PlayerPrefs.GetString(SaveSlot.Key(slot)) : null;
        }

        public void Set(int slot, string json)
        {
            PlayerPrefs.SetString(SaveSlot.Key(slot), json);
            PlayerPrefs.Save();
        }

        public void Remove(int slot) { PlayerPrefs.DeleteKey(SaveSlot.Key(slot)); }
    }
}

