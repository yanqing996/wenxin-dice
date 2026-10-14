using System;
using System.Collections.Generic;
using WenxinMirror.Core;

namespace WenxinMirror.State
{
    /// <summary>
    /// 玩家实体，对应冻结件 S.player（迁移规格 §3.2 / 映射表 #2）。
    /// 与 NPCState 同构但独立；必须引用语义（deriveRelationship 会就地写入 relationships）。
    /// 纯数据、无业务方法。
    /// </summary>
    [Serializable]
    public sealed class PlayerState
    {
        public Identity Identity;
        public Ability Ability;
        public CultivationState Cultivation;                       // { realmId, realm(派生), level:int? }
        public InnateTraits InnateTraits;
        public PlayerPersonality Personality;                      // { axes, demon, conflicted }
        public double Mood;                                        // 0..100
        public LifeState Life;
        public GoalSet Goals;
        public Dictionary<string, int> Resources = new Dictionary<string, int>();   // { lingGu, spiritStone }
        public string Location;                                    // locationId
        public Dictionary<string, int> Items = new Dictionary<string, int>();       // { itemId: quantity }
        public MemoryRefs Memory;
        public Dictionary<string, RelationshipState> Relationships = new Dictionary<string, RelationshipState>(); // player → npcId
        public CurrentAction CurrentAction;
        public Dictionary<string, FlagValue> Flags = new Dictionary<string, FlagValue>();
        public Dictionary<PersonalityAxis, double> QuizT = new Dictionary<PersonalityAxis, double>();
        public BreakthroughSnapshot Breakthrough;                  // null = 未发起/未落地
        public double FinalDemon;
        public int Transformed;
        public string AcceptAns;
    }

    /// <summary>突破快照（§3.2 S.player.breakthrough）。</summary>
    [Serializable]
    public sealed class BreakthroughSnapshot
    {
        public int D;
        public double CultBonus;
        public double MoodBonus;
        public double DiceBonus;
        public double Score;
        public int Gate;
        public int CultDiff;
        public ResultStatus Status;
        public ResultTier? Tier;
    }
}
