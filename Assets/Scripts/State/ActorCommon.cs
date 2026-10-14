using System;
using System.Collections.Generic;
using WenxinMirror.Core;

namespace WenxinMirror.State
{
    // 本文件：玩家与 NPC 共用的实体子结构（迁移规格 §3.2 / §3.4）。
    // 全部为纯数据 class/POCO。
    // 每个类型提供 Clone()：初始数据来自只读配置层（Content），而 Reset() 每次都必须产出全新世界
    // （= JS reset() 每次重新求值内联字面量），故构建实体时一律深拷贝，禁止与配置对象共享引用。

    /// <summary>身份信息（§3.2 / §3.4 identity）。</summary>
    [Serializable]
    public sealed class Identity
    {
        public string Name;
        public string Gender;
        public string Faction;
        public string Occupation;

        public Identity Clone()
        {
            return new Identity { Name = Name, Gender = Gender, Faction = Faction, Occupation = Occupation };
        }
    }

    /// <summary>三围能力（§3.2 / §3.4 ability）。</summary>
    [Serializable]
    public sealed class Ability
    {
        public int GenGu;    // genGu
        public int ShenShi;  // shenShi
        public int WuXing;   // wuXing

        public Ability Clone()
        {
            return new Ability { GenGu = GenGu, ShenShi = ShenShi, WuXing = WuXing };
        }
    }

    /// <summary>先天资质（§3.2 / §3.4 innateTraits）。</summary>
    [Serializable]
    public sealed class InnateTraits
    {
        public string SpiritRoot;                                     // spiritRoot
        public List<string> SpecialTraits = new List<string>();       // specialTraits

        public InnateTraits Clone()
        {
            return new InnateTraits
            {
                SpiritRoot = SpiritRoot,
                SpecialTraits = SpecialTraits != null ? new List<string>(SpecialTraits) : new List<string>()
            };
        }
    }

    /// <summary>
    /// 玩家修为（§3.2 cultivation）：{ realmId, realm(派生显示串), level:int? }。
    /// Level 用 int?（§8.9：无层级境界下为 null）。
    /// </summary>
    [Serializable]
    public sealed class CultivationState
    {
        public string RealmId;   // 指向 RealmTable 的 id
        public string Realm;     // 派生显示串
        public int? Level;       // 无层级境界 = null

        public CultivationState Clone()
        {
            return new CultivationState { RealmId = RealmId, Realm = Realm, Level = Level };
        }
    }

    /// <summary>
    /// NPC 修为（§3.4 cultivation）：{ realm(显示串), level:int }。
    /// 注意：NPC 无 realmId（§8.9），NPC 修为路径与玩家路径不是同一段代码。
    /// </summary>
    [Serializable]
    public sealed class NpcCultivation
    {
        public string Realm;  // 显示串
        public int Level;     // int（NPC 路径不做 int? 语义）

        public NpcCultivation Clone()
        {
            return new NpcCultivation { Realm = Realm, Level = Level };
        }
    }

    /// <summary>寿命（§3.2 / §3.4 life）。玩家初值为 null，NPC 恒为非 null（用 int? 统一承载）。</summary>
    [Serializable]
    public sealed class LifeState
    {
        public int? Age;
        public int? Lifespan;

        public LifeState Clone()
        {
            return new LifeState { Age = Age, Lifespan = Lifespan };
        }
    }

    /// <summary>NPC 资源容器（§3.4 resources）：{ lingGu, spiritStone }。</summary>
    [Serializable]
    public sealed class NpcResources
    {
        public int LingGu;       // lingGu
        public int SpiritStone;  // spiritStone

        public NpcResources Clone()
        {
            return new NpcResources { LingGu = LingGu, SpiritStone = SpiritStone };
        }
    }

    /// <summary>目标（§3.5 / 映射表 #9）：Goal 表示"想达成什么"，与 Action 不可合并（铁律②）。</summary>
    [Serializable]
    public sealed class Goal
    {
        public string Id;
        public GoalType Type;
        public int Priority;
        /// <summary>目标对象 id（冻结件数据中恒为 null）。</summary>
        public string Target;

        public Goal Clone()
        {
            return new Goal { Id = Id, Type = Type, Priority = Priority, Target = Target };
        }
    }

    /// <summary>目标集合（§3.2 / §3.4 goals）：primary 单值 + secondary 列表。</summary>
    [Serializable]
    public sealed class GoalSet
    {
        public Goal Primary;
        public List<Goal> Secondary = new List<Goal>();

        public GoalSet Clone()
        {
            var copy = new GoalSet { Primary = Primary != null ? Primary.Clone() : null };
            if (Secondary != null)
                for (int i = 0; i < Secondary.Count; i++)
                    copy.Secondary.Add(Secondary[i] != null ? Secondary[i].Clone() : null);
            return copy;
        }
    }

    /// <summary>记忆引用（§3.2 / §3.4 memory）。EventMemoryIds 与 KnownWorldMemoryIds 分离。</summary>
    [Serializable]
    public sealed class MemoryRefs
    {
        public List<string> EventMemoryIds = new List<string>();
        public List<string> KnownWorldMemoryIds = new List<string>();
    }
}
