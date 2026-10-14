using System;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.DevTools
{
    /// <summary>总回归结果：Pass 与输出文本（末行为 ALL PASS 或 FAILED）。</summary>
    public sealed class FullRegressionResult
    {
        public bool Pass;
        public string Output;
    }

    /// <summary>
    /// 一键总回归入口（= F-2，迁移规格 §9.2 / §9.5）。
    /// 汇总阶段 A~E：数据引用校验（F-1）、单函数比对、集成哈希、存档四类拒绝、快照等价。
    /// 输出口径与既有门禁一致：末行 ALL PASS / FAILED，exit 0/1。
    /// </summary>
    public static class FullRegressionRunner
    {
        /// <summary>跑完整回归，返回 Pass 与输出文本（末行 ALL PASS / FAILED）。</summary>
        public static FullRegressionResult RunAll(GameState state, ContentDatabase content, PrototypeConfig config, IRng rng)
        {
            throw new NotImplementedException("S0 骨架：FullRegressionRunner 在 S13 实现（输出 ALL PASS / FAILED）");
        }
    }
}
