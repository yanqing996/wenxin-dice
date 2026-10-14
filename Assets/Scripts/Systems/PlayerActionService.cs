using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// PlayerActionService（S11 玩家行动接入，迁移规格 §4.10 玩家入口服务层）。
    /// 职责：把 UI 的玩家操作（查看当前事件/选项、选择、推进时间、突破、筑基之问）接上冻结内核，
    ///       形成「玩家选择 → EventSystem → Check → Effect → ActionResult → Memory/Relationship → Save」的正式入口链。
    /// 本类是纯编排门面（决定层），不承载任何规则计算——全部委托既有冻结系统：
    ///   事件/选择 → EventSystem.Choose（= JS choose）；时间 → WorldTickSystem.AdvanceTime（= JS advanceTime）；
    ///   突破 → EventSystem.RenderBreakthrough（= JS renderBreakthrough 的状态部分）；
    ///   终局 → PersonalitySystem.FinalDemon（= renderEnding 合成段）+ CultivationSystem.ApplyBreakthroughOutcome（= applyBreakthroughOutcome）。
    /// 禁改状态：自身不直接写任何规则状态字段（仅终局编排写 acceptAns 与 LOG 行，= JS renderEnding 编排的组成部分）。
    /// 约束：TryBreakthrough 每局至多调用一次（与 JS render 的触发时序一致，blocked 后不得重试，调用方遵守——重试会重复消耗 RNG）；
    ///       非法 id（事件/选项不存在或不匹配当前事件）返回 null，不产生任何副作用。
    /// </summary>
    public sealed class PlayerActionService
    {
        private readonly EventSystem _events;
        private readonly WorldTickSystem _worldTick;
        private readonly PersonalitySystem _personality;
        private readonly CultivationSystem _cultivation;
        private readonly List<string> _log;

        public PlayerActionService(EventSystem events, WorldTickSystem worldTick,
            PersonalitySystem personality, CultivationSystem cultivation, List<string> log)
        {
            _events = events;
            _worldTick = worldTick;
            _personality = personality;
            _cultivation = cultivation;
            _log = log;
        }

        // ═══════════════════════════════════════════════════════════════════
        // ① 当前事件（= JS render 的 const ev = activeSeq()[S.step]，只读）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 当前待决策事件：ActiveSeq[Step]。阶段已完成（突破/终局）返回 null。
        /// </summary>
        public EventDefinition CurrentEvent(GameState state, ContentDatabase content)
        {
            IReadOnlyList<EventDefinition> list = _events.ActiveSeq(state, content);
            return (state.Step >= 0 && state.Step < list.Count) ? list[state.Step] : null;
        }

        // ═══════════════════════════════════════════════════════════════════
        // ② 当前选项视图（= JS render 的 options 置灰语义，只读）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 当前事件的选项视图：全部选项照常返回（= JS render 显示全部按钮），
        /// Available=false 表示前置条件不满足（= JS 置灰，仍可选择，效果为 blocked）。
        /// </summary>
        public IReadOnlyList<PlayerOptionView> CurrentOptions(GameState state, EventDefinition ev)
        {
            var views = new List<PlayerOptionView>(ev.Options.Count);
            for (int i = 0; i < ev.Options.Count; i++)
            {
                EventOption opt = ev.Options[i];
                bool blocked = opt.ConditionStatic.HasValue && !opt.ConditionStatic.Value;
                views.Add(new PlayerOptionView { Opt = opt, Available = !blocked });
            }
            return views;
        }

        // ═══════════════════════════════════════════════════════════════════
        // ③ 玩家选择（正式入口，按 id）→ EventSystem.Choose（= JS choose）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 玩家选择入口：evId/optId → ContentDatabase 查 EventData → EventSystem.Choose。
        /// 返回统一 ActionResult（三态：Succeeded/Blocked/Failed）；事件 id 不匹配当前事件
        /// 或选项 id 不存在 → null（非法调用，零副作用）。
        /// </summary>
        public ActionResult ChooseOption(GameState state, string evId, string optId,
            PrototypeConfig config, ContentDatabase content, IRng rng, bool storyAssist=false,bool deferBreakthrough=false)
        {
            EventDefinition ev = CurrentEvent(state, content);
            if (ev == null || ev.Id != evId) return null;

            EventOption opt = null;
            for (int i = 0; i < ev.Options.Count; i++)
            {
                if (ev.Options[i].Id == optId) { opt = ev.Options[i]; break; }
            }
            if (opt == null) return null;
            if(LivingWorldService.Enabled(state)&&ev.Id=="e1_lingtian"&&opt.Id=="e1_a"&&LivingWorldService.Int(state,"sun_done")==1)
            {
                state.Feedback=new FeedbackNote{Type="受阻",Text="田渠已经修好，不再收取三天劳作。可以另作选择。"};
                return new ActionResult{Source="event",ActorId="player",Type=ev.Id,OptionId=opt.Id,Status=ResultStatus.Blocked,Reason="田渠已经修好",At=state.World.Time};
            }
            if (!string.IsNullOrEmpty(opt.ResourceRecipient) && !state.Npcs.ContainsKey(opt.ResourceRecipient))
                return new ActionResult { Source = "event", ActorId = "player", Type = ev.Id, OptionId = opt.Id,
                    Status = ResultStatus.Blocked, Reason = "交付对象不在当前世界", At = state.World.Time };
            if (DailyActionService.ApLeft(state) < Math.Max(opt.ActionPoints,opt.Days>0?1:0))
            {
                state.Feedback = new FeedbackNote { Type = "受阻", Text = "今日已无余力，请结束一日后再安排连续劳作。日期、物资与关系均未改变。" };
                return new ActionResult { Source = "event", ActorId = "player", Type = ev.Id,
                    OptionId = opt.Id, Status = ResultStatus.Blocked, Reason = "今日行动不足", At = state.World.Time };
            }
            int apBefore = DailyActionService.ApLeft(state);
            GameTime before = state.World.Time;
            ActionResult result = _events.Choose(state, ev, opt, config, content, rng,storyAssist,deferBreakthrough);
            if (result.Status != ResultStatus.Blocked)
            {
                state.Player.Flags[DailyActionService.FlagAp]=new FlagValue(apBefore-opt.ActionPoints);
                if (ev.Id=="e1_lingtian" && opt.Id=="e1_a" && LivingWorldService.Enabled(state))
                    _worldTick.AssistChapterCanal(state,config,content);
                if (opt.CultProgress != 0) DailyActionService.AddCultProgress(state, opt.CultProgress);
                if (!string.IsNullOrEmpty(opt.ResourceRecipient))
                    foreach (EffectDef effect in opt.Effects)
                        if (effect.Kind == EffectKind.Resource && effect.Delta < 0)
                        {
                            NpcState recipient = state.Npcs[opt.ResourceRecipient];
                            if (effect.Key == "lingGu") recipient.Resources.LingGu -= (int)effect.Delta;
                            else if (effect.Key == "spiritStone") recipient.Resources.SpiritStone -= (int)effect.Delta;
                        }
            }
            if (result.Status != ResultStatus.Blocked && opt.Days > 0)
            {
                AdvanceTime(state, opt.Days, config, content, rng);
                if(LivingWorldService.Enabled(state)&&ev.Id=="e1_lingtian"&&opt.Id=="e1_a")LivingWorldService.Set(state,"sun_seen",2);
                state.Player.Flags[DailyActionService.FlagAp] = new FlagValue(apBefore-opt.ActionPoints);
                string cost = "连续劳作 " + opt.Days + " 天：" + before + " → " + state.World.Time
                    + "。期间无法另行修炼；剩余行动 " + apBefore + "。" + (opt.CostNote ?? "");
                result.Effects["elapsedDays"] = new FlagValue(opt.Days);
                state.Feedback = new FeedbackNote { Type = "劳作完成", Text = cost };
                _log.Add("【时间代价】" + cost);
            }
            return result;
        }

        // ═══════════════════════════════════════════════════════════════════
        // ④ 时间推进 → WorldTickSystem.AdvanceTime（= JS advanceTime）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>推进 N 天（= JS advanceTime）：委托 WorldTickSystem，批量≡逐天（铁律⑨）。</summary>
        public ActionResult RunSideOption(GameState state,EventDefinition ev,EventOption opt,
            PrototypeConfig config,ContentDatabase content,IRng rng,bool storyAssist=false)
        {
            int ap=DailyActionService.ApLeft(state);
            string done="side_done_"+ev.Id;
            if(state.Player.Flags.ContainsKey(done))
                return new ActionResult{Status=ResultStatus.Blocked,Reason="这件事已经处理，不能重复领取。"};
            if(ap<Math.Max(opt.ActionPoints,opt.Days>0?1:0))
                return new ActionResult{Status=ResultStatus.Blocked,Reason="今日行动不足，可改选其他办法。"};
            var result=_events.RunEventOption(state,ev,opt,config,content,rng,storyAssist);
            if(result.Status==ResultStatus.Blocked)return result;
            state.Player.Flags[done]=new FlagValue(opt.Id);
            if(opt.Days>0)AdvanceTime(state,opt.Days,config,content,rng);
            state.Player.Flags[DailyActionService.FlagAp]=new FlagValue(ap-opt.ActionPoints);
            if(opt.CultProgress!=0)DailyActionService.AddCultProgress(state,opt.CultProgress);
            return result;
        }

        public void AdvanceTime(GameState state, int days, PrototypeConfig config, ContentDatabase content, IRng rng)
        {
            if(LivingWorldService.Enabled(state) && days>0)
                for(int day=0;day<days;day++) _worldTick.AdvanceChapterDay(state,config,content,rng);
            else _worldTick.AdvanceTime(state, days, config, content, rng);
        }
        public void ReserveChapterSupport(GameState state,PrototypeConfig config)
        { _worldTick.ReserveChapterSupport(state,config); }

        // ═══════════════════════════════════════════════════════════════════
        // ⑤ 突破 → EventSystem.RenderBreakthrough（= JS renderBreakthrough）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 突破入口（= JS render 的阶段切换调 renderBreakthrough()）：判定 + 四层评分快照写入。
        /// blocked（修为不足）仅返回判定 Result，无状态变更；非 blocked 后 Player.Breakthrough 非空。
        /// 每局至多调用一次（快照已存在 → 返回 null，防重复掷骰）。
        /// </summary>
        public ActionResult TryBreakthrough(GameState state, PrototypeConfig config, ContentDatabase content, IRng rng)
        {
            if (state.Player.Breakthrough != null) return null;
            return _events.RenderBreakthrough(state, config, content, rng);
        }

        // ═══════════════════════════════════════════════════════════════════
        // ⑥ 终局（= JS renderEnding(ans) 的状态编排段，冻结件 L2839-2899）
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 筑基之问 → 终局编排（= JS renderEnding）：
        /// ① acceptAns=ans → ② 心魔合成（PersonalitySystem.FinalDemon，写回 finalDemon/transformed）
        /// → ③ 结局标题判定（endT1/endT2/蜕变/清净/失败）→ ④ 落地（ApplyBreakthroughOutcome：跃迁或心境打击 + 突破记忆）
        /// → ⑤ LOG【结局】行。
        /// 前置：突破快照已存在且 ans 合法，否则 blocked 零副作用。
        /// </summary>
        public EndingResult AnswerFinalQuestion(GameState state, string ans, PrototypeConfig config, ContentDatabase content)
        {
            PlayerState p = state.Player;

            // 边界校验：未突破 / 非法自答 → blocked，零副作用（JS 时序上不可达，正式入口显式拦下）
            if (p.Breakthrough == null)
            {
                return new EndingResult { Status = ResultStatus.Blocked, Reason = "尚未进行突破判定，无法作答筑基之问" };
            }
            if (ans != "same" && ans != "accept" && ans != "dontknow" && ans != "forced")
            {
                return new EndingResult { Status = ResultStatus.Blocked, Reason = "非法自答（需 same/accept/dontknow/forced）" };
            }

            // ① S.player.acceptAns = ans
            p.AcceptAns = ans;

            // ② finalDemon / transformed 合成（= renderEnding L2842-2860，已冻结实现，含状态写回）
            FinalDemonResult fd = _personality.FinalDemon(p, ans, config);
            double finalDemon = fd.FinalDemon;
            int transformed = fd.Transformed;

            // ③ 结局标题判定（= renderEnding L2862-2873）
            double score = p.Breakthrough.Score;
            string title = ResolveEndingTitle(finalDemon, transformed, ans, score, config);

            // ④ 落地（= L2876-2878：先快照心境/境界，再 applyBreakthroughOutcome）
            double moodBefore = JsNum.R1(p.Mood);
            string realmBefore = p.Cultivation.Realm;
            string memId = _cultivation.ApplyBreakthroughOutcome(state, title, content);

            // ⑤ LOG【结局】行（= L2897，逐字对齐）
            _log.Add("【结局】" + title
                + "｜评分" + JsNum.ToJsString(JsNum.R1(score)) + "%"
                + "｜过程心魔" + JsNum.ToJsString(JsNum.R1(p.Personality.Demon))
                + "→终局" + JsNum.ToJsString(JsNum.R1(finalDemon))
                + "｜境界" + realmBefore + "→" + p.Cultivation.Realm
                + "｜心境" + JsNum.ToJsString(moodBefore) + "→" + JsNum.ToJsString(JsNum.R1(p.Mood))
                + "｜蜕变" + transformed + "轴"
                + "｜自答:" + ans
                + "｜记忆" + memId);

            return new EndingResult
            {
                Status = ResultStatus.Succeeded,
                Ans = ans,
                Title = title,
                FinalDemon = finalDemon,
                Transformed = transformed,
                Score = score,
                MemoryId = memId
            };
        }

        /// <summary>结局标题判定（= renderEnding L2864-2873 的分支链，阈值取自 CFG）。</summary>
        private static string ResolveEndingTitle(double finalDemon, int transformed, string ans, double score, PrototypeConfig config)
        {
            if (finalDemon >= config.EndT1) return "走火入魔";
            if (finalDemon >= config.EndT2) return "带瑕筑基";
            if (ans == "accept" && transformed > 0) return "蜕变道基";
            if (score >= config.Breakthrough.TierClear) return "清净筑基";
            return "突破失败";
        }
    }

    /// <summary>选项视图（= JS render 的按钮 + 置灰语义）：Available=false 时选择将产生 blocked。</summary>
    public sealed class PlayerOptionView
    {
        public EventOption Opt;
        public bool Available;
    }

    /// <summary>终局编排结果（= renderEnding 的状态输出，UI 文案由表示层另行渲染）。</summary>
    public sealed class EndingResult
    {
        public ResultStatus Status;   // Succeeded / Blocked（前置不满足）
        public string Reason;         // blocked 原因
        public string Ans;            // 筑基之问自答（same/accept/dontknow/forced）
        public string Title;          // 结局标题（走火入魔/带瑕筑基/蜕变道基/清净筑基/突破失败）
        public double FinalDemon;     // 终局心魔
        public int Transformed;       // 蜕变轴数
        public double Score;          // 突破评分（快照原值）
        public string MemoryId;       // 突破记忆 id
    }
}
