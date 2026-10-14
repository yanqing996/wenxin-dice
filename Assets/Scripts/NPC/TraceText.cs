using System;
using WenxinMirror.State;

namespace WenxinMirror.Npc
{
    /// <summary>
    /// 轨迹文本化，对应冻结件 traceText(t)（迁移规格 §8.1 / §9.4 轨迹归一化签名）。
    /// 只读：把 NpcTraceEntry 还原为可读文本，不参与任何判定。
    /// </summary>
    public static class TraceText
    {
        /// <summary>按 kind 渲染轨迹条目文本（= JS traceText）。</summary>
        public static string Render(NpcTraceEntry entry)
        {
            throw new NotImplementedException("S0 骨架：TraceText.Render 在 S13 实现（对齐 traceText）");
        }
    }
}
