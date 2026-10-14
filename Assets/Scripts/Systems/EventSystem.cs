using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.Events;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// EventSystem（迁移规格 §4.6，对应 JS runEventOption / resolveCheck / applyEventEffect / writeEventMemory / activeSeq / choose / render / renderBreakthrough）。
    /// 职责：事件执行唯一入口：条件 → 全量预检 → 判定 → 应用 → 记忆；生成统一 ActionResult。
    /// 输入：GameState、EventDefinition、EventOption、PrototypeConfig、ContentDatabase、IRng。
    /// 输出：ActionResult。
    /// 可改状态：Player.*（effects 覆盖范围）、World.Memory（经 MemorySystem）、Relationships（经 RelationshipSystem）。
    /// 禁改状态：不得绕过预检写入状态；不得在 Blocked 时留下任何副作用；
    ///           不得直接写 RelationshipState 的 trust/debt/grievance/familiarity，只能写记忆。
    /// 依赖：EffectApplierRegistry、CheckRegistry、MemorySystem、RelationshipSystem、NpcReactionSystem、CultivationSystem、DiceSystem。
    /// 约束（铁律⑤⑥）：执行顺序固定 ①condition → ②全量预检（影子账本）→ ③判定 → ④应用 → ⑤记忆；
    ///                  effects 恒生效，effectsOnSuccess/Fail 二选一；Failed 不阻断 effects 与共有记忆。
    /// </summary>
    public sealed class EventSystem
    {
        private readonly EffectApplierRegistry _effectAppliers;
        private readonly CheckRegistry _checks;
        private readonly MemorySystem _memory;
        private readonly RelationshipSystem _relationship;
        private readonly NpcReactionSystem _npcReaction;
        private readonly CultivationSystem _cultivation;
        private readonly DiceSystem _dice;
        private readonly ContextProviderRegistry _ctxProviders;
        private readonly List<string> _log;

        /// <summary>AXES 遍历序（= JS AXES = ["慈悲","谨慎","世故"]，对应枚举声明序）。</summary>
        private static readonly PersonalityAxis[] AllAxes = {
            PersonalityAxis.Compassion, PersonalityAxis.Caution, PersonalityAxis.Worldliness
        };

        /// <summary>注册表 + 系统注入（D5：effect 分派与命名判定均走注册表，不在本类 switch）。</summary>
        public EventSystem(
            EffectApplierRegistry effectAppliers,
            CheckRegistry checks,
            MemorySystem memory,
            RelationshipSystem relationship,
            NpcReactionSystem npcReaction,
            CultivationSystem cultivation,
            DiceSystem dice,
            ContextProviderRegistry ctxProviders,
            List<string> log)
        {
            _effectAppliers = effectAppliers;
            _checks = checks;
            _memory = memory;
            _relationship = relationship;
            _npcReaction = npcReaction;
            _cultivation = cultivation;
            _dice = dice;
            _ctxProviders = ctxProviders;
            _log = log;
        }

        // ═══════════════════════════════════════════════════════════════════
        // ActiveSeq（= JS activeSeq，冻结件 L2547-2550）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 当前生效的事件序列（= JS activeSeq）：phase=="quiz" → QUIZ，否则 EVENTS；
        /// condition 为 false 的事件不进入本轮流程。
        /// JS: seq.filter(e => !e.condition || e.condition())。
        /// C#: ConditionStatic null（无条件）或 true → 通过；false → 排除。
        /// </summary>
        public IReadOnlyList<EventDefinition> ActiveSeq(GameState state, ContentDatabase content)
        {
            IReadOnlyList<EventDefinition> seq = state.Phase == "quiz" ? content.Quiz : content.Events;
            var result = new List<EventDefinition>(seq.Count);
            for (int i = 0; i < seq.Count; i++)
            {
                EventDefinition e = seq[i];
                if (!e.ConditionStatic.HasValue || e.ConditionStatic.Value)
                {
                    result.Add(e);
                }
            }
            return result;
        }

        // ═══════════════════════════════════════════════════════════════════
        // ResolveCheck（= JS resolveCheck，冻结件 L1669-1678）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 解析选项判定：null / 继承事件级（Inherit）/ 命名复合（Type）/ 合并 dice 形态。
        /// JS resolveCheck 三形态：
        ///   ① o === true → ev.check ? {...ev.check} : null（Inherit）
        ///   ② o.type → { kind: o.type }（命名复合判定）
        ///   ③ else → Object.assign({}, ev.check||{}, o)（合并，opt 覆盖 ev）
        /// </summary>
        public CheckDef ResolveCheck(EventDefinition ev, EventOption opt)
        {
            CheckDef o = opt.Check;
            if (o == null) return null;

            // ① 继承事件级（check === true）
            if (o.Inherit)
            {
                return ev.Check != null ? CloneCheck(ev.Check) : null;
            }

            // ② 命名复合判定（o.type）
            if (!string.IsNullOrEmpty(o.Type))
            {
                return new CheckDef { Type = o.Type };
            }

            // ③ 合并：Object.assign({}, ev.check || {}, o) —— opt 覆盖 ev 的非 null 字段
            CheckDef merged = ev.Check != null ? CloneCheck(ev.Check) : new CheckDef();
            if (o.Dice != null) merged.Dice = o.Dice;
            if (o.Dc.HasValue) merged.Dc = o.Dc;
            if (o.Ability != null) merged.Ability = o.Ability;
            if (o.Label != null) merged.Label = o.Label;
            if (o.Success != null) merged.Success = o.Success;
            if (o.Fail != null) merged.Fail = o.Fail;
            if(o.AbilityCheck.HasValue)merged.AbilityCheck=o.AbilityCheck;
            if(o.Advantage.HasValue)merged.Advantage=o.Advantage;
            if(o.Disadvantage.HasValue)merged.Disadvantage=o.Disadvantage;
            if(o.Modifier.HasValue)merged.Modifier=o.Modifier;
            if(o.Preparation!=null)merged.Preparation=o.Preparation;
            if(o.Comparison!=null)merged.Comparison=o.Comparison;
            if(o.AssistLabel!=null)merged.AssistLabel=o.AssistLabel;
            merged.Inherit = false;
            return merged;
        }

        private static CheckDef CloneCheck(CheckDef src)
        {
            return new CheckDef
            {
                Inherit = src.Inherit,
                Type = src.Type,
                Dice = src.Dice,
                Dc = src.Dc,
                Ability = src.Ability,
                Label = src.Label,
                Success = src.Success,
                Fail = src.Fail,
                AbilityCheck=src.AbilityCheck,Advantage=src.Advantage,Disadvantage=src.Disadvantage,
                Modifier=src.Modifier,Preparation=src.Preparation,Comparison=src.Comparison,AssistLabel=src.AssistLabel
            };
        }

        // ═══════════════════════════════════════════════════════════════════
        // WriteEventMemory（= JS writeEventMemory，冻结件 L1702-1721）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 写事件记忆（= JS writeEventMemory）：玩家 + 目标 NPC 共有；关系由 Memory 派生。
        /// targetId = ev.npc（spec.target 当前数据模型未承载，冻结件数据恒用 ev.npc）。
        /// selfEff = spec.playerRelationEffect || (spec.relationEffect.familiarity ? { familiarity } : null)。
        /// </summary>
        public string WriteEventMemory(GameState state, EventDefinition ev, MemorySpec spec, PrototypeConfig config)
        {
            string targetId = ev.Npc;
            List<string> involved = targetId != null
                ? new List<string> { "player", targetId }
                : new List<string> { "player" };

            // 玩家视角的关系语义：数据显式声明优先；否则只继承对称的 familiarity
            RelationEffect selfEff = null;
            if (spec.PlayerRelationEffect != null)
            {
                selfEff = spec.PlayerRelationEffect;
            }
            else if (spec.RelationEffect != null && spec.RelationEffect.Familiarity.HasValue)
            {
                selfEff = new RelationEffect { Familiarity = spec.RelationEffect.Familiarity };
            }

            EventMemory mem = _memory.AddEventMemory(state,
                spec.Text,
                spec.Importance ?? 1,
                involved,
                spec.Type ?? "npc_player",
                spec.RelationEffect,
                null,   // knownBy null → 默认为 involved 副本
                selfEff);

            // 玩家侧记忆引用（不重复）
            if (!state.Player.Memory.EventMemoryIds.Contains(mem.Id))
            {
                state.Player.Memory.EventMemoryIds.Add(mem.Id);
            }

            // 目标 NPC 侧
            NpcState n = null;
            if (targetId != null) state.Npcs.TryGetValue(targetId, out n);
            if (n != null)
            {
                n.Memory.EventMemoryIds.Add(mem.Id);
                _relationship.Derive(n, "player", "relationEffect", state, config);                    // NPC 侧：对方如何看待玩家
                _relationship.Derive(state.Player, targetId, "playerRelationEffect", state, config);  // 玩家侧：玩家如何看待对方
            }
            return mem.Id;
        }

        // ═══════════════════════════════════════════════════════════════════
        // ApplyEventEffect（= JS applyEventEffect 的分派入口，冻结件 L1731）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>应用单个效果（= JS applyEventEffect 分派），经 IEffectApplier 注册表分派；返回 null=成功，非 null=受阻原因。</summary>
        public string ApplyEventEffect(EffectDef eff, EffectApplyContext ctx)
        {
            return _effectAppliers.Resolve(eff.Kind).Apply(eff, ctx);
        }

        // ═══════════════════════════════════════════════════════════════════
        // RunEventOption（= JS runEventOption，冻结件 L1830-1886）
        // 五步流水线：①condition → ②全量预检(影子账本) → ③判定 → ④应用 → ⑤记忆
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>执行一个事件选项（= JS runEventOption）。</summary>
        public ActionResult RunEventOption(GameState state, EventDefinition ev, EventOption opt, PrototypeConfig config, ContentDatabase content, IRng rng, bool storyAssist=false)
        {
            bool weak = state.Phase == "quiz";

            // = makeActionResult("event", ev.id, null, "player")
            var res = new ActionResult
            {
                Source = "event",
                ActorId = "player",
                Type = ev.Id,
                OptionId = opt.Id,
                Status = ResultStatus.Succeeded,
                Reason = null,
                Check = null,
                Tier = null,
                Score = null,
                Effects = new Dictionary<string, FlagValue>(),
                MemoryIds = new List<string>(),
                At = state.World.Time   // GameTime 是 readonly struct，值拷贝（= Object.assign({}, S.world.time)）
            };

            // ① 前置条件不满足 → blocked：效果完全不发生，流程不推进
            // JS: typeof opt.condition === "function" && !opt.condition()
            // C#: ConditionStatic false → blocked（数据层 condition 为函数的暂走 ConditionStatic，S10 数据全部静态）
            if (opt.ConditionStatic.HasValue && !opt.ConditionStatic.Value)
            {
                res.Status = ResultStatus.Blocked;
                res.Reason = "选项前置条件不满足";
                return res;
            }

            var effects = opt.Effects ?? new List<EffectDef>();
            var effectsOK = opt.EffectsOnSuccess ?? new List<EffectDef>();
            var effectsFail = opt.EffectsOnFail ?? new List<EffectDef>();
            // JS: ctx = weak ? {} : (opt.ctxFn ? opt.ctxFn() : (opt.ctx || {}))
            // C#: weak → 空 list（quiz 路径不取 ctx）；
            //     否则若 CtxProviderId 命中注册表 → 调 Provide 取「维度→标签」并转 CtxEntry；
            //     否则回退静态 opt.Ctx（数据层无 ctxFn 时）。
            List<CtxEntry> ctx;
            if (weak)
            {
                ctx = new List<CtxEntry>();
            }
            else if (!string.IsNullOrEmpty(opt.CtxProviderId) && _ctxProviders != null)
            {
                IReadOnlyDictionary<string, string> dict = _ctxProviders.Resolve(opt.CtxProviderId)?.Provide(state, content);
                if (dict != null)
                {
                    ctx = new List<CtxEntry>(dict.Count);
                    foreach (var kv in dict) ctx.Add(new CtxEntry { Dimension = kv.Key, Label = kv.Value });
                }
                else
                {
                    ctx = opt.Ctx ?? new List<CtxEntry>();
                }
            }
            else
            {
                ctx = opt.Ctx ?? new List<CtxEntry>();
            }
            string label = Truncate(opt.Text, 8);   // = opt.text.slice(0, 8)

            // ② 效果可行性预检（影子账本）：任一不可行 → 整条 blocked（原子）
            EffectApplyContext dryEnv = MkEnv(state, config, content, rng, dry: true, res, ctx, weak, label);
            CheckDef ck = ResolveCheck(ev, opt);
            if(storyAssist)
            {
                if(ck==null || !StoryDiceRules.CanAssist(state.Player,ck))
                {res.Status=ResultStatus.Blocked;res.Reason="灵石不足，或此判定不支持这项准备";return res;}
                dryEnv.Resources["spiritStone"]-=1;
            }
            // JS: for (const eff of [...effects, ...effectsOK, ...effectsFail])
            for (int i = 0; i < effects.Count; i++)
            {
                if (PrecheckOne(effects[i], dryEnv, res)) return res;
            }
            for (int i = 0; i < effectsOK.Count; i++)
            {
                if (PrecheckOne(effectsOK[i], dryEnv, res)) return res;
            }
            for (int i = 0; i < effectsFail.Count; i++)
            {
                if (PrecheckOne(effectsFail[i], dryEnv, res)) return res;
            }

            // ③ 判定（failed 不阻断共有效果：v0.4「选择失败 ≠ 行为不存在」）
            if(ck!=null && ck.AbilityCheck==true && (ck.Dice!="d20" ||
                (ck.Ability!=null && ck.Ability!="genGu" && ck.Ability!="shenShi" && ck.Ability!="wuXing")))
            {
                res.Status=ResultStatus.Blocked;res.Reason="未支持的普通能力检定配置";return res;
            }
            if (ck != null && !string.IsNullOrEmpty(ck.Type))
            {
                // 命名复合判定：CHECKS[ck.kind]() → 注册表分派（D5）
                ICheckRunner runner = _checks.Resolve(ck.Type);
                ActionResult br = runner.Run(state, content, rng);
                res.Check = br.Check;
                res.Status = br.Status;
                res.Reason = br.Reason;
                res.Tier = br.Tier ?? null;
                if (br.Score.HasValue) res.Score = br.Score;
                if (res.Status == ResultStatus.Blocked)
                {
                    res.Effects.Clear();
                    return res;
                }
            }
            else if (ck != null && ck.Dice != null)
            {
                // dice≥dc 形态：= rollCheck(ck.dice)
                DiceSystem.D20Roll abilityRoll=null;
                int modifier=StoryDiceRules.Modifier(state.Player,ck);
                int d;
                if(ck.Dice=="d20")
                {
                    bool advantage=ck.Advantage==true||storyAssist, disadvantage=ck.Disadvantage==true;
                    abilityRoll=DiceSystem.RollD20(rng,StoryDiceRules.Low(ck)?disadvantage:advantage,StoryDiceRules.Low(ck)?advantage:disadvantage);
                    abilityRoll.Mode=advantage==disadvantage?"普通":advantage?"优势 · "+(StoryDiceRules.Low(ck)?"取低":"取高"):"劣势 · "+(StoryDiceRules.Low(ck)?"取高":"取低");
                    d=abilityRoll.Selected+modifier;
                }
                else d = _dice.RollCheck(rng, ck.Dice)+modifier;
                double dc = ck.Dc ?? 0;
                bool ok = StoryDiceRules.Low(ck)?d<=dc:d>=dc;
                res.Check = new CheckResult
                {
                    Dice = ck.Dice,
                    Roll = d,
                    Dc = ck.Dc,
                    Ability = ck.Ability,   // = ck.ability || null
                    Label = ck.Label ?? "",  // = ck.label || ""
                    Ok = ok, Comparison=ck.Comparison
                };
                res.Status = ok ? ResultStatus.Succeeded : ResultStatus.Failed;
                if(abilityRoll!=null)
                {
                    res.Check.Roll=abilityRoll.Selected;res.Check.DiceFaces=abilityRoll.Faces;
                    res.Check.RollMode=abilityRoll.Mode;res.Check.Modifier=modifier;res.Check.Total=d;
                    res.Check.Preparation=ck.Preparation+(storyAssist?" · "+ck.AssistLabel+"（灵石 −1）":"");
                }
                if(storyAssist){state.Player.Resources["spiritStone"]-=1;EffectAccumulator.AddDouble(res,"spiritStone",-1);}
                if (!ok) res.Reason = (ck.Label ?? "判定") + "未通过（" + d + (StoryDiceRules.Low(ck)?" > ":" < ") + dc + "）";
            }

            // ④ 声明式效果：共有效果恒生效；分支效果按判定结果二选一（按数组顺序执行）
            EffectApplyContext realEnv = MkEnv(state, config, content, rng, dry: false, res, ctx, weak, label);
            for (int i = 0; i < effects.Count; i++)
            {
                ApplyEventEffect(effects[i], realEnv);
            }
            var branch = res.Status == ResultStatus.Succeeded ? effectsOK : effectsFail;
            for (int i = 0; i < branch.Count; i++)
            {
                ApplyEventEffect(branch[i], realEnv);
            }

            // ⑤ 共有记忆（玩家 + 目标 NPC）—— 关系只能由记忆派生
            if (opt.Memory != null)
            {
                string memId = WriteEventMemory(state, ev, opt.Memory, config);
                res.MemoryIds.Add(memId);
            }

            return res;
        }

        /// <summary>预检单个效果；若受阻则设置 blocked 状态并返回 true。</summary>
        private bool PrecheckOne(EffectDef eff, EffectApplyContext ctx, ActionResult res)
        {
            string reason = ApplyEventEffect(eff, ctx);
            if (reason != null)
            {
                res.Status = ResultStatus.Blocked;
                res.Reason = reason;
                res.Effects.Clear();   // = res.effects = {}
                return true;
            }
            return false;
        }

        /// <summary>
        /// 构建 EffectApplyContext（= JS mkDryEnv / mkRealEnv）。
        /// dry=true → 影子账本（Resources/Items 为副本，CultLevel/RealmId 独立）；
        /// dry=false → 真实模式（Resources/Items 即 State.Player 的容器引用）。
        /// </summary>
        private EffectApplyContext MkEnv(GameState state, PrototypeConfig config, ContentDatabase content, IRng rng,
            bool dry, ActionResult res, IReadOnlyList<CtxEntry> ctx, bool weak, string label)
        {
            return new EffectApplyContext
            {
                State = state,
                Config = config,
                Content = content,
                Rng = rng,
                Dry = dry,
                Resources = dry
                    ? new Dictionary<string, int>(state.Player.Resources)
                    : state.Player.Resources,
                Items = dry
                    ? new Dictionary<string, int>(state.Player.Items)
                    : state.Player.Items,
                CultLevel = state.Player.Cultivation.Level,   // = level == null ? null : level
                RealmId = state.Player.Cultivation.RealmId,
                Label = label,
                Result = res,
                Ctx = ctx,
                Weak = weak,
                LogSink = _log
            };
        }

        // ═══════════════════════════════════════════════════════════════════
        // RefreshCurrentReaction（= JS refreshCurrentNpcReaction，冻结件 L945-953）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 刷新当前事件的 NPC 反应缓存（= JS refreshCurrentNpcReaction）。
        /// activeSeq()[S.step] 有 npc 时算出反应（掷 d20，仅影响 tone），否则置 null。
        /// npcReact 的 d20 = rollCheck("d20") = rng.RollDie(20)（同一 NextUnit 调用，RNG 序列一致）。
        /// </summary>
        public void RefreshCurrentReaction(GameState state, PrototypeConfig config, ContentDatabase content, IRng rng)
        {
            IReadOnlyList<EventDefinition> list = ActiveSeq(state, content);
            EventDefinition ev = (state.Step >= 0 && state.Step < list.Count) ? list[state.Step] : null;
            if (ev != null && !string.IsNullOrEmpty(ev.Npc))
            {
                NpcState n;
                if (state.Npcs.TryGetValue(ev.Npc, out n) && n != null)
                {
                    int d20 = rng.RollDie(20);   // = rollCheck("d20")
                    state.CurrentNpcReaction = _npcReaction.React(n, state, config, d20);
                    return;
                }
            }
            state.CurrentNpcReaction = null;
        }

        // ═══════════════════════════════════════════════════════════════════
        // Choose（= JS choose，冻结件 L2586-2611）—— 事件执行入口
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 事件执行入口（= JS choose）。数据 → 统一 Result → 推进流程 / 刷新反应 / 阶段切换。
        /// blocked 不推进流程；success/failed 推进 step、心境+1、刷新反应、检查阶段切换。
        /// S11 接线改动：返回统一 ActionResult（= RunEventOption 的产物；JS 端 choose 无返回值，
        /// 此改动仅为正式玩家入口层暴露 Result，不含任何规则变化，由 S10/S12 全量回归作证）。
        /// </summary>
        public ActionResult Choose(GameState state, EventDefinition ev, EventOption opt, PrototypeConfig config, ContentDatabase content, IRng rng, bool storyAssist=false,bool deferBreakthrough=false)
        {
            // S.diceResult = null; S.feedback = null; S.choiceConflict = false; S.choiceHeal = false;
            state.DiceResult = null;
            state.Feedback = null;
            state.ChoiceConflict = false;
            state.ChoiceHeal = false;

            ActionResult res = RunEventOption(state, ev, opt, config, content, rng,storyAssist);

            // = if (res.check) { ... S.diceResult = ... }
            if (res.Check != null)
            {
                CheckResult c = res.Check;
                CheckDef ck = ResolveCheck(ev, opt);
                string okText = c.Ok == true
                    ? "<b>成功</b>。" + (ck != null ? ck.Success ?? "" : "")
                    : "<b>失败</b>。" + (ck != null ? ck.Fail ?? "" : "");
                state.DiceResult = (c.Label ?? "") + "：" + c.Dice + " = " + c.Roll + " vs DC " + c.Dc + " → " + okText;
                if(c.DiceFaces!=null)
                    state.DiceResult=(c.Label??"")+"："+StoryDiceRules.Summary(c)+"。"+okText+" "+(c.Preparation??"");
            }

            // blocked → 受阻旁白 + LOG + 不推进
            if (res.Status == ResultStatus.Blocked)
            {
                state.Feedback = new FeedbackNote
                {
                    Type = "受阻",
                    Text = "「" + opt.Text + "」此刻做不了——" + res.Reason + "。未产生任何效果，你可以另作选择。"
                };
                _log.Add("【事件受阻】" + ev.Title + "｜" + opt.Text + "｜" + res.Reason);
                return res;   // blocked 不推进流程
            }

            _log.Add("【事件结果】" + ev.Title + "｜" + opt.Text + "｜status=" + res.Status.ToJs()
                + "（source=" + res.Source + "）｜effects=" + SerializeEffects(res.Effects));

            // S.step++; S.player.mood = clamp(r1(S.player.mood + 1), 0, 100);
            state.Step++;
            state.Player.Mood = JsNum.Clamp(JsNum.R1(state.Player.Mood + 1), 0, 100);

            // refreshCurrentNpcReaction() —— 进入下一个事件时刷新 NPC 反应缓存
            RefreshCurrentReaction(state, config, content, rng);

            // render() —— 检测阶段切换（quiz→event / event→breakthrough）
            AdvancePhaseIfDone(state, config, content, rng,deferBreakthrough);
            return res;
        }

        // ═══════════════════════════════════════════════════════════════════
        // AdvancePhaseIfDone（= JS render 的阶段切换段，冻结件 L2553-2562）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 阶段切换（= JS render 内 step≥list.length 分支）：
        /// quiz 完 → event 阶段（quizT 快照 + C=max(C,quizCFloor) + refreshCurrentNpcReaction）；
        /// event 完 → renderBreakthrough。
        /// </summary>
        public void AdvancePhaseIfDone(GameState state, PrototypeConfig config, ContentDatabase content, IRng rng,bool deferBreakthrough=false)
        {
            IReadOnlyList<EventDefinition> list = ActiveSeq(state, content);
            if (state.Step < list.Count) return;   // 未完成当前阶段

            if (state.Phase == "quiz")
            {
                // quiz → event
                state.Phase = "event";
                state.Step = 0;
                // AXES.forEach(a => { quizT[a] = T; C = max(C, quizCFloor) })
                for (int i = 0; i < AllAxes.Length; i++)
                {
                    PersonalityAxis a = AllAxes[i];
                    AxisState axis = state.Player.Personality.Axes[a];
                    state.Player.QuizT[a] = axis.T;
                    axis.C = Math.Max(axis.C, config.QuizCFloor);
                }
                _log.Add("—— 问心毕。初始假设（弱权重×" + JsNum.ToJsString(config.QuizW) + "），以下为真实行为观察 ——");
                RefreshCurrentReaction(state, config, content, rng);
                // JS: renderState(); render(); return; —— render 递归（event 阶段刚切，step=0 < EVENTS.length，直接显示）
                AdvancePhaseIfDone(state, config, content, rng,deferBreakthrough);
            }
            else
            {
                // event 完 → renderBreakthrough
                if(!deferBreakthrough)RenderBreakthrough(state, config, content, rng);
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        // RenderBreakthrough（= JS renderBreakthrough，冻结件 L2802-2838）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 突破渲染入口（= JS renderBreakthrough）。
        /// 调用 attemptBreakthrough；非 blocked 时将四层评分快照写入 S.player.breakthrough。
        /// blocked 时无状态变更（仅显示，C# 不渲染 DOM）。
        /// S11 接线改动：返回判定 Result（与 Choose 同理，仅暴露产物，无规则变化）。
        /// </summary>
        public ActionResult RenderBreakthrough(GameState state, PrototypeConfig config, ContentDatabase content, IRng rng)
        {
            ActionResult br = _cultivation.AttemptBreakthrough(state, content, rng);
            if (br.Status == ResultStatus.Blocked) return br;   // = 仅渲染"尚不能突破"，无状态变更

            CheckResult check = br.Check;
            state.Player.Breakthrough = new BreakthroughSnapshot
            {
                D = check.Roll ?? 0,
                CultBonus = check.Components["cultBonus"],
                MoodBonus = check.Components["moodBonus"],
                DiceBonus = check.Components["diceBonus"],
                Score = br.Score ?? 0,
                Gate = (int)check.Components["gate"],
                CultDiff = (int)check.Components["cultDiff"],
                Status = br.Status,
                Tier = br.Tier
            };
            return br;
        }

        // ═══════════════════════════════════════════════════════════════════
        // 辅助：effects JSON 序列化（= JS JSON.stringify(res.effects)）
        // ═══════════════════════════════════════════════════════════════════

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max);
        }

        /// <summary>
        /// 序列化 effects 为 JSON 字符串（= JS JSON.stringify(res.effects)，紧凑、无空格）。
        /// 数值走 JsNum.ToJsString 以匹配 JS Number→String（如 1.0 → "1"）。
        /// </summary>
        private static string SerializeEffects(Dictionary<string, FlagValue> effects)
        {
            if (effects == null || effects.Count == 0) return "{}";
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (KeyValuePair<string, FlagValue> kv in effects)
            {
                if (!first) sb.Append(",");
                first = false;
                sb.Append('"').Append(kv.Key).Append("\":");
                sb.Append(FlagValueToJson(kv.Value));
            }
            sb.Append("}");
            return sb.ToString();
        }

        private static string FlagValueToJson(FlagValue v)
        {
            if (v == null) return "null";
            switch (v.Kind)
            {
                case FlagKind.Bool: return v.AsBool() ? "true" : "false";
                case FlagKind.Int: return v.AsInt().ToString(CultureInfo.InvariantCulture);
                case FlagKind.Double: return JsNum.ToJsString(v.AsDouble());
                case FlagKind.String: return "\"" + v.AsString() + "\"";
                default: return "null";
            }
        }
    }
}
