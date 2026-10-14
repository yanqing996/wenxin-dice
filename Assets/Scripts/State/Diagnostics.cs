using System;
using System.Collections.Generic;
using WenxinMirror.Core;

namespace WenxinMirror.State
{
    // 本文件：诊断类数据（§3.1 feedback / §4.10 currentNpcReaction / 映射表 #23、#24）。
    // 全部不参与任何判定（§2.2 约束）。

    /// <summary>反馈旁白（§3.1 S.feedback = { type, text }）。文案属表示层。</summary>
    [Serializable]
    public sealed class FeedbackNote
    {
        public string Type;   // 旁白 / NPC / 心魔
        public string Text;
    }

    /// <summary>关系分项快照（§9.3 breakdown.relationship.*）。</summary>
    [Serializable]
    public sealed class RelationshipBreakdown
    {
        public double Trust;
        public double Debt;
        public double Grievance;
        public double Familiarity;
        public double Attitude;
    }

    /// <summary>骰子分项快照（§4.10 breakdown.dice）。</summary>
    [Serializable]
    public sealed class DiceBreakdown
    {
        public string Type;   // "d20"
        public int Result;
    }

    /// <summary>NPC 反应分项（§4.10 breakdown）：可追溯"为什么他这么反应"。</summary>
    [Serializable]
    public sealed class NpcReactionBreakdown
    {
        public RelationshipBreakdown Relationship;
        public NpcPersonality Personality;
        public double Mood;
        public double HelpScore;
        public DiceBreakdown Dice;
    }

    /// <summary>
    /// NPC 反应（§4.10 npcReact 只读产出）：{ Attitude, Willingness, Tone, Conceal, Text, Breakdown }。
    /// attitude/willingness/tone/conceal 为 JS 字符串字面量；骰子仅参与 tone（§7.1）。
    /// </summary>
    [Serializable]
    public sealed class NpcReaction
    {
        public string Attitude;     // "warm" | "neutral" | "cold" | "hostile"
        public string Willingness;  // "help" | "condition" | "refuse"
        public string Tone;         // "" | "爽快地" | "犹豫了一下，"
        public string Conceal;      // "honest" | "reserved" | "hidden"
        public string Text;
        public NpcReactionBreakdown Breakdown;
    }

    /// <summary>
    /// 轨迹条目分型 payload（§8.1：不用 object，按 TraceKind 取用）。
    /// 字段并集来自冻结件 npcTrace 的各 kind 调用点。
    /// </summary>
    [Serializable]
    public sealed class NpcTraceDetail
    {
        public string Action;
        public string TargetName;
        public Dictionary<string, double> Scores;
        // 冻结件 complete 轨迹的 detail.effects = result.effects（可含字符串，如 travel 的 location:"arrived"），
        // 故必须用 FlagValue 变体承载，不能用 Dictionary<string,double>。
        public Dictionary<string, FlagValue> Effects;
        // 冻结件 relation 轨迹的 detail.effect 恒为数值（relationEffect 四维 + lingGu）。
        public Dictionary<string, double> Effect;
        public string Reason;
        public string FromName;
        public string Text;
        public string MemoryId;
    }

    /// <summary>轨迹条目（映射表 #23）：{ day(显示串), absDay, kind, detail }。</summary>
    [Serializable]
    public sealed class NpcTraceEntry
    {
        public string Day;      // 显示串，如 "1年1月1日"
        public int AbsDay;      // WorldTimeSystem.ToDays
        public TraceKind Kind;
        public NpcTraceDetail Detail;
    }

    /// <summary>决策评分分项（§9.6 parts）：goal/personality/mood/resource/relation/penalty/total。</summary>
    [Serializable]
    public sealed class NpcScoreParts
    {
        public double Goal;
        public double Personality;
        public double Mood;
        public double Resource;
        public double Relation;
        public double Penalty;
        public double Total;
    }

    /// <summary>决策快照中的目标摘要。</summary>
    [Serializable]
    public sealed class GoalBrief
    {
        public GoalType Type;
        public int Priority;
    }

    /// <summary>决策快照中的关系摘要。</summary>
    [Serializable]
    public sealed class NpcRelationBrief
    {
        public string Who;
        public double Attitude;
        public double Trust;
        public double Familiarity;
        public double Debt;
        public double Grievance;
    }

    /// <summary>
    /// 最近一次决策快照（映射表 #24 / §9.4 lastDecision 归一化签名）。
    /// 运行期追加，仅用于可解释性追溯，不参与判定。
    /// </summary>
    [Serializable]
    public sealed class NpcDecisionSnapshot
    {
        public string Day;                                // 显示串
        public string Action;
        public string TargetId;
        public string TargetName;
        public Dictionary<string, double> Scores;         // 各行动总分
        public NpcScoreParts Parts;
        public double Mood;
        public int LingGu;
        public int Cultivation;
        public int MemoryCount;
        public string LastAction;
        public List<GoalBrief> Goals = new List<GoalBrief>();
        public List<NpcRelationBrief> Relations = new List<NpcRelationBrief>();
    }
}
