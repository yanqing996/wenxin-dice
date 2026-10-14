using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Data
{
    // 本文件：事件内容定义（迁移规格 §5.2 EVENTS/QUIZ / 映射表 #19、#28）。
    // 纯 [Serializable] POCO，无 UnityEngine 依赖。数据资产只存 id 与静态文本；
    // text/ctx/condition 在 JS 中可为函数，分别由 EventTextResolver 和 Events/Evaluators.cs 承载（§2.2 EventData）。

    /// <summary>
    /// 事件定义（EVENTS / QUIZ 共用，QUIZ 标记 IsQuiz）。
    /// </summary>
    [Serializable]
    public sealed class EventDefinition
    {
        public string Id;
        public string Title;
        public string Text;             // 静态文本
        public string TextProviderId;   // 对应 JS text 为函数（由 EventTextResolver 承载）
        public QuestGuide Guide;
        public List<DialogueLine> Dialogue;
        public string Npc;              // 关联 NPC id（可空）
        public bool IsQuiz;             // QUIZ → true
        public string ConditionId;      // 事件级 condition（函数）
        public bool? ConditionStatic;   // 事件级 condition（布尔常量）
        public CheckDef Check;          // 事件级 check（选项 check === true 时继承）
        public ActionSceneTrigger ActionTrigger; // 可选行动后接触；缺省保持旧入口
        public string SceneLabel;
        public string TextVariantFlag;
        public Dictionary<string,string> TextVariants;
        public List<EventOption> Options = new List<EventOption>();
    }

    [Serializable]
    public sealed class QuestGuide
    {
        public string Chapter, Reason, Objective, Preparation, Next, Location;
    }

    [Serializable]
    public sealed class DialogueLine
    {
        public string Speaker, Text;
        public string RequiredFlag;
        public bool? FlagValue;
    }

    /// <summary>事件选项（§2.2 EventData options[]）。</summary>
    [Serializable]
    public sealed class EventOption
    {
        public string Id;
        public string Text;
        public string Tag;
        public int Days;                                // 连续占用天数；缺省0保持旧即时选项
        public string CostNote;                         // 作者说明真实用途，不能由文案解析费用
        public int CultProgress;                       // 演示层准备值，不等同炼气层数
        public string ResourceRecipient;               // 共有效果中的资源支出交给真实NPC
        public int ActionPoints;                       // 行动内场景额外费用，缺省0
        public string NextOnSuccess;
        public string NextOnFail;
        public string ResultOnSuccess;
        public string ResultOnFail;
        public string ExpeditionDisposition;           // 本次历练药材处置；不重复套通用物品效果
        public string PurseDisposition;                 // 遗失钱袋的keep/return/leave，资金来自NPC实账
        public string ConditionId;                        // condition（函数）
        public bool? ConditionStatic;                     // condition（布尔常量）
        public List<CtxEntry> Ctx = new List<CtxEntry>(); // 静态 ctx { dimension: label }
        public string CtxProviderId;                      // ctxFn
        public CheckDef Check;
        public List<EffectDef> Effects = new List<EffectDef>();
        public List<EffectDef> EffectsOnSuccess = new List<EffectDef>();
        public List<EffectDef> EffectsOnFail = new List<EffectDef>();
        public MemorySpec Memory;
    }

    [Serializable]
    public sealed class ActionSceneTrigger
    {
        public string Action;
        public string[] Actions;
        public string Location;
        public string RealmId;
        public int MinLevel;
        public int MinDays;
        public int? ExpeditionStage;
        public string ResolvedSceneId;
        public string ResolvedOptionId;
        public int MinDaysAfterResolved;
        public string RequiredFlag;
    }

    /// <summary>情境加值键值对（ctx 的维度 → 标签）。</summary>
    [Serializable]
    public sealed class CtxEntry
    {
        public string Dimension;
        public string Label;
    }

    /// <summary>
    /// 判定定义（§2.2 EventData check / §8.11）：
    /// ① 继承事件级判定（选项 check === true）→ Inherit；
    /// ② 命名复合判定 { type:"breakthrough" } → Type；
    /// ③ dice≥dc 形态 → Dice/Dc/Ability/Label/Success/Fail。
    /// </summary>
    [Serializable]
    public sealed class CheckDef
    {
        public bool Inherit;      // check === true
        public string Type;       // 命名复合判定（当前仅 "breakthrough"）
        public string Dice;       // 如 "d20"
        public double? Dc;
        public string Ability;
        public string Label;
        public string Success;    // 成功文案
        public string Fail;       // 失败文案
        public bool? AbilityCheck; // 显式选择新普通d20能力检定；缺省null沿旧规则
        public bool? Advantage;
        public bool? Disadvantage;
        public int? Modifier;      // 额外固定修正，只加一次
        public string Preparation;
        public string Comparison; // null/ge: total >= DC; le: total <= DC
        public string AssistLabel; // optional spirit-stone preparation; cost one, roll twice and choose best
    }

    /// <summary>事件作者声明的记忆规格（§2.2 memory）：属配置；记忆实例属运行时。</summary>
    [Serializable]
    public sealed class MemorySpec
    {
        public string Text;
        public int? Importance;                  // 缺省 1（由 EventSystem 落地）
        public string Type;                      // 缺省 "event"
        public RelationEffect RelationEffect;    // NPC 视角
        public RelationEffect PlayerRelationEffect; // 玩家视角
    }
}
