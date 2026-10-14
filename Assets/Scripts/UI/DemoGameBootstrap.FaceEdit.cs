using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.State;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        // 捏脸：主角外观（脸型/眼睛/眉毛/嘴/发型/衣装）。
        // 流程：新建存档选档后必须先捏脸才能继续（返回 = 取消新建）；游戏内可从人物面板「修改立绘」再次打开。
        // 外观存进 player.Flags 的 appearance.*（整数），不改存档格式；旧档无字段时用默认外观。
        private static readonly string[] FaceGroupLabels = { "脸型", "眼睛", "眉毛", "嘴", "发型", "衣装" };
        private static readonly string[] FacePartPrefixes = { "face", "eyes", "brows", "mouth", "hairBack", "body" };

        private sealed class PlayerPortraitSlot { public DiyPortraitView View; public bool Avatar; }

        private GameObject _faceWindow;
        private RectTransform _faceContents;
        private DiyPortraitView _facePreview;
        private Text _faceCaption;
        private Action _faceOnConfirm;
        private bool _faceFromNewSave;
        private int _faceSlot;
        private PortraitConfig _faceDraft;
        private bool _faceInterfaces;
        private bool _faceCloseup;
        private PortraitConfig _pendingAppearance;   // 非空时 BeginNewSlot 在重置后写入外观
        private readonly List<PlayerPortraitSlot> _playerPortraits = new List<PlayerPortraitSlot>();
        private string _playerPortraitSig;

        private void BuildFaceEditor(Transform canvas)
        {
            var panel = Window(canvas, "FaceWindow", 1180, 880, out _faceWindow);
            WindowHeading(panel, "捏脸 · 塑形", 1180, _faceWindow);
            var close=panel.Find("Close");
            if(close!=null){var button=close.GetComponent<Button>();button.onClick.RemoveAllListeners();button.onClick.AddListener(CancelFaceEditor);}
            var preview = MakePanel(panel, "FacePreview", new Color(.03f, .045f, .05f, .94f));
            Stretch(preview, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -740), new Vector2(520, -160));
            preview.gameObject.AddComponent<RectMask2D>();
            _facePreview = preview.gameObject.AddComponent<DiyPortraitView>();
            _faceCaption = MusicText(panel, "FaceCaption", "", 21, 40, 749, 480, 32);
            _faceCaption.color = GoldDim;
            var contents = new GameObject("FaceContents", typeof(RectTransform));
            contents.transform.SetParent(panel, false);
            _faceContents = (RectTransform)contents.transform;
            Stretch(_faceContents, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void RenderFaceEditor()
        {
            for (int i = _faceContents.childCount - 1; i >= 0; i--)
            { var go = _faceContents.GetChild(i).gameObject; go.SetActive(false); Destroy(go); }

            MusicText(_faceContents, "FaceHint", "点击小样试换 · 选定后确认外观", 21, 560, 94, 585, 30).color = GoldDim;
            var half=MusicButton(_faceContents,"FaceHalfView","半身",40,100,140,()=>{_faceCloseup=false;RenderFaceEditor();});
            var zoom=MusicButton(_faceContents,"FaceCloseup","面部放大",190,100,165,()=>{_faceCloseup=true;RenderFaceEditor();});
            ChooseButton(half,!_faceCloseup);ChooseButton(zoom,_faceCloseup);

            for (int group = 0; group < FaceGroupLabels.Length; group++)
            {
                float y = 128 + group * 96;
                MusicText(_faceContents, "FaceLabel_" + group, FaceGroupLabels[group], 24, 560, y+15, 100, 46).color=ThemeInk;
                int count = FaceSlotCount(group);
                int selected = FaceSlotValue(group);
                for (int i = 0; i < count; i++)
                {
                    int index = i, grp = group;
                    var label = MusicButton(_faceContents, "Face_" + group + "_" + i, FaceVariantLabel(group,i), 672 + i * 114, y, 105,
                        () => SelectFacePart(grp, index));
                    var button=(RectTransform)label.transform.parent;
                    Stretch(button,new Vector2(0,1),new Vector2(0,1),new Vector2(672+i*114,-y-82),new Vector2(777+i*114,-y));
                    label.fontSize=18;
                    Stretch(label.rectTransform,Vector2.zero,Vector2.one,new Vector2(3,2),new Vector2(-3,-60));
                    BuildFaceThumbnail(button,group,i);
                    label.transform.SetAsLastSibling();
                    bool on = i == selected;
                    label.color = on ? Gold : Ivory;
                    ChooseButton(label,on);
                    if(on)
                    {
                        var mark=MakeImage(button,"SelectedMark",ThemeJade);mark.raycastTarget=false;
                        Stretch(mark.rectTransform,Vector2.zero,new Vector2(1,0),new Vector2(7,20),new Vector2(-7,23));
                    }
                }
            }

            _faceCaption.text = _faceFromNewSave ? "档位 " + _faceSlot + " · 新旅程" : "当前存档 · 修改立绘";

            var back = MakeButton(_faceContents, "FaceBack", _faceFromNewSave ? "返回（取消新建）" : "返回", 25, CancelFaceEditor);
            Stretch(back.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(35, -846), new Vector2(255, -790));
            var ok = MakeButton(_faceContents, "FaceConfirm", "确认外观 →", 28, ConfirmFaceEditor);
            Stretch(ok.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(890, -846), new Vector2(1145, -790));

            MusicButton(_faceContents,"FaceInterfaces",_faceInterfaces?"隐藏接口":"查看接口",560,716,170,()=>{_faceInterfaces=!_faceInterfaces;RenderFaceEditor();});
            if(_faceInterfaces)MusicText(_faceContents,"InterfaceLegend","绿色：五官可用区 / 橙色：颈根接口",19,750,716,390,40);
            ConfigureFacePreview();
        }

        private static int FaceSlotCount(int group)
        {
            return Mathf.Max(1, DiyPortraitView.VariantCount(FacePartPrefixes[group]));
        }

        private static string FaceVariantLabel(int group,int index)
        {
            string[][] names={new[]{"清朗","棱角"},new[]{"舒展","狭长"},new[]{"平眉","剑眉"},
                new[]{"淡然","浅笑"},new[]{"束髻","长发"},new[]{"青衫","蓝袍","高领","敞领"}};
            return index<names[group].Length?names[group][index]:FaceGroupLabels[group]+(index+1);
        }
        private void BuildFaceThumbnail(RectTransform button,int group,int index)
        {
            var frame=MakePanel(button,"FaceThumbnail",new Color(.17f,.20f,.18f));
            frame.GetComponent<Image>().raycastTarget=false;
            Stretch(frame,Vector2.zero,Vector2.one,new Vector2(7,23),new Vector2(-7,-6));
            frame.gameObject.AddComponent<RectMask2D>();
            var view=frame.gameObject.AddComponent<DiyPortraitView>();
            // Each sample changes just its own category against the current draft.
            view.ConfigureParts(group==0?index:_faceDraft.face,group==1?index:_faceDraft.eyes,
                group==2?index:_faceDraft.brows,group==3?index:_faceDraft.mouth,
                group==4?index:_faceDraft.hair,group==5?index:_faceDraft.body,false);
            Vector2[] centers={new Vector2(527,284),new Vector2(553,271),new Vector2(553,245),
                new Vector2(552,369),new Vector2(515,280),new Vector2(530,430)};
            float[] extents={300,170,180,150,560,600};
            view.SetPreviewCrop(centers[group],extents[group]);
        }

        private int FaceSlotValue(int group)
        {
            switch (group)
            {
                case 0: return _faceDraft.face;
                case 1: return _faceDraft.eyes;
                case 2: return _faceDraft.brows;
                case 3: return _faceDraft.mouth;
                case 4: return _faceDraft.hair;
                default: return _faceDraft.body;
            }
        }

        private void SelectFacePart(int group, int index)
        {
            switch (group)
            {
                case 0: _faceDraft.face = index; break;
                case 1: _faceDraft.eyes = index; break;
                case 2: _faceDraft.brows = index; break;
                case 3: _faceDraft.mouth = index; break;
                case 4: _faceDraft.hair = index; break;
                default: _faceDraft.body = index; break;
            }
            RenderFaceEditor();
        }

        private void ConfigureFacePreview()
        {
            if (_facePreview == null) return;
            _facePreview.ShowInterfaces(_faceInterfaces);
            _facePreview.ConfigureParts(_faceDraft.face, _faceDraft.eyes, _faceDraft.brows,
                _faceDraft.mouth, _faceDraft.hair, _faceDraft.body, false);
            if(_faceCloseup)_facePreview.SetPreviewCrop(new Vector2(527,281),350);
            else _facePreview.ClearPreviewCrop();
        }

        // 新建存档：选档之后、填写人设之前。确认后进入创建角色页。
        private void OpenFaceEditor(int slot, bool fromNewSave)
        {
            _faceSlot = slot;
            _faceFromNewSave = fromNewSave;
            _faceDraft = fromNewSave ? DefaultAppearance() : PlayerAppearance();
            _faceOnConfirm = () => OpenCreation(slot);
            RenderFaceEditor();
            ShowWindow(_faceWindow);
        }

        // 游戏内：人物面板「修改立绘」。确认后只改当前主角外观。
        private void OpenFaceEditorForPlayer()
        {
            if (_root.State.Phase == "quiz") return;
            _faceSlot = UseSlot;
            _faceFromNewSave = false;
            _faceDraft = PlayerAppearance();
            _faceOnConfirm = ApplyFaceDraftToPlayer;
            RenderFaceEditor();
            ShowWindow(_faceWindow);
        }

        private void CancelFaceEditor()
        {
            _pendingAppearance = null;
            _faceOnConfirm = null;
            _faceWindow.SetActive(false);   // 档位页仍在背后：返回即取消新建
        }

        private void ConfirmFaceEditor()
        {
            var picked = new PortraitConfig
            {
                face = _faceDraft.face, eyes = _faceDraft.eyes, brows = _faceDraft.brows,
                mouth = _faceDraft.mouth, hair = _faceDraft.hair, body = _faceDraft.body
            };
            _faceWindow.SetActive(false);
            if (_faceFromNewSave) _pendingAppearance = picked;
            var next = _faceOnConfirm;
            _faceOnConfirm = null;
            if (next != null) next();
        }

        private void ApplyFaceDraftToPlayer()
        {
            ApplyAppearance(_faceDraft);
            RefreshPlayerAppearance(true);
            _root.Log.Add("【外观】你在镜前理了理形容，换了一副模样。");
            PersistQuestionnaire();
        }

        // 把外观写进 player.Flags（整数），随存档一起持久化，不新增存档字段。
        private void ApplyAppearance(PortraitConfig cfg)
        {
            var f = _root.State.Player.Flags;
            f["appearance.face"] = new FlagValue(cfg.face);
            f["appearance.eyes"] = new FlagValue(cfg.eyes);
            f["appearance.brows"] = new FlagValue(cfg.brows);
            f["appearance.mouth"] = new FlagValue(cfg.mouth);
            f["appearance.hair"] = new FlagValue(cfg.hair);
            f["appearance.body"] = new FlagValue(cfg.body);
        }

        private static PortraitConfig DefaultAppearance()
        {
            return new PortraitConfig { face = 0, eyes = 0, brows = 0, mouth = 0, hair = 0, body = 0 };
        }

        private PortraitConfig PlayerAppearance()
        {
            var p = _root.State.Player;
            var d = DefaultAppearance();
            return new PortraitConfig
            {
                face = AppearanceInt(p, "appearance.face", d.face),
                eyes = AppearanceInt(p, "appearance.eyes", d.eyes),
                brows = AppearanceInt(p, "appearance.brows", d.brows),
                mouth = AppearanceInt(p, "appearance.mouth", d.mouth),
                hair = AppearanceInt(p, "appearance.hair", d.hair),
                body = AppearanceInt(p, "appearance.body", d.body)
            };
        }

        private static int AppearanceInt(PlayerState p, string key, int fallback)
        {
            FlagValue v;
            if (p.Flags != null && p.Flags.TryGetValue(key, out v) && v.IsInt) return v.AsInt();
            return fallback;
        }

        private void RegisterPlayerPortrait(DiyPortraitView view, bool avatar)
        {
            if (view == null) return;
            _playerPortraits.Add(new PlayerPortraitSlot { View = view, Avatar = avatar });
        }

        // 让主角的 DIY 组合跟随外观变化；签名不变则跳过，避免每次刷新都重建。
        private void RefreshPlayerAppearance(bool force = false)
        {
            if (_playerPortraits.Count == 0) return;
            var a = PlayerAppearance();
            string sig = a.face + "," + a.eyes + "," + a.brows + "," + a.mouth + "," + a.hair + "," + a.body;
            if (!force && sig == _playerPortraitSig) return;
            _playerPortraitSig = sig;
            foreach (var slot in _playerPortraits)
            {
                if (slot.View == null) continue;
                slot.View.ConfigureParts(a.face, a.eyes, a.brows, a.mouth, a.hair, a.body, slot.Avatar);
            }
        }
    }
}
