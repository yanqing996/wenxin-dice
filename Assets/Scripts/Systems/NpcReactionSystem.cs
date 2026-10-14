using System;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// NpcReactionSystem（迁移规格 §4.10，对应 JS npcReact / refreshCurrentNpcReaction，冻结件 L885-953）。
    /// 职责：纯只读 —— 不修改任何四地基（WorldTime/Memory/Relationship/NPCState），只产出 NpcReaction。
    /// 输入：NpcState、GameState、PrototypeConfig.npcReaction、外部已掷出的 d20。
    /// 输出：NpcReaction{ Attitude, Willingness, Tone, Conceal, Text, Breakdown }。
    /// 可改状态：无。
    /// 禁改状态：WorldTime / Memory / Relationship / NPCState（一律只读）。
    /// 依赖：无（只读状态层）。
    /// 约束（铁律 §7.1）：attitude/willingness/conceal 的计算路径不得接受 IRng 参数（编译期防违反）。
    ///                骰子只影响 Tone —— d20 由外部掷出后以 int 传入，本类不接触 IRng。
    /// </summary>
    public sealed class NpcReactionSystem
    {
        /// <summary>计算 NPC 反应（= JS npcReact）。签名不含 IRng（§7.1）；d20 由外部传入，仅决定 Tone。</summary>
        public NpcReaction React(NpcState npc, GameState state, PrototypeConfig config, int d20)
        {
            if (npc == null) return null;
            NpcReactionConfig R = config.NpcReaction;

            RelationshipState rel = null;
            if (npc.Relationships != null) npc.Relationships.TryGetValue("player", out rel);
            double trust = rel != null ? rel.Trust : 0d;
            double debt = rel != null ? rel.Debt : 0d;
            double grievance = rel != null ? rel.Grievance : 0d;
            double familiarity = rel != null ? rel.Familiarity : 0d;
            double attitudeVal = rel != null ? rel.Attitude : 0d;

            // ---- attitude（由关系决定，骰子不参与）----
            string attitude;
            if (attitudeVal > R.AttitudeWarm) attitude = "warm";
            else if (attitudeVal > 0) attitude = "neutral";
            else if (attitudeVal > R.AttitudeCold) attitude = "cold";
            else attitude = "hostile";

            // ---- helpScore（直接取 trust/debt/grievance，不经过 attitude，避免重复计算）----
            double compassion = npc.Personality != null ? npc.Personality.Compassion : 0d;
            double helpScore = JsNum.R1(
                trust * R.HelpTrustW
                + debt * R.HelpDebtW
                - grievance * R.HelpGrievanceW
                + compassion * R.HelpCompassionW
                + (npc.Mood - 50d) * R.HelpMoodW);
            string willingness;
            if (helpScore > R.HelpThreshold) willingness = "help";
            else if (helpScore < R.RefuseThreshold) willingness = "refuse";
            else willingness = "condition";

            // ---- conceal（trust 三档，CFG 参数）----
            string conceal;
            if (trust >= R.ConcealTrustHigh) conceal = "honest";
            else if (trust >= R.ConcealTrustMid) conceal = "reserved";
            else conceal = "hidden";

            // ---- 骰子（仅 tone，不影响 attitude/willingness/conceal）----
            string tone = ToneFromD20(d20);

            string name = npc.Identity != null ? npc.Identity.Name : null;
            string text = Texts(attitude, willingness, name);

            var breakdown = new NpcReactionBreakdown
            {
                Relationship = new RelationshipBreakdown
                {
                    Trust = JsNum.R1(trust),
                    Debt = JsNum.R1(debt),
                    Grievance = JsNum.R1(grievance),
                    Familiarity = JsNum.R1(familiarity),
                    Attitude = JsNum.R1(attitudeVal)
                },
                Personality = npc.Personality != null ? npc.Personality.Clone() : new NpcPersonality(),
                Mood = JsNum.R1(npc.Mood),
                HelpScore = helpScore,
                Dice = new DiceBreakdown { Type = "d20", Result = d20 }
            };

            return new NpcReaction
            {
                Attitude = attitude,
                Willingness = willingness,
                Tone = tone,
                Conceal = conceal,
                Text = text,
                Breakdown = breakdown
            };
        }

        /// <summary>由外部已掷出的 d20 数值决定 Tone（= JS npcReact 内 d≥17 / d≤4 两档）。签名不含 IRng（§7.1）。</summary>
        public string ToneFromD20(int d20)
        {
            if (d20 >= 17) return "爽快地";
            if (d20 <= 4) return "犹豫了一下，";
            return "";
        }

        /// <summary>
        /// 刷新缓存（= JS refreshCurrentNpcReaction，冻结件 L946-953）：activeSeq()[S.step] 有 npc 时算出反应，否则置 null。
        /// S8 阶段事件系统（QUIZ/EVENTS / activeSeq）未接入（S10 落地）：本阶段可达状态恒为
        /// phase="quiz" 且 step=0，冻结件中 QUIZ[0] 无 npc，故与冻结件一致地置 null（且不掷骰）。
        /// </summary>
        public void RefreshCurrentReaction(GameState state, PrototypeConfig config)
        {
            state.CurrentNpcReaction = null;
        }

        /// <summary>= JS npcReact 的 texts[attitude][willingness]（冻结件 L925-931）。文案属表示层（§9.3）。</summary>
        private static string Texts(string attitude, string willingness, string name)
        {
            switch (attitude)
            {
                case "warm":
                    switch (willingness)
                    {
                        case "help": return name + "见你来，脸上露出喜色：「你来了，快坐。」";
                        case "condition": return name + "想了想：「你的事，我能帮就帮。」";
                        case "neutral": return name + "点头致意。";
                        default: return name + "面露难色。";
                    }
                case "neutral":
                    switch (willingness)
                    {
                        case "help": return name + "沉吟片刻：「说说看，什么事？」";
                        case "condition": return name + "不置可否：「看情况吧。」";
                        case "neutral": return name + "神色平淡地点了点头。";
                        default: return name + "摇了摇头。";
                    }
                case "cold":
                    switch (willingness)
                    {
                        case "help": return name + "勉强开口：「……说吧。」";
                        case "condition": return name + "语气冷淡：「我帮你可以，但你要记得。」";
                        case "neutral": return name + "只是看了你一眼，没说话。";
                        default: return name + "别过脸：「我没什么好说的。」";
                    }
                default:
                    switch (willingness)
                    {
                        case "help": return name + "的手按在剑柄上，冷冷道：「你还敢来。」";
                        case "condition": return name + "怒极反笑：「凭什么？」";
                        case "neutral": return name + "眼神不善地盯着你。";
                        default: return name + "挡在门前：「滚。」";
                    }
            }
        }
    }
}
