using System;
using System.Collections.Generic;
using WenxinMirror.Core;

namespace WenxinMirror.State
{
    /// <summary>
    /// 判定明细（§3.6 check）：{ dice, roll, dc, ability, label, ok, score?, components? }。
    /// dice≥dc 形态与突破四层评分的复合形态共用本结构。
    /// </summary>
    [Serializable]
    public sealed class CheckResult
    {
        public string Dice;                             // 如 "d20"
        public int? Roll;                               // 骰点结果
        public double? Dc;                              // 门槛
        public string Ability;                          // 能力键（如 genGu）；无则 null
        public string Label;
        public bool? Ok;
        public int[] DiceFaces;
        public string RollMode;
        public int? Modifier;
        public int? Total;
        public string Preparation;
        public string Comparison;
        public double? Score;                           // 复合判定总分（如突破）
        public Dictionary<string, double> Components;   // 复合判定分项（base / cultBonus / moodBonus / diceBonus / cultDiff / gate）
    }

    /// <summary>
    /// 统一 Result，玩家事件与 NPC 行动共用（§3.6 / 映射表 #12）。
    /// 三态 ResultStatus，禁止用 bool 表达成败（铁律⑤）。
    /// </summary>
    [Serializable]
    public sealed class ActionResult
    {
        public string Source;                                   // "event" | "npcAction" | "breakthrough"
        public string ActorId;
        public string Type;                                     // 行动类型 / 事件 id / "zhuji"（recentActionPenalty 依赖该字段）
        public string OptionId;
        public ResultStatus Status;
        public string Reason;
        public CheckResult Check;
        public ResultTier? Tier;
        public double? Score;
        public Dictionary<string, FlagValue> Effects = new Dictionary<string, FlagValue>();
        public List<string> MemoryIds = new List<string>();
        public GameTime At;
    }
}
