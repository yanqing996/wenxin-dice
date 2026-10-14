using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// NpcNpcEventSystem（迁移规格 §4.10，对应 JS processNpcNpcEvents）。
    /// 职责：NPC-NPC / 世界事件处理（信息传播、互动结算）—— 在决策前刷新世界。
    /// 输入：GameState、PrototypeConfig、ContentDatabase。
    /// 输出：无（冻结件中为空实现占位）。
    /// 可改状态：无（空实现）。
    /// 禁改状态：全部（空实现）。
    /// 依赖：无。
    /// 【冻结事实】冻结件中 pocessNpcNpcEvents 是空实现占位，互动结算实际发生在 completeNpcAction 内
    /// （CurrentActionSystem）。C# 同样保留空实现，不作为迁移改进点（§4.10）。
    /// </summary>
    public sealed class NpcNpcEventSystem
    {
        /// <summary>= JS processNpcNpcEvents（冻结件中本就为空实现占位，worldTick 阶段⑥）。</summary>
        public void Process(GameState state, PrototypeConfig config, ContentDatabase content)
        {
            // 空实现：与冻结件一致（冻结事实，不作为迁移改进点，§4.10）。
        }
    }
}
