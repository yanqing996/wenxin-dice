using System;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.Save;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// SaveSystem（迁移规格 §4.9，对应 JS serializeWorld / validateSaveShape / loadWorld / slot* / inspectSlot）。
    /// 职责：序列化 → 版本校验 → 结构校验 → 整体替换 + 引用重绑 + 索引重建；档位只读检查。
    /// 输入：GameState（存）/ string json（读）。
    /// 输出：SaveResult{ Status, Reason }。
    /// 可改状态：仅在【校验全部通过后】整体替换 GameState（本约束由 SaveShapeValidator 先校验再由 SaveSystem 替换保证）。
    /// 禁改状态：四类非法存档（版本不符 / JSON 损坏 / 结构缺字段 / 字段类型错误）下【零副作用】。
    /// 依赖：全部状态层（只读）+ ContentDatabase（校验 realmId 合法性）。
    /// 约束：只序列化一份 actors（铁律⑪）；RNG 不入档（铁律⑫）；InspectSlot 与 Load 完全分离实现路径（§8.6）。
    /// </summary>
    public sealed class SaveSystem
    {
        /// <summary>序列化（= JS serializeWorld）：产出 SaveEnvelope（含版本、savedAt、S、NPCS、LOG）。</summary>
        public SaveEnvelope Serialize(GameState state)
        {
            throw new NotImplementedException("S0 骨架：Serialize 在 S12 实现（actors 只序列化一份，铁律⑪）");
        }

        /// <summary>
        /// 读档（= JS loadWorld）：解析 → 版本 → 结构校验 → 整体替换 + 引用重绑 + 索引重建。
        /// 必须先校验全部通过再替换（先校验后替换）；任一失败则零副作用。
        /// </summary>
        public SaveResult Load(string json, GameRoot root, ContentDatabase content)
        {
            throw new NotImplementedException("S0 骨架：Load 在 S12 实现（先校验后整体替换；末步 World.Actors = Npcs）");
        }

        /// <summary>写入档位（= JS saveToSlot）。</summary>
        public SaveResult SaveToSlot(int slot, GameState state, ISlotStore store)
        {
            throw new NotImplementedException("S0 骨架：SaveToSlot 在 S12 实现");
        }

        /// <summary>从档位读取（= JS loadFromSlot）。</summary>
        public SaveResult LoadFromSlot(int slot, GameRoot root, ContentDatabase content, ISlotStore store)
        {
            throw new NotImplementedException("S0 骨架：LoadFromSlot 在 S12 实现");
        }

        /// <summary>档位元数据（= JS slotInfo）：只读，不加载。</summary>
        public SlotMeta SlotInfo(int slot, ISlotStore store)
        {
            throw new NotImplementedException("S0 骨架：SlotInfo 在 S12 实现");
        }

        /// <summary>
        /// 存档只读检查器（= JS inspectSlot / F-3）：纯只读，不改当前世界，
        /// 与 Load 完全分离实现路径（§4.9 / §8.6）。
        /// </summary>
        public SaveInspectResult InspectSlot(int slot, ISlotStore store)
        {
            throw new NotImplementedException("S0 骨架：InspectSlot 在 S12/S13 实现（与 Load 完全分离）");
        }
    }
}
