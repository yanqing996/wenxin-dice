using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Events
{
    /// <summary>
    /// 上下文提供者注册表（迁移规格 §2.2 EventData / §8.11 / §4.6 D5）：id → IContextProvider。
    /// 用注册表承载 JS 中可为函数的 ctxFn；本类不做任何情境计算。
    /// 设计参照 EffectApplierRegistry：用注册表替代 switch 硬编码。
    /// 约定：Resolve 未命中时返回 null（容错回退到静态 opt.Ctx，与 JS 中 ctxFn 缺省即用 opt.ctx 同义）。
    /// </summary>
    public sealed class ContextProviderRegistry
    {
        private readonly Dictionary<string, IContextProvider> _map = new Dictionary<string, IContextProvider>();

        /// <summary>注册一个上下文提供者；id 即数据层 CtxProviderId（如 "fn:e2_a.ctxFn"）。</summary>
        public void Register(string id, IContextProvider provider)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentNullException(nameof(id));
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            _map[id] = provider;
        }

        /// <summary>按 id 解析上下文提供者；未注册返回 null（调用方自行回退静态 ctx）。</summary>
        public IContextProvider Resolve(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            IContextProvider provider;
            return _map.TryGetValue(id, out provider) ? provider : null;
        }

        public int Count { get { return _map.Count; } }
    }

    /// <summary>
    /// e2_a（淬骨草·送给他）的动态情境提供者（对应冻结件 L2405 ctxFn）。
    /// 读取运行时 S.player.flags.helped_sun7 决定 relation 取值；其余维度为常量。
    /// 输出 key 顺序与 JS 对象字面量一致：cost → relation → irreversible。
    /// </summary>
    public sealed class E2ACtxProvider : IContextProvider
    {
        public IReadOnlyDictionary<string, string> Provide(GameState state, ContentDatabase content)
        {
            // = S.player.flags.helped_sun7 ? "恩人" : "熟人"
            bool helped = false;
            FlagValue v;
            if (state != null && state.Player != null && state.Player.Flags != null
                && state.Player.Flags.TryGetValue("helped_sun7", out v) && v != null && v.IsBool)
            {
                helped = v.AsBool();
            }
            var dict = new Dictionary<string, string>(3);
            dict["cost"] = "高";
            dict["relation"] = helped ? "恩人" : "熟人";
            dict["irreversible"] = "可逆";
            return dict;
        }
    }
}
