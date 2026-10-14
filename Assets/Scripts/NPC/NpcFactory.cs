using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Npc
{
    /// <summary>
    /// NPC 工厂，对应冻结件 makeNpc(c)（迁移规格 §2.2 NPCState / §5.2）。
    /// 配置 NpcInitData → 运行时 NpcState，并建立初始 relationships["player"] 空关系。
    /// 缺省值语义与 JS makeNpc 的 `||` 兜底一一对应。
    /// </summary>
    public static class NpcFactory
    {
        /// <summary>由一条初始数据构造 NPC 运行时实体（= JS makeNpc）。</summary>
        public static NpcState Create(NpcInitData init)
        {
            if (init == null) throw new ArgumentNullException(nameof(init));

            // 一律深拷贝：init 属于只读配置层（Content.NpcInit），而 Reset() 必须每次产出全新世界。
            // JS makeNpc 虽然按引用取 c.identity 等，但 c 是 reset() 体内的内联字面量（每次调用重新求值），
            // 故 C# 侧必须在构造时拷贝，否则同一进程内第二次 Reset() 会继承上一次的运行时改动。
            var npc = new NpcState();
            npc.Identity = init.Identity != null ? init.Identity.Clone() : new Identity();
            // 以下四项与 JS makeNpc 的 `|| { 默认值 }` 语义一致
            npc.Ability = init.Ability != null ? init.Ability.Clone() : new Ability { GenGu = 5, ShenShi = 5, WuXing = 5 };
            npc.Cultivation = init.Cultivation != null ? init.Cultivation.Clone() : new NpcCultivation { Realm = "炼气三层", Level = 3 };
            npc.InnateTraits = init.InnateTraits != null ? init.InnateTraits.Clone() : new InnateTraits { SpiritRoot = "下品杂灵根" };
            npc.Personality = init.Personality != null ? init.Personality.Clone() : new NpcPersonality();
            npc.Mood = init.Mood;
            npc.Life = init.Life != null ? init.Life.Clone() : new LifeState { Age = 30, Lifespan = 100 };
            npc.Goals = init.Goals != null ? init.Goals.Clone() : new GoalSet();
            npc.Resources = init.Resources != null ? init.Resources.Clone() : new NpcResources { LingGu = 0, SpiritStone = 0 };

            // makeNpc 尾部固定结构：memory 空、relationships 只含 player 且各项为 0、keyMemoryIds 空
            npc.Memory = new MemoryRefs();
            npc.Relationships = new Dictionary<string, RelationshipState>
            {
                { "player", new RelationshipState() }
            };

            // currentAction 初始恒为 idle（type/status=idle，其余为 null/空）
            npc.CurrentAction = new CurrentAction
            {
                Type = "idle",
                Status = ActionStatus.Idle,
                TargetId = null,
                LocationId = null,
                StartedAt = null,
                EndsAt = null,
                Data = new ActionData(),
                Result = null
            };

            npc.Trajectory = new List<NpcTraceEntry>();
            npc.LastDecision = null;
            return npc;
        }

        /// <summary>按列表顺序构造全部 NPC，产出插入有序的 NpcRegistry（D1）。</summary>
        public static NpcRegistry CreateAll(IReadOnlyList<NpcInitData> inits)
        {
            if (inits == null) throw new ArgumentNullException(nameof(inits));

            var registry = new NpcRegistry();
            for (int i = 0; i < inits.Count; i++)
            {
                registry.Add(inits[i].Id, Create(inits[i]));   // 顺序即插入序，禁止改序
            }
            return registry;
        }
    }
}
