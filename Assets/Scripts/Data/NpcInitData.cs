using System;
using System.Collections.Generic;
using WenxinMirror.State;

namespace WenxinMirror.Data
{
    /// <summary>
    /// NPC 初始数据（迁移规格 §5.2「NPC 初始数据」/ 映射表 #5）。
    /// 列表顺序即插入序（D1）；与运行时 NpcState 分离，由 NpcFactory.Create 转换。
    /// 纯 [Serializable] POCO，无 UnityEngine 依赖。
    /// 字段对应 JS makeNpc(c) 的入参。
    /// </summary>
    [Serializable]
    public sealed class NpcInitData
    {
        public string Id;                    // = NPCS 的键（NpcState 本身不含 id）
        public Identity Identity;
        public Ability Ability;
        public NpcCultivation Cultivation;   // { realm(显示串), level:int }（NPC 无 realmId）
        public InnateTraits InnateTraits;
        public NpcPersonality Personality;   // { 慈悲, 谨慎, 世故 }
        public double Mood;
        public LifeState Life;
        public GoalSet Goals;
        public NpcResources Resources;
    }
}
