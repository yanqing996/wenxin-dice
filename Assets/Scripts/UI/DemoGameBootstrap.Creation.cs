﻿using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.State;
using WenxinMirror.Save;
using WenxinMirror.Systems;
using System;
using System.IO;
using System.Text.Json;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        // ════════════════════════════════════════════════════════════════
        // 创建角色（新建存档）：姓名 + 难度 + 出身 + 职业 + 经历
        // 规则：难度仅决定起始「余点」；好的出身/职业/经历花点数（负），艰苦的返还点数（正）；
        //      余点任何时刻不得低于 0。出身/职业 单选（可取消），经历可多选。
        // 开局选项来自 Assets/Data/Config/creation-options.json；保存已应用结果，读档不重新施加。
        // ════════════════════════════════════════════════════════════════

        /// <summary>一条可选项：Points 为对余点的增量（负=花费，正=返还）；其余字段为开局加成。</summary>
        private sealed class CreationOption
        {
            public string Id, Label, Desc, Exclusive;
            public int Points, GenGu, ShenShi, WuXing, LingGu, SpiritStone, Mood, Leaf, Ore, Pill;
        }
        /// <summary>创建结果：仅在 BeginNewSlot 期间临时持有，随后写进已重置的玩家状态。</summary>
        private sealed class CreationChoice
        {
            public string Name, Difficulty;
            public int Base, Left;
            public readonly List<string> Picked = new List<string>();
        }

        private sealed class CreationCatalogue { public CreationOption[] Origins, Jobs, Pasts; }
        private static CreationOption[] CreationOrigins,CreationJobs,CreationPasts;
        private int _creationTab;
        private void LoadCreationCatalogue()
        {
            string path=Path.Combine(Application.dataPath,"Data/Config/creation-options.json");
            if(!File.Exists(path))path=Path.Combine(Application.streamingAssetsPath,"Data/Config/creation-options.json");
            var catalogue=JsonSerializer.Deserialize<CreationCatalogue>(File.ReadAllText(path),new JsonSerializerOptions{IncludeFields=true});
            if(catalogue==null)throw new InvalidDataException("创建选项配置为空");
            var ids=new HashSet<string>();
            foreach(var group in new[]{catalogue.Origins,catalogue.Jobs,catalogue.Pasts})
            {
                if(group==null || group.Length==0 || group.Length>8)throw new InvalidDataException("创建选项分类数量无效");
                foreach(var option in group)
                {
                    if(string.IsNullOrEmpty(option.Id)||!ids.Add(option.Id)||string.IsNullOrEmpty(option.Desc))throw new InvalidDataException("创建选项缺字段或ID重复");
                    if(option.Points>0 && option.GenGu>=0 && option.ShenShi>=0 && option.WuXing>=0 && option.Mood>=0 && option.LingGu>=0 && option.SpiritStone>=0)throw new InvalidDataException("返点选项必须有真实代价："+option.Id);
                }
            }
            CreationOrigins=catalogue.Origins;CreationJobs=catalogue.Jobs;CreationPasts=catalogue.Pasts;
        }
        private static readonly string[] CreationDifficulties = { "简单", "普通", "困难" };
        private static readonly int[] CreationDifficultyPoints = { 12, 8, 5 };   // 简单给得多、困难给得少

        private GameObject _creationWindow;
        private RectTransform _creationContents;
        private InputField _creationName;
        private int _creationSlot, _creationDifficulty = 1;
        private string _creationNotice = "";
        private readonly HashSet<string> _creationPicked = new HashSet<string>();
        private CreationChoice _creation;   // 非空时，BeginNewSlot 会把选择写进新局

        private void BuildCreationScreen(Transform canvas)
        {
            LoadCreationCatalogue();
            var panel = Window(canvas, "CreationWindow", 1180, 880, out _creationWindow);
            WindowHeading(panel, "创建角色 · 入世之前", 1180, _creationWindow);
            var close = panel.Find("Close").GetComponent<Button>();
            close.onClick.RemoveAllListeners();
            close.onClick.AddListener(() => { _pendingAppearance = null; _pendingPortraitIndex = -1; _creationWindow.SetActive(false); });
            var contents = new GameObject("CreationContents", typeof(RectTransform));
            contents.transform.SetParent(panel, false);
            _creationContents = (RectTransform)contents.transform;
            Stretch(_creationContents, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _creationName = CreationNameField(panel);   // 姓名框只建一次：重建选项时不会被清掉
            RenderCreation();
        }

        /// <summary>姓名输入框（UGUI 传统 InputField：Image + Text + Placeholder 三个部件）。</summary>
        private InputField CreationNameField(Transform panel)
        {
            var go = new GameObject("CreationName", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(panel, false);
            var background = go.GetComponent<Image>();
            background.color = new Color(.98f, .96f, .87f);
            Stretch(go.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -148), new Vector2(550, -100));
            var field = go.GetComponent<InputField>();
            field.characterLimit = 8;
            field.lineType = InputField.LineType.SingleLine;
            field.targetGraphic = background;
            var text = MakeText((RectTransform)go.transform, "Text", 26, TextAnchor.MiddleLeft);
            text.color = ThemeInk; text.supportRichText = false; text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 4), new Vector2(-14, -4));
            var placeholder = MakeText((RectTransform)go.transform, "Placeholder", 26, TextAnchor.MiddleLeft);
            placeholder.color = Dim; placeholder.text = "请输入姓名（可留空）"; placeholder.fontStyle = FontStyle.Italic;
            Stretch(placeholder.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 4), new Vector2(-14, -4));
            field.textComponent = text;
            field.placeholder = placeholder;
            field.text = "";
            return field;
        }

        private void OpenCreation(int slot)
        {
            _creationSlot = slot;
            _creationDifficulty = 1;
            _creationNotice = "";
            _creationPicked.Clear();_creationTab=0;
            _creationName.text = "";
            RenderCreation();
            ShowWindow(_creationWindow);
        }

        /// <summary>每次选择变化都整体重建内容区（与设置页同风格，避免残留状态）。</summary>
        private void RenderCreation()
        {
            for (int i = _creationContents.childCount - 1; i >= 0; i--)
            { var child = _creationContents.GetChild(i).gameObject; child.SetActive(false); Destroy(child); }

            MusicText(_creationContents, "SlotHint", "档位 " + _creationSlot + " · 新旅程", 21, 930, 96, 240, 44).color = GoldDim;

            MusicText(_creationContents, "NameLabel", "姓名", 24, 35, 100, 90, 48);
            MusicText(_creationContents, "DifficultyLabel", "难度", 24, 35, 170, 90, 48);
            for (int i = 0; i < CreationDifficulties.Length; i++)
            {
                int index = i;
                var label = MusicButton(_creationContents, "Difficulty_" + i, CreationDifficulties[i] + " · " + CreationDifficultyPoints[i] + " 点", 130 + i * 180, 170, 165, () => SelectCreationDifficulty(index));
                label.color = i == _creationDifficulty ? Gold : BtnGold;
                ChooseButton(label,i==_creationDifficulty);
            }

            int left = CreationLeft();
            MusicText(_creationContents, "Points", "余点 " + left + " / " + CreationDifficultyPoints[_creationDifficulty], 32, 35, 244, 300, 56).color = left <= 0 ? WhisperRed : Gold;
            

            MusicText(_creationContents,"CreationRule","耗点换加成 · 返点有代价\n难度仅影响开局点数",18,680,170,465,55).color=GoldDim;
            string[] tabs={"出身 · 单选","职业 · 单选","经历 · 多选"};
            for(int i=0;i<3;i++){int tab=i;var label=MusicButton(_creationContents,"CreationTab_"+i,tabs[i],35+i*380,310,350,()=>{_creationTab=tab;RenderCreation();});ChooseButton(label,i==_creationTab);}
            var choices=new CreationChoice();foreach(var id in _creationPicked)choices.Picked.Add(id);choices.Picked.Sort(StringComparer.Ordinal);
            string selected="出身："+CreationLabels(choices,"origin_")+"；职业："+CreationLabels(choices,"job_")+"；经历："+CreationLabels(choices,"past_");
            var selection=MusicText(_creationContents,"SelectionSummary",selected,18,350,242,790,58);selection.color=Ivory;
            RenderCreationGroup(_creationTab==0?CreationOrigins:_creationTab==1?CreationJobs:CreationPasts,365,35,540,_creationTab!=2);
            if (!string.IsNullOrEmpty(_creationNotice))
                MusicText(_creationContents, "Notice", _creationNotice, 19, 35, 761, 1090, 25).color = WhisperRed;

            var back = MakeButton(_creationContents, "CreationBack", "返回", 25, () => { _pendingAppearance = null; _pendingPortraitIndex = -1; _creationWindow.SetActive(false); });
            Stretch(back.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(35, -846), new Vector2(215, -790));
            var start = MakeButton(_creationContents, "CreationStart", "开始旅程 →", 28, CommitCreation);
            Stretch(start.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(890, -846), new Vector2(1145, -790));
        }

        /// <summary>画一组选项卡（横向排布；single=true 表示组内单选）。</summary>
        private void RenderCreationGroup(CreationOption[] options, float y, float x, float width, bool single)
        {
            int left = CreationLeft();
            for (int i = 0; i < options.Length; i++)
            {
                var option = options[i];
                bool picked = _creationPicked.Contains(option.Id);
                bool affordable = picked || ProspectiveCreationLeft(option,single)>=0;
                var go = MakeButton(_creationContents, "Creation_" + option.Id, option.Label, 23, () => ToggleCreationPick(option, single));
                float cx = x + i%2 * (width + 30);float cy=y+i/2*98;
                Stretch(go.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(cx, -cy - 94), new Vector2(cx + width, -cy));
                go.GetComponent<PaperButtonSkin>().Configure(go.GetComponent<Image>(),go.GetComponentInChildren<Text>(),go.GetComponent<Button>(),affordable,false);
                go.GetComponent<PaperButtonSkin>().SetChosen(picked);
                var title = go.transform.Find("Label").GetComponent<Text>();
                title.text = (picked?"✓ ":"")+option.Label + PointBadge(option);
                title.fontSize = 23; title.alignment = TextAnchor.UpperLeft;
                title.color = picked ? Gold : (affordable ? BtnGold : Dim);
                Stretch(title.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 54), new Vector2(-12, -8));
                var desc = MakeText((RectTransform)go.transform, "Desc", 18, TextAnchor.UpperLeft);
                desc.text = option.Desc; desc.color = picked ? Ivory : GoldDim; desc.raycastTarget = false;
                Stretch(desc.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 8), new Vector2(-12, -42));
            }
        }

        private static string PointBadge(CreationOption option)
        {
            if (option.Points < 0) return "　耗 " + (-option.Points);
            if (option.Points > 0) return "　余 +" + option.Points;
            return "";
        }

        /// <summary>换难度：若新基数下已选项会透支则拒绝，保证余点永远不为负。</summary>
        private void SelectCreationDifficulty(int index)
        {
            if (CreationLeftAt(CreationDifficultyPoints[index]) < 0)
            {
                _creationNotice = "当前选择在该难度下已超出余点，请先取消部分「耗」的选项。";
                RenderCreation();
                return;
            }
            _creationDifficulty = index;
            _creationNotice = "";
            RenderCreation();
        }

        /// <summary>当前余点 = 难度基数 + 已选项的 Points 之和。</summary>
        private int CreationLeft() { return CreationLeftAt(CreationDifficultyPoints[_creationDifficulty]); }

        private int CreationLeftAt(int basePoints)
        {
            int left = basePoints;
            foreach (var id in _creationPicked)
            {
                var option = FindCreationOption(id);
                if (option != null) left += option.Points;
            }
            return left;
        }

        /// <summary>点选/取消；单选组换人时同组旧选会被替换，再判断余点是否够用。</summary>
        private void ToggleCreationPick(CreationOption option, bool single)
        {
            if (_creationPicked.Contains(option.Id))
            {
                if(CreationLeft()-option.Points<0)
                {
                    _creationNotice="取消这项返还会导致余点不足，请先取消耗点选项。";RenderCreation();return;
                }
                _creationPicked.Remove(option.Id);
                _creationNotice = "";
                RenderCreation();
                return;
            }
            var group=single?(option.Id.StartsWith("origin_")?CreationOrigins:CreationJobs):null;
            int projected=ProspectiveCreationLeft(option,single);
            if (projected < 0)
            {
                _creationNotice = "余点不足：先取消一些「耗」的选项，或选几项带「余 +」的艰苦出身与经历。";
                RenderCreation();
                return;
            }
            if (group != null)
                foreach (var other in group) _creationPicked.Remove(other.Id);
            if(!string.IsNullOrEmpty(option.Exclusive))foreach(var other in CreationPasts)if(other.Exclusive==option.Exclusive)_creationPicked.Remove(other.Id);
            _creationPicked.Add(option.Id);
            _creationNotice = "";
            RenderCreation();
        }

        private int ProspectiveCreationLeft(CreationOption option,bool single)
        {
            var group=single?(option.Id.StartsWith("origin_")?CreationOrigins:CreationJobs):null;int left=CreationDifficultyPoints[_creationDifficulty];
            foreach(var id in _creationPicked){var other=FindCreationOption(id);if(other==null || (group!=null&&IsInGroup(group,id)) || (!string.IsNullOrEmpty(option.Exclusive)&&other.Exclusive==option.Exclusive))continue;left+=other.Points;}
            return left+option.Points;
        }
        private static bool IsInGroup(CreationOption[] group, string id)
        {
            foreach (var option in group) if (option.Id == id) return true;
            return false;
        }

        private static CreationOption FindCreationOption(string id)
        {
            foreach (var option in CreationOrigins) if (option.Id == id) return option;
            foreach (var option in CreationJobs) if (option.Id == id) return option;
            foreach (var option in CreationPasts) if (option.Id == id) return option;
            return null;
        }

        /// <summary>收集当前选择并开局：进入初印象问卷前的最后一步。</summary>
        private void CommitCreation()
        {
            if(CreationLeft()<0 || _creationSlot<1 || _creationSlot>SaveSlot.Count)
            { _creationNotice="创建信息无效，请重新选择档位或调整点数。";RenderCreation();return; }
            string enteredName=_creationName!=null?_creationName.text.Trim():"";
            if(enteredName.IndexOfAny(new[]{'<','>'})>=0)
            { _creationNotice="姓名不能包含尖括号，请使用普通文字。";RenderCreation();return; }
            var choice = new CreationChoice
            {
                Name = _creationName != null ? _creationName.text : "",
                Difficulty = CreationDifficulties[_creationDifficulty],
                Base = CreationDifficultyPoints[_creationDifficulty],
            };
            foreach (var id in _creationPicked) choice.Picked.Add(id);
            choice.Picked.Sort(System.StringComparer.Ordinal);
            choice.Left = choice.Base;
            foreach (var id in choice.Picked) { var option = FindCreationOption(id); if (option != null) choice.Left += option.Points; }

            int slot = _creationSlot;
            _creationWindow.SetActive(false);
            _saveWindow.SetActive(false);
            _creation = choice;
            BeginNewSlot(slot);   // BeginNewSlot 内部把选择与外观写进刚重置的玩家状态
            _creation = null;
            _pendingAppearance = null;
            _pendingPortraitIndex = -1;
        }

        /// <summary>把创建结果写进已重置的玩家状态（姓名 / 职业 / 三围 / 资源 / 心境 / 灵根 + 记录用 flags）。</summary>
        private void ApplyCreation(CreationChoice choice)
        {
            var player = _root.State.Player;
            int moodDelta=0;
            if (!string.IsNullOrWhiteSpace(choice.Name)) player.Identity.Name = choice.Name.Trim();
            foreach (var id in choice.Picked)
            {
                var option = FindCreationOption(id);
                if (option == null) continue;
                if (id.StartsWith("job_")) player.Identity.Occupation = option.Label;
                player.Ability.GenGu += option.GenGu;
                player.Ability.ShenShi += option.ShenShi;
                player.Ability.WuXing += option.WuXing;
                if (option.LingGu != 0) AddResource(player, "lingGu", option.LingGu);
                if (option.SpiritStone != 0) AddResource(player, "spiritStone", option.SpiritStone);
                moodDelta+=option.Mood;
                foreach(var item in new[]{new KeyValuePair<string,int>(RegionalActionService.Leaf,option.Leaf),new KeyValuePair<string,int>(RegionalActionService.Ore,option.Ore),new KeyValuePair<string,int>(RegionalActionService.Pill,option.Pill)})if(item.Value!=0){int count;player.Items.TryGetValue(item.Key,out count);player.Items[item.Key]=count+item.Value;}
            }
            player.Mood=Math.Max(0,Math.Min(100,player.Mood+moodDelta));
            player.Flags["creation.difficulty"] = new FlagValue(choice.Difficulty);
            player.Flags["creation.origin"] = new FlagValue(CreationLabels(choice, "origin_"));
            player.Flags["creation.job"] = new FlagValue(CreationLabels(choice, "job_"));
            player.Flags["creation.pasts"] = new FlagValue(CreationLabels(choice, "past_"));
            player.Flags["creation.base"] = new FlagValue(choice.Base);
            player.Flags["creation.leftover"] = new FlagValue(choice.Left);
            _root.Log.Add("【入世】" + choice.Difficulty + "难度 · 出身「" + CreationLabels(choice, "origin_")
                + "」，职业「" + CreationLabels(choice, "job_") + "」，经历「" + CreationLabels(choice, "past_") + "」。");
        }

        private static void AddResource(PlayerState player, string key, int delta)
        {
            int current;
            player.Resources.TryGetValue(key, out current);
            player.Resources[key] = current + delta;
        }

        /// <summary>把某一组已选项拼成中文顿号串（空则「无」）。</summary>
        private static string CreationLabels(CreationChoice choice, string prefix)
        {
            var labels = new List<string>();
            foreach (var id in choice.Picked)
                if (id.StartsWith(prefix)) { var option = FindCreationOption(id); if (option != null) labels.Add(option.Label); }
            return labels.Count == 0 ? "无" : string.Join("、", labels);
        }

        /// <summary>读取创建记录（未创建过角色时返回 fallback，人物面板保持原样）。</summary>
        private static string CreationFlag(PlayerState player, string key, string fallback)
        {
            FlagValue value;
            if (player.Flags != null && player.Flags.TryGetValue(key, out value) && value.IsString) return value.AsString();
            return fallback;
        }
    }
}
