using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Events
{
    /// <summary>
    /// 条件求值器（迁移规格 §2.2 EventData / §8.11）：承载 JS 中可为函数的 condition。
    /// 数据资产只存 condition 的 id，运行时由本接口求值。
    /// </summary>
    public interface IConditionEvaluator
    {
        bool Evaluate(GameState state, ContentDatabase content);
    }

    /// <summary>
    /// 上下文提供者（迁移规格 §2.2 EventData / §8.11）：承载 JS 中可为函数的 ctxFn。
    /// 产出「维度 → 标签」，供 ctxAddSum 求情境加值。
    /// </summary>
    public interface IContextProvider
    {
        IReadOnlyDictionary<string, string> Provide(GameState state, ContentDatabase content);
    }
}
