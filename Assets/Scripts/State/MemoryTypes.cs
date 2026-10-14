using System;
using System.Collections.Generic;

namespace WenxinMirror.State
{
    /// <summary>
    /// 关系语义（§3.6 relationEffect）：四个可空增量。
    /// trust/debt/grievance 是视角绑定的，不能镜像（§2.2 / §4.3）。
    /// </summary>
    [Serializable]
    public sealed class RelationEffect
    {
        public double? Trust;
        public double? Familiarity;
        public double? Debt;
        public double? Grievance;
    }

    /// <summary>
    /// 事件记忆（§3.6 / 映射表 #6）。
    /// Involved 与 KnownBy 为两个独立列表（铁律④）：默认 KnownBy 为 Involved 的副本，非引用共享。
    /// importance 永久不变；当前有效权重由 MemorySystem.GetMemoryWeight 动态计算。
    /// </summary>
    [Serializable]
    public sealed class EventMemory
    {
        public string Id;                                      // "em_{count}_{ticks}"（时间戳段不参与比对，§8.3）
        public GameTime Time;
        public string Text;
        public int Importance;
        public List<string> Involved = new List<string>();      // 直接参与者
        public string Type;
        public List<string> KnownBy = new List<string>();       // 知道者（默认 = Involved 副本；share_info 可扩展）
        public RelationEffect RelationEffect;                   // NPC 视角
        public RelationEffect PlayerRelationEffect;             // 玩家视角（不镜像）
    }

    /// <summary>
    /// 世界记忆（§3.3 world.memory.worldMemories）。
    /// 冻结件中 worldMemories 恒为空、规格未定义其字段；此处按最小结构占位（供后续 §3.3 结构对照复核）。
    /// </summary>
    [Serializable]
    public sealed class WorldMemory
    {
        public string Id;
        public GameTime Time;
        public string Text;
        public List<string> Involved = new List<string>();
    }

    /// <summary>
    /// id→EventMemory 索引（§3.6 末段）：派生物，每次记忆新增时写入，
    /// 读档后由 World.Memory.EventMemories 重建，不入档（D6）。
    /// </summary>
    public sealed class MemoryIndex
    {
        private readonly Dictionary<string, EventMemory> _map = new Dictionary<string, EventMemory>();

        public int Count { get { return _map.Count; } }

        public void Set(string id, EventMemory mem)
        {
            _map[id] = mem;
        }

        public bool TryGet(string id, out EventMemory mem)
        {
            return _map.TryGetValue(id, out mem);
        }

        public void Clear()
        {
            _map.Clear();
        }
    }
}
