using System;
using System.Collections.Generic;

namespace WenxinMirror.State
{
    /// <summary>
    /// NPC 实体，对应冻结件 NPCS[id]（迁移规格 §3.4 / 映射表 #4）。
    /// 绝不可用 struct：多处按引用读写，且 S.world.actors 与之同引用。
    /// 纯数据、无业务方法。
    /// </summary>
    [Serializable]
    public sealed class NpcState
    {
        public Identity Identity;
        public Ability Ability;
        public NpcCultivation Cultivation;        // { realm(显示串), level:int }（无 realmId，§8.9）
        public InnateTraits InnateTraits;
        public NpcPersonality Personality;
        public double Mood;
        public LifeState Life;
        public GoalSet Goals;
        public NpcResources Resources;
        public MemoryRefs Memory;
        public Dictionary<string, RelationshipState> Relationships = new Dictionary<string, RelationshipState>(); // 键含 "player" 与其它 npcId
        public CurrentAction CurrentAction;
        public List<NpcTraceEntry> Trajectory = new List<NpcTraceEntry>();
        public NpcDecisionSnapshot LastDecision;  // 运行期追加（JS 中为隐式字段）
    }
}
