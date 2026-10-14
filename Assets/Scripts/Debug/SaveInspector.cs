using System;
using WenxinMirror.Save;

namespace WenxinMirror.DevTools
{
    /// <summary>
    /// 存档只读检查器（= F-3 inspectSlot，迁移规格 §4.9 / §8.6）。
    /// 纯只读：不写档、不改当前世界，且与加载路径【完全分离】实现（不走 Load / Validate-替换链路）。
    /// </summary>
    public static class SaveInspector
    {
        /// <summary>检查一段存档 JSON（只读，不加载）。</summary>
        public static SaveInspectResult Inspect(string json)
        {
            throw new NotImplementedException("S0 骨架：SaveInspector.Inspect 在 S13 实现（与 Load 完全分离）");
        }

        /// <summary>检查档位（只读，不加载）。</summary>
        public static SaveInspectResult InspectSlot(int slot, ISlotStore store)
        {
            throw new NotImplementedException("S0 骨架：SaveInspector.InspectSlot 在 S13 实现（与 Load 完全分离）");
        }
    }
}
