using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// MemorySystem（迁移规格 §4.2，对应 JS addEventMemory / getMemoryWeight / getMemById）。
    /// 职责：写入事件记忆、维护 id→记忆索引、按当前时间计算有效权重。
    /// 输入：GameState、文本/重要度/参与者/类型/关系语义、当前时间。
    /// 输出：新增 EventMemory；写入 MemoryIndex；返回 memoryId。
    /// 可改状态：World.Memory.EventMemories、MemoryIndex（派生，不入档，D6）。
    /// 禁改状态：Importance（永久不变）、任何关系数字、任何实体状态。
    /// 依赖：WorldTimeSystem（权重按当前时间）。
    /// 约束：Involved 与 KnownBy 分离（铁律④）；GetMemById 走索引 + 回退线性查找（等价）。
    /// </summary>
    public sealed class MemorySystem
    {
        /// <summary>id→EventMemory 派生索引；不入档，读档后由 EventMemories 重建（D6）。</summary>
        public readonly MemoryIndex Index = new MemoryIndex();

        /// <summary>权重计算依赖的世界时间系统（DaysBetween）。</summary>
        private readonly WorldTimeSystem _time = new WorldTimeSystem();

        /// <summary>
        /// 写入一条事件记忆（= JS addEventMemory）。
        /// id = "em_{count}_{ticks}"：count 为写入前 EventMemories 长度（单调），ticks 段不参与等价比对（§8.3）。
        /// </summary>
        public EventMemory AddEventMemory(GameState state, string text, int importance, List<string> involved, string type,
            RelationEffect relationEffect, List<string> knownBy, RelationEffect playerRelationEffect)
        {
            List<EventMemory> store = state.World.Memory.EventMemories;

            var mem = new EventMemory();
            mem.Id = "em_" + store.Count + "_" + DateTime.UtcNow.Ticks;
            mem.Time = state.World.Time;
            mem.Text = text;
            mem.Importance = importance != 0 ? importance : 1;                          // importance || 1
            mem.Involved = involved != null ? involved : new List<string>();            // involved || []
            mem.Type = string.IsNullOrEmpty(type) ? "event" : type;                     // type || "event"
            // knownBy || (involved ? [...involved] : [])：必须是副本，禁止与 Involved 共享引用（铁律④）
            mem.KnownBy = knownBy != null
                ? knownBy
                : (involved != null ? new List<string>(involved) : new List<string>());
            mem.RelationEffect = relationEffect;                                        // || null
            mem.PlayerRelationEffect = playerRelationEffect;                            // || null

            store.Add(mem);
            Index.Set(mem.Id, mem);
            return mem;
        }

        /// <summary>当前有效权重（= JS getMemoryWeight）：r1(importance × max(衰减下限, 1 - 衰减率×天数))。</summary>
        public double GetMemoryWeight(EventMemory mem, GameTime now, PrototypeConfig config)
        {
            int daysSince = _time.DaysBetween(mem.Time, now, config);
            TimeConfig c = config.Time;
            double decay = Math.Max(c.MemoryDecayFloor, 1 - c.MemoryDecayRate * daysSince);
            return JsNum.R1(mem.Importance * decay);
        }

        /// <summary>按 id 取记忆（= JS getMemById）：索引优先，缺失回退线性查找。</summary>
        public EventMemory GetMemById(GameState state, string id)
        {
            EventMemory mem;
            if (Index.TryGet(id, out mem)) return mem;

            List<EventMemory> store = state.World.Memory.EventMemories;
            for (int i = 0; i < store.Count; i++)
            {
                if (store[i].Id == id) return store[i];
            }
            return null;
        }

        /// <summary>读档后重建派生索引（铁律⑪⑫：索引不序列化，由 EventMemories 重建）。</summary>
        public void RebuildIndex(GameState state)
        {
            Index.Clear();
            List<EventMemory> store = state.World.Memory.EventMemories;
            for (int i = 0; i < store.Count; i++)
            {
                Index.Set(store[i].Id, store[i]);
            }
        }
    }
}
