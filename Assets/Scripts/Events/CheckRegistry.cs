using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.Events
{
    /// <summary>
    /// 命名复合判定执行器（迁移规格 §4.6 / §5.2 CHECKS / 映射表 #28）。
    /// 由 CheckRegistry 按 type 字符串分派；当前仅 "breakthrough"（由 S10 组合时注册）。
    /// </summary>
    public interface ICheckRunner
    {
        ActionResult Run(GameState state, ContentDatabase content, IRng rng);
    }

    /// <summary>
    /// 筑基突破判定执行器（= JS CHECKS.breakthrough = () => attemptBreakthrough()）。
    /// 包装 CultivationSystem.AttemptBreakthrough，经注册表分派（D5）。
    /// </summary>
    public sealed class BreakthroughCheckRunner : ICheckRunner
    {
        private readonly CultivationSystem _cultivation;
        public BreakthroughCheckRunner(CultivationSystem cultivation) { _cultivation = cultivation; }
        public ActionResult Run(GameState state, ContentDatabase content, IRng rng)
        {
            return _cultivation.AttemptBreakthrough(state, content, rng);
        }
    }

    /// <summary>
    /// 判定注册表（按 type 字符串注册）。目前仅 "breakthrough"。
    /// 用注册表替代 switch；本类不做任何判定计算。
    /// </summary>
    public sealed class CheckRegistry
    {
        /// <summary>当前唯一已注册的判定类型。</summary>
        public const string BreakthroughType = "breakthrough";

        private readonly Dictionary<string, ICheckRunner> _map = new Dictionary<string, ICheckRunner>();

        public void Register(string type, ICheckRunner runner)
        {
            if (string.IsNullOrEmpty(type)) throw new ArgumentException("判定 type 不能为空", nameof(type));
            if (runner == null) throw new ArgumentNullException(nameof(runner));
            _map[type] = runner;
        }

        public bool TryResolve(string type, out ICheckRunner runner)
        {
            return _map.TryGetValue(type, out runner);
        }

        public ICheckRunner Resolve(string type)
        {
            ICheckRunner runner;
            if (!_map.TryGetValue(type, out runner))
                throw new KeyNotFoundException("未注册的 check 类型：" + type);
            return runner;
        }

        public int Count { get { return _map.Count; } }
    }
}
