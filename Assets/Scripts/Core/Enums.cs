using System;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 人格轴。顺序 = 冻结件 AXES = ["慈悲","谨慎","世故"]。
    /// 顺序参与渲染与快照比对，禁止调整（迁移规格 §3.5 / 映射表 #29）。
    /// </summary>
    public enum PersonalityAxis
    {
        Compassion = 0,  // 慈悲
        Caution = 1,     // 谨慎
        Worldliness = 2  // 世故
    }

    /// <summary>
    /// Goal 类型。JS 取值："cultivation" | "resource" | "recovery" | "social"
    /// （来源 CFG.npcSelection.actionGoalMap 的值集）。
    /// Goal = 想达成什么，Action = 具体做什么，两者不可合并（铁律②）。
    /// </summary>
    public enum GoalType
    {
        Cultivation = 0, // "cultivation"
        Resource = 1,    // "resource"
        Recovery = 2,    // "recovery"
        Social = 3       // "social"
    }

    /// <summary>
    /// 行动类型。JS 取值 = CFG.npcAction 的键集，声明序即候选序（D1）。
    /// 注意：CurrentAction.Type 在冻结件中是字符串，且 "idle" 不是行动类型，
    /// 因此 State 层的 CurrentAction.Type 仍保留 string（见 CurrentAction.cs），
    /// 本枚举只用于类型化引用与候选顺序说明。
    /// </summary>
    public enum ActionType
    {
        Cultivate = 0,   // "cultivate"
        Gather = 1,      // "gather"
        Travel = 2,      // "travel"
        Rest = 3,        // "rest"
        Visit = 4,       // "visit"
        Trade = 5,       // "trade"
        ShareInfo = 6    // "share_info"
    }

    /// <summary>CurrentAction.status。JS 取值："idle" | "active"。</summary>
    public enum ActionStatus
    {
        Idle = 0,
        Active = 1
    }

    /// <summary>
    /// 统一 Result 三态。JS 字符串："success" | "blocked" | "failed"。
    /// 禁止用 bool 表达成败（铁律⑤）。
    /// </summary>
    public enum ResultStatus
    {
        Succeeded = 0, // "success"
        Blocked = 1,   // "blocked"
        Failed = 2     // "failed"
    }

    /// <summary>突破结果档位。JS 取值："clear" | "flaw"；非突破来源为 None。</summary>
    public enum ResultTier
    {
        None = 0,
        Clear = 1, // "clear"
        Flaw = 2   // "flaw"
    }

    /// <summary>NPC 轨迹条目类型（对应冻结件 trajectory[].kind 的分类，取值文本在 S7 定稿）。</summary>
    public enum TraceKind
    {
        Decision = 0,
        Complete = 1,
        Relation = 2,
        Learn = 3,
        Blocked = 4,
        Failed = 5
    }

    /// <summary>
    /// 效果类型。JS 取值 = effects[].kind（冻结件 v0.6-D 全部 8 种）。
    /// 分派走注册表 IEffectApplier，不得在 EventSystem 内 switch 硬编码（D5）。
    /// </summary>
    public enum EffectKind
    {
        Evidence = 0,    // "evidence"    → PersonalitySystem
        Flag = 1,        // "flag"
        Mood = 2,        // "mood"
        Resource = 3,    // "resource"    （v0.6-C）
        Item = 4,        // "item"        （v0.6-C）
        Location = 5,    // "location"    （v0.6-C）
        Cultivation = 6, // "cultivation" （v0.6-D）
        Realm = 7        // "realm"       （v0.6-D）
    }

    /// <summary>
    /// 枚举 ↔ JS 原始字符串的唯一映射点（存档、配置 JSON、快照比对共用）。
    /// 禁止在其它地方再写一份字符串字面量。
    /// </summary>
    public static class JsNames
    {
        /// <summary>AXES，顺序固定。</summary>
        public static readonly string[] AxisOrder = { "慈悲", "谨慎", "世故" };

        public static string ToJs(this PersonalityAxis axis)
        {
            switch (axis)
            {
                case PersonalityAxis.Compassion: return "慈悲";
                case PersonalityAxis.Caution: return "谨慎";
                case PersonalityAxis.Worldliness: return "世故";
                default: throw new ArgumentOutOfRangeException(nameof(axis), axis, "未知人格轴");
            }
        }

        public static PersonalityAxis AxisFromJs(string js)
        {
            switch (js)
            {
                case "慈悲": return PersonalityAxis.Compassion;
                case "谨慎": return PersonalityAxis.Caution;
                case "世故": return PersonalityAxis.Worldliness;
                default: throw new ArgumentException("未知人格轴：" + js, nameof(js));
            }
        }

        public static string ToJs(this GoalType type)
        {
            switch (type)
            {
                case GoalType.Cultivation: return "cultivation";
                case GoalType.Resource: return "resource";
                case GoalType.Recovery: return "recovery";
                case GoalType.Social: return "social";
                default: throw new ArgumentOutOfRangeException(nameof(type), type, "未知 Goal 类型");
            }
        }

        public static GoalType GoalFromJs(string js)
        {
            switch (js)
            {
                case "cultivation": return GoalType.Cultivation;
                case "resource": return GoalType.Resource;
                case "recovery": return GoalType.Recovery;
                case "social": return GoalType.Social;
                default: throw new ArgumentException("未知 Goal 类型：" + js, nameof(js));
            }
        }

        public static string ToJs(this ActionStatus status)
        {
            return status == ActionStatus.Active ? "active" : "idle";
        }

        public static string ToJs(this ResultStatus status)
        {
            switch (status)
            {
                case ResultStatus.Succeeded: return "success";
                case ResultStatus.Blocked: return "blocked";
                case ResultStatus.Failed: return "failed";
                default: throw new ArgumentOutOfRangeException(nameof(status), status, "未知 Result 状态");
            }
        }

        /// <summary>NPC 轨迹 kind（冻结件 npcTrace 的第二个实参字面量）。</summary>
        public static string ToJs(this TraceKind kind)
        {
            switch (kind)
            {
                case TraceKind.Decision: return "decision";
                case TraceKind.Complete: return "complete";
                case TraceKind.Relation: return "relation";
                case TraceKind.Learn: return "learn";
                case TraceKind.Blocked: return "blocked";
                case TraceKind.Failed: return "failed";
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知轨迹类型");
            }
        }

        public static string ToJs(this EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.Evidence: return "evidence";
                case EffectKind.Flag: return "flag";
                case EffectKind.Mood: return "mood";
                case EffectKind.Resource: return "resource";
                case EffectKind.Item: return "item";
                case EffectKind.Location: return "location";
                case EffectKind.Cultivation: return "cultivation";
                case EffectKind.Realm: return "realm";
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知效果类型");
            }
        }

        /// <summary>突破档位 → JS 字符串（"clear"/"flaw"；None 与 null 统一为 "none"）。</summary>
        public static string ToJs(this ResultTier tier)
        {
            switch (tier)
            {
                case ResultTier.Clear: return "clear";
                case ResultTier.Flaw: return "flaw";
                default: return "none";
            }
        }

        public static ResultTier TierFromJs(string js)
        {
            switch (js)
            {
                case "clear": return ResultTier.Clear;
                case "flaw": return ResultTier.Flaw;
                default: return ResultTier.None;
            }
        }

        public static EffectKind EffectKindFromJs(string js)
        {
            switch (js)
            {
                case "evidence": return EffectKind.Evidence;
                case "flag": return EffectKind.Flag;
                case "mood": return EffectKind.Mood;
                case "resource": return EffectKind.Resource;
                case "item": return EffectKind.Item;
                case "location": return EffectKind.Location;
                case "cultivation": return EffectKind.Cultivation;
                case "realm": return EffectKind.Realm;
                default: throw new ArgumentException("未知效果类型：" + js, nameof(js));
            }
        }
    }
}
