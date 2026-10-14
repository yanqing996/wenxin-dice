using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.Events
{
    // ══════════════════════════════════════════════════════════════════════
    // 8 个 IEffectApplier（迁移规格 §4.6 / D5），逐行对齐冻结件 applyEventEffect
    // （L1731-1806）。每个 applier 只负责一种 kind；新增 kind 只加一条实现。
    // 约定：返回 null = 可执行；非 null = 受阻原因（预检即拦下，整条原子 blocked）。
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// evidence（= applyEventEffect 的 evidence 分支）：dry 跳过；否则 applyEvidence 并累加 res.effects[axis]。
    /// 调用 PersonalitySystem.ApplyEvidence 返回 LOG 行，写入 ctx.LogSink（= JS applyEvidence 内 LOG.push）。
    /// </summary>
    public sealed class EvidenceApplier : IEffectApplier
    {
        private readonly PersonalitySystem _personality;
        public EvidenceApplier(PersonalitySystem personality) { _personality = personality; }
        public EffectKind Kind { get { return EffectKind.Evidence; } }

        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            if (ctx.Dry) return null;
            var evidence = new EvidenceDef(eff.Axis, eff.Dir, eff.W);
            string line = _personality.ApplyEvidence(ctx.State, evidence, ctx.Ctx, ctx.Label, ctx.Weak, ctx.Config);
            if (ctx.LogSink != null && line != null) ctx.LogSink.Add(line);
            // res.effects[axis] = r1((res.effects[axis]||0) + dir*w)
            EffectAccumulator.AddDouble(ctx.Result, eff.Axis.ToJs(), JsNum.R1((GetCur(ctx.Result, eff.Axis.ToJs()) + eff.Dir * eff.W)));
            return null;
        }

        private static double GetCur(ActionResult res, string key)
        {
            FlagValue old;
            if (res != null && res.Effects != null && res.Effects.TryGetValue(key, out old) && old != null)
            {
                if (old.IsDouble) return old.AsDouble();
                if (old.IsInt) return old.AsInt();
            }
            return 0;
        }
    }

    /// <summary>flag（= flag 分支）：dry 跳过；否则写 S.player.flags[key]=value 与 res.effects[key]=value。</summary>
    public sealed class FlagApplier : IEffectApplier
    {
        public EffectKind Kind { get { return EffectKind.Flag; } }
        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            if (ctx.Dry) return null;
            ctx.State.Player.Flags[eff.Key] = eff.Value;
            EffectAccumulator.Set(ctx.Result, eff.Key, eff.Value);
            return null;
        }
    }

    /// <summary>mood（= mood 分支）：dry 跳过；否则 S.player.mood=clamp(r1(mood+delta),0,100)，res.effects.mood=r1((cur||0)+delta)。</summary>
    public sealed class MoodApplier : IEffectApplier
    {
        public EffectKind Kind { get { return EffectKind.Mood; } }
        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            if (ctx.Dry) return null;
            ctx.State.Player.Mood = JsNum.Clamp(JsNum.R1(ctx.State.Player.Mood + eff.Delta), 0, 100);
            double cur = GetCur(ctx.Result, "mood");
            EffectAccumulator.Set(ctx.Result, "mood", new FlagValue(JsNum.R1(cur + eff.Delta)));
            return null;
        }

        private static double GetCur(ActionResult res, string key)
        {
            FlagValue old;
            if (res != null && res.Effects != null && res.Effects.TryGetValue(key, out old) && old != null)
            {
                if (old.IsDouble) return old.AsDouble();
                if (old.IsInt) return old.AsInt();
            }
            return 0;
        }
    }

    /// <summary>resource（= resource 分支）：next&lt;0 返回不足原因；否则写 env.resources[key]，非 dry 还写 res.effects[key]。</summary>
    public sealed class ResourceApplier : IEffectApplier
    {
        public EffectKind Kind { get { return EffectKind.Resource; } }
        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            int cur = 0;
            if (ctx.Resources != null && ctx.Resources.ContainsKey(eff.Key)) cur = ctx.Resources[eff.Key];
            int next = cur + (int)eff.Delta;
            if (next < 0) return ctx.Content.ResourceName(eff.Key) + "不足（需 " + (-eff.Delta) + "，现有 " + cur + "）";
            ctx.Resources[eff.Key] = next;
            if (!ctx.Dry) EffectAccumulator.AddDouble(ctx.Result, eff.Key, eff.Delta);
            return null;
        }
    }

    /// <summary>item（= item 分支）：同 resource，用 env.items[id]。</summary>
    public sealed class ItemApplier : IEffectApplier
    {
        public EffectKind Kind { get { return EffectKind.Item; } }
        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            int cur = 0;
            if (ctx.Items != null && ctx.Items.ContainsKey(eff.Id)) cur = ctx.Items[eff.Id];
            int next = cur + (int)eff.Delta;
            if (next < 0) return ctx.Content.ItemName(eff.Id) + "不足（需 " + (-eff.Delta) + "，现有 " + cur + "）";
            ctx.Items[eff.Id] = next;
            if (!ctx.Dry) EffectAccumulator.AddDouble(ctx.Result, eff.Id, eff.Delta);
            return null;
        }
    }

    /// <summary>location（= location 分支）：未登记返回"未知地点"；dry 跳过；否则写 S.player.location 与 res.effects.location。</summary>
    public sealed class LocationApplier : IEffectApplier
    {
        public EffectKind Kind { get { return EffectKind.Location; } }
        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            if (ctx.Content.LocationById(eff.Id) == null) return "未知地点：" + eff.Id;
            if (ctx.Dry) return null;
            ctx.State.Player.Location = eff.Id;
            EffectAccumulator.Set(ctx.Result, "location", new FlagValue(eff.Id));
            return null;
        }
    }

    /// <summary>
    /// cultivation（= cultivation 分支）：封顶策略 = 阻止增长；预检拦下。
    /// dry 只更新 env.cultLevel；非 dry 写 player.cultivation.level/realm 与 res.effects.cultivation。
    /// </summary>
    public sealed class CultivationApplier : IEffectApplier
    {
        private readonly CultivationSystem _cultivation;
        public CultivationApplier(CultivationSystem cultivation) { _cultivation = cultivation; }
        public EffectKind Kind { get { return EffectKind.Cultivation; } }

        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            // curRealmId / curLevel：dry 走影子账本，非 dry 走真实状态（null level 按 0 参与比较/算术，= JS 隐式转换）
            string curRealmId = ctx.Dry ? ctx.RealmId : ctx.State.Player.Cultivation.RealmId;
            int curLevel = ctx.Dry
                ? (ctx.CultLevel ?? 0)
                : (ctx.State.Player.Cultivation.Level ?? 0);
            RealmDefinition rm = ctx.Content.RealmById(curRealmId);
            if (rm == null || rm.MaxLevel == null)
                return "已是" + (rm != null ? rm.Name : "未知") + "境界，层级修为增长未开放";
            if (eff.Delta > 0 && curLevel >= rm.MaxLevel.Value)
            {
                int idx = rm.MaxLevel.Value - 1;
                string num = (idx >= 0 && idx < CultivationSystem.CultNumCn.Length)
                    ? CultivationSystem.CultNumCn[idx] : rm.MaxLevel.Value.ToString();
                return "修为已至" + rm.Name + num + "层圆满，需先" + rm.BreakName + "突破，无法继续增长";
            }
            int next = curLevel + (int)eff.Delta;
            if (next > rm.MaxLevel.Value) next = rm.MaxLevel.Value;   // Math.min(next, maxLevel)
            if (ctx.Dry) { ctx.CultLevel = next; return null; }
            int gained = next - curLevel;
            ctx.State.Player.Cultivation.Level = next;
            ctx.State.Player.Cultivation.Realm = _cultivation.CultDisplay(ctx.State.Player.Cultivation, ctx.Content);
            EffectAccumulator.AddDouble(ctx.Result, "cultivation", gained);
            return null;
        }
    }

    /// <summary>
    /// realm（= realm 分支）：只允许跳到当前境界 REALMS.next；否则 blocked。
    /// dry 只更新 env.realmId/cultLevel；非 dry 写 player.cultivation 与 res.effects.realm。
    /// </summary>
    public sealed class RealmApplier : IEffectApplier
    {
        private readonly CultivationSystem _cultivation;
        public RealmApplier(CultivationSystem cultivation) { _cultivation = cultivation; }
        public EffectKind Kind { get { return EffectKind.Realm; } }

        public string Apply(EffectDef eff, EffectApplyContext ctx)
        {
            string curRealmId = ctx.Dry ? ctx.RealmId : ctx.State.Player.Cultivation.RealmId;
            RealmDefinition from = ctx.Content.RealmById(curRealmId);
            RealmDefinition to = ctx.Content.RealmById(eff.Id);
            if (to == null || from == null || from.Next != eff.Id)
                return "当前境界" + (from != null ? from.Name : "未知") + "无法突破至" + (to != null ? to.Name : eff.Id);
            if (ctx.Dry)
            {
                ctx.RealmId = eff.Id;
                ctx.CultLevel = to.MaxLevel != null ? 1 : (int?)null;
                return null;
            }
            ctx.State.Player.Cultivation.RealmId = eff.Id;
            ctx.State.Player.Cultivation.Level = to.MaxLevel != null ? 1 : (int?)null;
            ctx.State.Player.Cultivation.Realm = _cultivation.CultDisplay(ctx.State.Player.Cultivation, ctx.Content);
            EffectAccumulator.Set(ctx.Result, "realm", new FlagValue(eff.Id));
            return null;
        }
    }
}
