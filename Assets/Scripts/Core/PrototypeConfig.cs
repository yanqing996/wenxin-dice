using System;
using System.Collections.Generic;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 原型参数表，对应冻结件顶层 const CFG。
    ///
    /// 键名逐条照录冻结件（迁移规格 §5.2）：所有系统只读引用，禁止把参数写死在系统代码里。
    /// 本类是纯 POCO（[Serializable]），JSON 可加载、Unity 无关；
    /// Unity 编辑器外壳见 Assets/Scripts/Data/ScriptableObjectAssets.cs 的 PrototypeConfigAsset。
    ///
    /// 【冻结】人格核心段（QuizW … EndT2）与 CtxAdd 属 v0.4-FREEZE 区，逐字符不可改。
    /// </summary>
    [Serializable]
    public sealed class PrototypeConfig
    {
        // ===== 人格核心（v0.4-FREEZE）=====
        public double QuizW = 0.6;
        public double QuizCFloor = 25;
        public double DoubtMult = 1.3;
        public int DoubtLen = 2;
        public double StableE = 3;
        public double HealAmt = 2;
        public double ConflictGateC = 45;
        public double WcSpan = 50;
        public double DemonBase = 1.5;
        public double DemonSlope = 10.5;
        public double MoodBase = 2;
        public double MoodSlope = 8;
        public double CDropBase = 5;
        public double CDropSlope = 13;
        /// <summary>JS 键名 "kTBase"：camelCase 策略会把 "KTBase" 写成 "ktBase"，故显式钉住。</summary>
        [System.Text.Json.Serialization.JsonPropertyName("kTBase")]
        public double KTBase = 0.5;
        /// <summary>JS 键名 "kTSlope"（同上）。</summary>
        [System.Text.Json.Serialization.JsonPropertyName("kTSlope")]
        public double KTSlope = 0.3;
        public double RegainPerE = 2;
        public double RegainCap = 20;
        public double StrongDemon = 9;
        public double MidDemon = 4;
        public double LowE = 1;
        public double EstablishC = 50;
        public double FlipMinQuiz = 0.5;
        public ResolveFactors Resolve = new ResolveFactors();
        public double DepthBase = 15;
        public double DepthPerC = 0.1;
        public double AcceptClear = 10;
        public double EndT1 = 55;
        public double EndT2 = 30;

        /// <summary>情境加值表（v0.4 改加法）。键为中文标签，故必须走 JSON 导入（Unity JsonUtility 不支持嵌套字典）。</summary>
        public CtxAddTable CtxAdd = new CtxAddTable();

        public double EMax = 5;
        public double EMin = -5;

        // ===== 突破四层评分（v0.4 冻结值；v0.6-D 只包进统一 Result，不改数字）=====
        public BreakthroughConfig Breakthrough = new BreakthroughConfig();

        // ===== v0.5-A：世界时间 / 记忆 / 关系 =====
        public TimeConfig Time = new TimeConfig();
        public NpcConfig Npc = new NpcConfig();

        // ===== v0.5-B-2：固定行动定义（duration 单位：天）=====
        public List<NpcActionDef> NpcAction = new List<NpcActionDef>();

        // ===== v0.5-B-3 / B-5：Goal/Action 选择评分参数 =====
        public NpcSelectionConfig NpcSelection = new NpcSelectionConfig();

        // ===== v0.5-B：NPCReaction 参数 =====
        public NpcReactionConfig NpcReaction = new NpcReactionConfig();
    }

    [Serializable]
    public sealed class ResolveFactors
    {
        public double Same = 2.0;
        public double Accept = 0.3;
        /// <summary>JS 键名为全小写 "dontknow"（camelCase 策略会产出 "dontKnow"，故显式钉住）。</summary>
        [System.Text.Json.Serialization.JsonPropertyName("dontknow")]
        public double DontKnow = 0.8;
        public double Forced = 1.2;
    }

    /// <summary>
    /// CFG.ctxAdd 情境加值表。JS 结构：{ cost{...}, risk{...}, info{...}, relation{...}, social{...}, irreversible{...} }
    /// 每张子表是「中文标签 → 整数加值」。保持有序字典语义（遍历顺序影响 ctxAddSum 求和顺序）。
    /// </summary>
    [Serializable]
    public sealed class CtxAddTable
    {
        public List<CtxAddGroup> Groups = new List<CtxAddGroup>();

        public int Lookup(string dimension, string label)
        {
            for (int i = 0; i < Groups.Count; i++)
            {
                if (Groups[i].Dimension != dimension) continue;
                return Groups[i].Lookup(label);
            }
            return 0;
        }
    }

    [Serializable]
    public sealed class CtxAddGroup
    {
        public string Dimension;
        public List<CtxAddEntry> Entries = new List<CtxAddEntry>();

        public int Lookup(string label)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Label == label) return Entries[i].Value;
            }
            return 0;
        }
    }

    [Serializable]
    public sealed class CtxAddEntry
    {
        public string Label;
        public int Value;
    }

    [Serializable]
    public sealed class BreakthroughConfig
    {
        public double BaseRate = 50;
        /// <summary>炼气九层 = 修为 9，门槛 8。</summary>
        public int Gate = 8;
        public double CultivationBonus = 3;
        /// <summary>[[90,15],[60,0],[30,-10],[0,-25]] —— 按序扫描，命中第一条 mood &gt;= At。</summary>
        public List<MoodBonusBand> MoodBonus = new List<MoodBonusBand>();
        /// <summary>d20 的映射：1 → DiceMap[0]，20 → DiceMap[1]。</summary>
        public double[] DiceMap = { -15, 15 };
        public double TierClear = 70;
        public double TierFlaw = 40;
        /// <summary>v0.6-D：突破失败的心境打击；不损修为、可重试。</summary>
        public double FailMood = -15;
    }

    [Serializable]
    public sealed class MoodBonusBand
    {
        public double At;
        public double Bonus;
    }

    [Serializable]
    public sealed class TimeConfig
    {
        public int DaysPerMonth = 30;
        public int MonthsPerYear = 12;
        public int DaysPerYear = 360;
        public double MoodRecoverPerDay = 1;
        public double NpcMoodRecoverPerDay = 1;
        public double MemoryDecayRate = 0.002;
        public double MemoryDecayFloor = 0.1;
    }

    [Serializable]
    public sealed class NpcConfig
    {
        /// <summary>重要度 ≥ 该值进入 keyMemories。</summary>
        public int KeyMemoryImportance = 2;
        public double AttitudeTrustW = 1.0;
        public double AttitudeDebtW = 0.3;
        public double AttitudeGrievanceW = 0.5;
    }

    /// <summary>
    /// CFG.npcAction 的一条行动定义。顺序 = 声明序 = 候选顺序（D1，禁止无序容器参与遍历）。
    /// Effect 保留为「键 → 数值」的原样表达（如 { cultivation:1 } / { lingGu:5 } / { mood:15 }）。
    /// </summary>
    [Serializable]
    public sealed class NpcActionDef
    {
        public string Type;     // "cultivate" / "gather" / "travel" / "rest" / "visit" / "trade" / "share_info"
        public int Duration;
        public List<NpcActionEffectEntry> Effect = new List<NpcActionEffectEntry>();
    }

    [Serializable]
    public sealed class NpcActionEffectEntry
    {
        public string Key;      // "cultivation" / "lingGu" / "location" / "mood" ...
        public int Value;       // 数值型效果
        public string TextValue; // 文本型效果（如 location:"arrived"）；数值型时为 null
    }

    [Serializable]
    public sealed class NpcSelectionConfig
    {
        /// <summary>行动 → 目标类型：cultivate→cultivation, gather→resource, rest→recovery, visit→social, trade→resource, share_info→social。</summary>
        public List<ActionGoalMapping> ActionGoalMap = new List<ActionGoalMapping>();
        /// <summary>最近同行动惩罚（避免死循环）。</summary>
        public double RecentActionPenalty = 35;
        /// <summary>人格倾向权重：行动 → { 人格轴: 权重 }。</summary>
        public List<ActionAxisWeights> Personality = new List<ActionAxisWeights>();
        /// <summary>心境倾向权重：行动 → 系数（mood-50 为基准差；负值表示心境低时加分）。</summary>
        public List<ActionScalar> Mood = new List<ActionScalar>();
        public double LingGuThreshold = 10;
        /// <summary>每缺 1 点灵谷，采集 +3 分。</summary>
        public double GatherResourceBonus = 3.0;
        public double VisitTrustWeight = 0.3;
        // ===== v0.5-B-5 =====
        public double SocialFamiliarityW = 0.4;
        public double TradeDebtW = 0.2;
        public double ShareInfoTrustW = 0.5;
        public double SocialGoalBonus = 20;

        public GoalType? GoalOf(string actionType)
        {
            for (int i = 0; i < ActionGoalMap.Count; i++)
            {
                if (ActionGoalMap[i].ActionType == actionType) return ActionGoalMap[i].Goal;
            }
            return null;
        }
    }

    [Serializable]
    public sealed class ActionGoalMapping
    {
        public string ActionType;
        public GoalType Goal;
    }

    [Serializable]
    public sealed class ActionAxisWeights
    {
        public string ActionType;
        public List<AxisWeight> Weights = new List<AxisWeight>();
    }

    [Serializable]
    public sealed class AxisWeight
    {
        public PersonalityAxis Axis;
        public double Weight;
    }

    [Serializable]
    public sealed class ActionScalar
    {
        public string ActionType;
        public double Value;
    }

    [Serializable]
    public sealed class NpcReactionConfig
    {
        /// <summary>attitude 阈值（由 RelationshipState.attitude 决定，骰子不参与）。</summary>
        public double AttitudeWarm = 30;
        public double AttitudeCold = -30;
        /// <summary>helpScore 系数（直接取 trust/debt/grievance，不经过 attitude）。</summary>
        public double HelpTrustW = 0.45;
        public double HelpDebtW = 0.25;
        public double HelpGrievanceW = 0.45;
        public double HelpCompassionW = 3.0;
        public double HelpMoodW = 0.1;
        public double HelpThreshold = 25;
        public double RefuseThreshold = -15;
        /// <summary>conceal 三档（trust 阈值）。</summary>
        public double ConcealTrustHigh = 50;
        public double ConcealTrustMid = 25;
        public double ConcealTrustLow = 0;
    }
}
