using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Events
{
    /// <summary>
    /// 效果应用上下文（迁移规格 §4.6：② 全量预检的影子账本 env）。
    /// Dry = 预检模式：只改影子账本（Resources/Items/RealmId/CultLevel），不触碰真实状态。
    /// 真实模式下 Resources/Items 即 State.Player 的容器引用。
    ///
    /// S10 扩展字段（C# 工程内管线，非冻结件字段）：
    ///   · Ctx —— 已解析的情境条目（= JS opt.ctxFn ? opt.ctxFn() : opt.ctx），evidence 用之。
    ///   · Weak —— = JS S.phase === "quiz"，evidence 走问卷弱权重分支。
    ///   · LogSink —— evidence 产出的 LOG 行由 applier 写入此接收（由 EventSystem 指向 GameRoot.Log）。
    /// </summary>
    public sealed class EffectApplyContext
    {
        public GameState State;
        public PrototypeConfig Config;
        public ContentDatabase Content;
        public IRng Rng;
        public bool Dry;
        public Dictionary<string, int> Resources;
        public Dictionary<string, int> Items;
        public string RealmId;
        public int? CultLevel;
        public string Label;
        public ActionResult Result;

        // S10 扩展（管线字段，非冻结件状态）：
        /// <summary>已解析情境条目（= JS opt.ctxFn ? opt.ctxFn() : (opt.ctx||{})）。</summary>
        public IReadOnlyList<CtxEntry> Ctx;
        /// <summary>= JS S.phase === "quiz"；evidence 走问卷弱权重分支。</summary>
        public bool Weak;
        /// <summary>evidence 产出的 LOG 行写入此接收（EventSystem 指向 GameRoot.Log）。</summary>
        public List<string> LogSink;
    }

    /// <summary>
    /// 效果应用器（迁移规格 §4.6 / D5）。
    /// kind → IEffectApplier 走注册表分派，禁止在 EventSystem 内 switch 硬编码。
    /// 新增一种 effect.kind = 加一条实现，不改 EventSystem（§5.3 落点 1）。
    /// </summary>
    public interface IEffectApplier
    {
        /// <summary>对应的效果种类。</summary>
        EffectKind Kind { get; }

        /// <summary>应用一个效果；返回 null 表示成功，非 null 表示受阻原因（预检即拦下）。</summary>
        string Apply(EffectDef eff, EffectApplyContext ctx);
    }

    /// <summary>
    /// Result.Effects 累加辅助（= JS res.effects[k] = (res.effects[k]||0) + delta）。
    /// 累加值统一以 Double 承载（JS 数值无 int/double 之分；ToJsString 对整数同形）。
    /// </summary>
    internal static class EffectAccumulator
    {
        /// <summary>累加 double 到 Result.Effects[key]（= JS res.effects[k]=(res.effects[k]||0)+delta）。</summary>
        public static void AddDouble(ActionResult res, string key, double delta)
        {
            double cur = 0;
            FlagValue old;
            if (res != null && res.Effects != null && res.Effects.TryGetValue(key, out old) && old != null)
            {
                if (old.IsDouble) cur = old.AsDouble();
                else if (old.IsInt) cur = old.AsInt();
            }
            if (res != null && res.Effects != null) res.Effects[key] = new FlagValue(cur + delta);
        }

        /// <summary>覆写 Result.Effects[key] 为指定 FlagValue（= JS res.effects[k]=value）。</summary>
        public static void Set(ActionResult res, string key, FlagValue value)
        {
            if (res != null && res.Effects != null) res.Effects[key] = value;
        }
    }
}
