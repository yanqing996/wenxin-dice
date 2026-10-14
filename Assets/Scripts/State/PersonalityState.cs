using System;
using System.Collections.Generic;
using WenxinMirror.Core;

namespace WenxinMirror.State
{
    /// <summary>单个人格轴的画像状态（§3.2 axes[axis] = { T, C, doubt }）。</summary>
    [Serializable]
    public sealed class AxisState
    {
        public double T;      // 倾向
        public double C;      // 置信/证据量
        public int Doubt;     // 怀疑期余量
    }

    /// <summary>
    /// 玩家人格（§3.2 personality）：{ axes, demon, conflicted }。
    /// Axes / Conflicted 以 PersonalityAxis 为键；Conflicted 记录矛盾发生时的 C（整数）。
    /// </summary>
    [Serializable]
    public sealed class PlayerPersonality
    {
        public Dictionary<PersonalityAxis, AxisState> Axes = new Dictionary<PersonalityAxis, AxisState>();
        public double Demon;
        public Dictionary<PersonalityAxis, int> Conflicted = new Dictionary<PersonalityAxis, int>();
    }

    /// <summary>
    /// NPC 静态人格（§3.4 personality）：{ 慈悲, 谨慎, 世故 }（静态整数值）。
    /// 对应 CFG.npcSelection.personality 的键。
    /// </summary>
    [Serializable]
    public sealed class NpcPersonality
    {
        public int Compassion;    // 慈悲
        public int Caution;       // 谨慎
        public int Worldliness;   // 世故

        public NpcPersonality Clone()
        {
            return new NpcPersonality { Compassion = Compassion, Caution = Caution, Worldliness = Worldliness };
        }
    }
}
