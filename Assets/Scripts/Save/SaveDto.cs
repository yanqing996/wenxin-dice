using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Save
{
    // 本文件：存档 DTO（迁移规格 §5.1 存档层 / §4.9）。
    // 与运行时 POCO 分离，避免序列化器直接写运行时对象图（引用同一性会被复制成两份）。
    // 铁律⑪：【不含 Actors】；铁律⑫：【不含 MemoryIndex】【不含 RNG】。
    // 子结构复用 State 层类型（仅顶层做剔除与投影）。

    /// <summary>顶层 S 的存档快照（对应 JS serializeWorld 的 S，world 已剔除 actors）。</summary>
    [Serializable]
    public sealed class SaveDto
    {
        public int Step;
        public string Phase;
        public FeedbackNote Feedback;
        public string DiceResult;
        public bool ChoiceConflict;
        public bool ChoiceHeal;
        public NpcReaction CurrentNpcReaction;
        public PlayerDto Player;
        public WorldDto World;
        // 注意：不包含 Npcs（NPCS 由 SaveEnvelope 单独一处序列化，铁律⑪）。
    }

    /// <summary>玩家存档快照（对应 §3.2 全部字段）。</summary>
    [Serializable]
    public sealed class PlayerDto
    {
        public Identity Identity;
        public Ability Ability;
        public CultivationState Cultivation;
        public InnateTraits InnateTraits;
        public PlayerPersonality Personality;
        public double Mood;
        public LifeState Life;
        public GoalSet Goals;
        public Dictionary<string, int> Resources = new Dictionary<string, int>();
        public string Location;
        public Dictionary<string, int> Items = new Dictionary<string, int>();
        public MemoryRefs Memory;
        public Dictionary<string, RelationshipState> Relationships = new Dictionary<string, RelationshipState>();
        public CurrentAction CurrentAction;
        public Dictionary<string, FlagValue> Flags = new Dictionary<string, FlagValue>();
        public Dictionary<PersonalityAxis, double> QuizT = new Dictionary<PersonalityAxis, double>();
        public BreakthroughSnapshot Breakthrough;
        public double FinalDemon;
        public int Transformed;
        public string AcceptAns;
    }

    /// <summary>世界存档快照（对应 §3.3），【不含 Actors】（铁律⑪）。</summary>
    [Serializable]
    public sealed class WorldDto
    {
        public GameTime Time;
        public WorldMemoryStore Memory = new WorldMemoryStore();
        // 注意：绝不出现 Actors 字段；校验器显式拒绝含 actors 的存档（铁律⑪）。
    }

    /// <summary>NPC 存档快照（对应 §3.4 全部字段）。</summary>
    [Serializable]
    public sealed class NpcDto
    {
        public Identity Identity;
        public Ability Ability;
        public NpcCultivation Cultivation;
        public InnateTraits InnateTraits;
        public NpcPersonality Personality;
        public double Mood;
        public LifeState Life;
        public GoalSet Goals;
        public NpcResources Resources;
        public MemoryRefs Memory;
        public Dictionary<string, RelationshipState> Relationships = new Dictionary<string, RelationshipState>();
        public CurrentAction CurrentAction;
        public List<NpcTraceEntry> Trajectory = new List<NpcTraceEntry>();
        public NpcDecisionSnapshot LastDecision;
    }
}
