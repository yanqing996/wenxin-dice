using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.State;

namespace WenxinMirror.UI
{
    // 整图立绘选择（2026-10-12）：替代战斗外捏脸的轻量外观方案。
    // 玩家从 3 张预绘立绘（av_player_0/1/2）中选择一张；选择存进 player.Flags 的
    // appearance.portrait（整数索引），不改存档格式；旧档无该字段时默认 0。
    // NPC 立绘统一走 av_<npcId> 整图（见 NpcAppearance）。
    // 旧捏脸页（FaceEdit.cs / DiyPortraitView / PortraitInterfaces）整体封存：
    // 源码保留、可由调试页与自验收入口打开，但新档与「修改立绘」流程不再进入。
    public sealed partial class DemoGameBootstrap
    {
        private const int PortraitCount = 3;
        private static readonly string[] PortraitNames = { "青衫执剑", "褐衣散人", "深袍抱卷" };

        private GameObject _portraitWindow;
        private RectTransform _portraitContents;
        private Image _portraitPreview;
        private Text _portraitCaption;
        private int _portraitDraft;          // 选择页内当前候选
        private Action _portraitOnConfirm;
        private bool _portraitFromNewSave;
        private int _portraitSlot;
        private int _pendingPortraitIndex = -1;   // >=0 时 BeginNewSlot 在重置后写入外观

        private sealed class PlayerPortraitImageSlot { public Image Image; public bool Avatar; }
        private readonly List<PlayerPortraitImageSlot> _playerPortraitImages = new List<PlayerPortraitImageSlot>();
        private int _playerPortraitIndex = -1;

        private static string PortraitSpriteName(int index)
        {
            return "av_player_" + Mathf.Clamp(index, 0, PortraitCount - 1);
        }

        // 读取主角当前立绘索引；状态未就绪或旧档无字段时为 0。
        private int PlayerPortraitIndex()
        {
            var p = _root != null && _root.State != null && _root.State.Player != null ? _root.State.Player : null;
            FlagValue v;
            if (p != null && p.Flags != null && p.Flags.TryGetValue("appearance.portrait", out v) && v.IsInt)
                return Mathf.Clamp(v.AsInt(), 0, PortraitCount - 1);
            return 0;
        }

        // 主角整图头像注册点（主页方块、HUD）：统一在此换图。
        private void RegisterPlayerPortraitImage(Image image, bool avatar)
        {
            if (image == null) return;
            image.preserveAspect = true;
            _playerPortraitImages.Add(new PlayerPortraitImageSlot { Image = image, Avatar = avatar });
        }

        // 载入/新建/修改后刷新主角立绘；索引不变则跳过。
        private void RefreshPlayerPortrait(bool force = false)
        {
            if (_playerPortraitImages.Count == 0 || _root == null || _root.State == null) return;
            int idx = PlayerPortraitIndex();
            if (!force && idx == _playerPortraitIndex) return;
            _playerPortraitIndex = idx;
            var sprite = ArtSprite(PortraitSpriteName(idx));
            foreach (var slot in _playerPortraitImages)
            {
                if (slot.Image == null) continue;
                slot.Image.sprite = slot.Avatar?ArtSprite(PortraitSpriteName(idx)+"_dialogue")??sprite:sprite;
                slot.Image.enabled = true;
            }
        }

        private void BuildPortraitPicker(Transform canvas)
        {
            var panel = Window(canvas, "PortraitWindow", 1180, 880, out _portraitWindow);
            WindowHeading(panel, "立绘 · 选择形象", 1180, _portraitWindow);
            var close = panel.Find("Close");
            if (close != null)
            {
                var button = close.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(CancelPortraitPicker);
            }
            var preview = MakePanel(panel, "PortraitPreview", new Color(.03f, .045f, .05f, .94f));
            Stretch(preview, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -740), new Vector2(520, -160));
            preview.gameObject.AddComponent<RectMask2D>();
            _portraitPreview = MakeImage(preview.transform, "PortraitPreviewImage", Color.white);
            _portraitPreview.preserveAspect = true;
            Stretch(_portraitPreview.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _portraitCaption = MusicText(panel, "PortraitCaption", "", 21, 560, 749, 560, 32);
            _portraitCaption.color = GoldDim;
            var contents = new GameObject("PortraitContents", typeof(RectTransform));
            contents.transform.SetParent(panel, false);
            _portraitContents = (RectTransform)contents.transform;
            Stretch(_portraitContents, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void RenderPortraitPicker()
        {
            for (int i = _portraitContents.childCount - 1; i >= 0; i--)
            { var go = _portraitContents.GetChild(i).gameObject; go.SetActive(false); Destroy(go); }

            MusicText(_portraitContents, "PortraitHint", "点击立绘试看 · 选定后确认形象", 21, 560, 94, 585, 30).color = GoldDim;

            for (int i = 0; i < PortraitCount; i++)
            {
                int index = i;
                var label = MusicButton(_portraitContents, "Portrait_" + i, PortraitNames[i], 640 + i * 172, 150, 160,
                    () => SelectPortrait(index));
                var button = (RectTransform)label.transform.parent;
                Stretch(button, new Vector2(0, 1), new Vector2(0, 1), new Vector2(640 + i * 172, -440), new Vector2(800 + i * 172, -140));
                label.fontSize = 19;
                Stretch(label.rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(3, 6), new Vector2(-3, 40));
                var frame = MakePanel(button, "PortraitThumb", new Color(.17f, .20f, .18f));
                frame.GetComponent<Image>().raycastTarget = false;
                Stretch(frame, Vector2.zero, Vector2.one, new Vector2(7, 46), new Vector2(-7, -6));
                frame.gameObject.AddComponent<RectMask2D>();
                var thumb = MakeImage(frame.transform, "ThumbImage", Color.white);
                thumb.preserveAspect = true;
                thumb.sprite = ArtSprite(PortraitSpriteName(i));
                Stretch(thumb.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                label.transform.SetAsLastSibling();
                bool on = i == _portraitDraft;
                label.color = on ? Gold : Ivory;
                ChooseButton(label, on);
                if (on)
                {
                    var mark = MakeImage(button, "SelectedMark", ThemeJade); mark.raycastTarget = false;
                    Stretch(mark.rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(7, 2), new Vector2(-7, 5));
                }
            }

            _portraitCaption.text = _portraitFromNewSave
                ? "档位 " + _portraitSlot + " · 新旅程"
                : "当前存档 · 修改立绘";

            var back = MakeButton(_portraitContents, "PortraitBack", _portraitFromNewSave ? "返回（取消新建）" : "返回", 25, CancelPortraitPicker);
            Stretch(back.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(35, -846), new Vector2(255, -790));
            var ok = MakeButton(_portraitContents, "PortraitConfirm", "确认形象 →", 28, ConfirmPortraitPicker);
            Stretch(ok.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(890, -846), new Vector2(1145, -790));

            if (_portraitPreview != null)
                _portraitPreview.sprite = ArtSprite(PortraitSpriteName(_portraitDraft));
        }

        private void SelectPortrait(int index)
        {
            _portraitDraft = Mathf.Clamp(index, 0, PortraitCount - 1);
            RenderPortraitPicker();
        }

        // 新建存档：选档之后、填写人设之前。确认后进入创建角色页。
        private void OpenPortraitPicker(int slot, bool fromNewSave)
        {
            _portraitSlot = slot;
            _portraitFromNewSave = fromNewSave;
            _portraitDraft = fromNewSave ? 0 : PlayerPortraitIndex();
            _portraitOnConfirm = () => OpenCreation(slot);
            RenderPortraitPicker();
            ShowWindow(_portraitWindow);
        }

        // 游戏内：人物面板「修改立绘」。确认后只改当前主角形象。
        private void OpenPortraitPickerForPlayer()
        {
            if (_root.State.Phase == "quiz") return;
            _portraitSlot = UseSlot;
            _portraitFromNewSave = false;
            _portraitDraft = PlayerPortraitIndex();
            _portraitOnConfirm = ApplyPortraitDraftToPlayer;
            RenderPortraitPicker();
            ShowWindow(_portraitWindow);
        }

        private void CancelPortraitPicker()
        {
            _pendingPortraitIndex = -1;
            _portraitOnConfirm = null;
            _portraitWindow.SetActive(false);   // 档位页仍在背后：返回即取消新建
        }

        private void ConfirmPortraitPicker()
        {
            int picked = _portraitDraft;
            _portraitWindow.SetActive(false);
            if (_portraitFromNewSave) _pendingPortraitIndex = picked;
            var next = _portraitOnConfirm;
            _portraitOnConfirm = null;
            if (next != null) next();
        }

        private void ApplyPortraitDraftToPlayer()
        {
            var f = _root.State.Player.Flags;
            f["appearance.portrait"] = new FlagValue(_portraitDraft);
            RefreshPlayerPortrait(true);
            _root.Log.Add("【外观】你在镜前理了理形容，换了一副模样。");
            PersistQuestionnaire();
        }

        private static void PortraitTestButton(GameObject window, string name)
        {
            foreach (var button in window.GetComponentsInChildren<Button>(true))
                if (button.name == name && button.gameObject.activeInHierarchy)
                { button.onClick.Invoke(); return; }
            throw new InvalidOperationException("立绘流程按钮缺失：" + name);
        }

        public string RunPortraitAcceptance()
        {
            var store = _slots; var rng = _root.Rng;
            int slot = UseSlot; bool active = _hasActiveSlot, session = _acceptanceSession;
            _slots = new WenxinMirror.Save.InMemorySlotStore();
            _hasActiveSlot = false; _acceptanceSession = true;
            try
            {
                for (int i = 0; i < PortraitCount; i++)
                    if (ArtSprite(PortraitSpriteName(i)) == null) throw new Exception("玩家立绘缺失：" + i);
                foreach (var id in DemoNpcIds)
                {
                    var sprite = ArtSprite("av_" + id+"_dialogue");
                    if (sprite == null) throw new Exception("NPC立绘缺失：" + id);
                    bool wired = false;
                    foreach (var image in _portraitWindow.transform.root.GetComponentsInChildren<Image>(true))
                        if (image.sprite == sprite && image.enabled) wired = true;
                    if (!wired) throw new Exception("NPC整图未接线：" + id);
                }
                StartNewGame(); OpenPortraitPicker(2, true);
                var counting = new FaceRng(20); _root.Rng = counting;
                if (CanOpenGameplay || _faceWindow.activeSelf) throw new Exception("立绘页未隔离玩法/旧捏脸页");
                for (int i = 0; i < PortraitCount; i++)
                {
                    PortraitTestButton(_portraitWindow, "Portrait_" + i);
                    if (_portraitDraft != i || _portraitPreview.sprite != ArtSprite(PortraitSpriteName(i)))
                        throw new Exception("候选与大预览不同：" + i);
                }
                if (counting.Calls != 0 || _slots.Has(2) || _root.State.Player.Flags.ContainsKey("appearance.portrait"))
                    throw new Exception("预览耗骰或提前写档");
                PortraitTestButton(_portraitWindow, "PortraitConfirm");
                if (!_creationWindow.activeSelf || _pendingPortraitIndex != 2) throw new Exception("确认未转角色创建");
                _creationName.text = "立绘验收"; PortraitTestButton(_creationWindow, "CreationStart");
                if (!_slots.Has(2) || PlayerPortraitIndex() != 2 || _pendingPortraitIndex != -1)
                    throw new Exception("创建未保存立绘");
                StartNewGame(); LoadSlot(2);
                if (PlayerPortraitIndex() != 2) throw new Exception("新档立绘读档丢失");
                CompleteQuestionnaireForTest();
                _root.State.Player.Flags["appearance.face"] = new FlagValue(1);
                PersistQuestionnaire();
                for (int i = 0; i < PortraitCount; i++)
                {
                    OpenAttributes(); PortraitTestButton(_attributesWindow, "ChangePortrait");
                    if (!_portraitWindow.activeSelf || CanOpenGameplay || _faceWindow.activeSelf)
                        throw new Exception("人物页入口或窗口隔离错误");
                    string before = _slots.Get(2); int previous = PlayerPortraitIndex();
                    PortraitTestButton(_portraitWindow, "Portrait_" + i);
                    PortraitTestButton(_portraitWindow, "PortraitBack");
                    if (_slots.Get(2) != before || PlayerPortraitIndex() != previous) throw new Exception("取消修改误写存档");
                    OpenPortraitPickerForPlayer(); PortraitTestButton(_portraitWindow, "Portrait_" + i);
                    PortraitTestButton(_portraitWindow, "PortraitConfirm"); LoadSlot(2);
                    if (PlayerPortraitIndex() != i || _root.State.Player.Flags["appearance.face"].AsInt() != 1)
                        throw new Exception("修改读档丢失或破坏旧外观字段");
                    if (_playerPortraitImages.Count < 2) throw new Exception("主角主页/HUD注册缺失");
                    foreach (var registered in _playerPortraitImages)
                        if (registered.Image.sprite != (registered.Avatar?ArtSprite(PortraitSpriteName(i)+"_dialogue")??ArtSprite(PortraitSpriteName(i)):ArtSprite(PortraitSpriteName(i))) || !registered.Image.enabled)
                            throw new Exception("主角显示未同步：" + i);
                }
                string saved = _slots.Get(2);
                foreach (string cancel in new[] { "PortraitBack", "Close", "Escape" })
                {
                    OpenPortraitPicker(3, true); PortraitTestButton(_portraitWindow, "Portrait_1");
                    if (cancel == "Escape") HandlePanelEscape(); else PortraitTestButton(_portraitWindow, cancel);
                    if (_portraitWindow.activeSelf || _pendingPortraitIndex != -1 || _slots.Has(3) || _slots.Get(2) != saved)
                        throw new Exception("取消新档有副作用：" + cancel);
                }
                foreach (string cancel in new[] { "CreationBack", "Close", "Escape" })
                {
                    OpenPortraitPicker(3, true); PortraitTestButton(_portraitWindow, "Portrait_1");
                    PortraitTestButton(_portraitWindow, "PortraitConfirm");
                    if (cancel == "Escape") HandlePanelEscape(); else PortraitTestButton(_creationWindow, cancel);
                    if (_pendingPortraitIndex != -1 || _slots.Has(3) || _slots.Get(2) != saved)
                        throw new Exception("取消创建残留立绘：" + cancel);
                }
                StartNewGame(); UseSlot = 3; _hasActiveSlot = true; PersistQuestionnaire();
                StartNewGame(); LoadSlot(3);
                if (PlayerPortraitIndex() != 0) throw new Exception("无立绘字段旧档未默认0");
                Debug.Log("[整图立绘验收] PASS：3候选真实按钮/大预览、6NPC接线、预览零骰零写档、新档创建、人物页修改、3立绘读档与主页/HUD同步、旧字段保留、返回/关闭/Esc取消、旧档默认");
                return null;
            }
            catch (Exception e) { return e.ToString(); }
            finally
            {
                _pendingPortraitIndex = -1; _portraitOnConfirm = null; _creation = null;
                CloseDetails(); _hasActiveSlot = false; StartNewGame();
                _slots = store; UseSlot = slot; _hasActiveSlot = active; _root.Rng = rng; _acceptanceSession = session;
            }
        }
    }
}
