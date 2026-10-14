using System;
using System.Collections.Generic;
using WenxinMirror.Core;

namespace WenxinMirror.Events
{
    /// <summary>
    /// 效果分派注册表（迁移规格 §4.6 / D5）：kind → IEffectApplier。
    /// 用注册表替代 switch 硬编码；本类不做任何效果计算。
    /// </summary>
    public sealed class EffectApplierRegistry
    {
        private readonly Dictionary<EffectKind, IEffectApplier> _map = new Dictionary<EffectKind, IEffectApplier>();

        public void Register(IEffectApplier applier)
        {
            if (applier == null) throw new ArgumentNullException(nameof(applier));
            _map[applier.Kind] = applier;
        }

        public bool TryResolve(EffectKind kind, out IEffectApplier applier)
        {
            return _map.TryGetValue(kind, out applier);
        }

        public IEffectApplier Resolve(EffectKind kind)
        {
            IEffectApplier applier;
            if (!_map.TryGetValue(kind, out applier))
                throw new KeyNotFoundException("未注册的 effect.kind：" + kind);
            return applier;
        }

        public int Count { get { return _map.Count; } }
    }
}
