using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace WenxinMirror.State
{
    /// <summary>
    /// 世界全局记忆层（§3.3 world.memory = { eventMemories[], worldMemories[] }）。
    /// 全局事实层：发生 ≠ 知道。
    /// </summary>
    [Serializable]
    public sealed class WorldMemoryStore
    {
        public List<EventMemory> EventMemories = new List<EventMemory>();
        public List<WorldMemory> WorldMemories = new List<WorldMemory>();
    }

    /// <summary>
    /// 世界状态，对应冻结件 S.world（迁移规格 §3.3 / 映射表 #3）。
    /// Actors 是引用 GameState.Npcs 的只读视图，非序列化字段（铁律⑪ / §8.5）。
    /// 纯数据、无业务方法。
    /// </summary>
    [Serializable]
    public sealed class WorldState
    {
        public GameTime Time;
        public WorldMemoryStore Memory = new WorldMemoryStore();

        /// <summary>
        /// 指向 GameState.Npcs 的同一引用（非副本、非序列化字段）。
        /// 唯一赋值点：GameRoot.Reset() / SaveSystem.Load() 末尾（铁律⑪）。
        /// [NonSerialized] 用于 BinaryFormatter；[JsonIgnore] 用于 System.Text.Json（S12 存档）。
        /// </summary>
        [NonSerialized]
        [JsonIgnore]
        public IReadOnlyDictionary<string, NpcState> Actors;
    }
}
