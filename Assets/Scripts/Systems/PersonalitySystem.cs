using System;
using System.Collections.Generic;
using System.Text;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>证据输入（迁移规格 §4.1）：{ axis, dir, w }。</summary>
    public readonly struct EvidenceDef
    {
        public readonly PersonalityAxis Axis;
        public readonly int Dir;
        public readonly double W;

        public EvidenceDef(PersonalityAxis axis, int dir, double w)
        {
            Axis = axis;
            Dir = dir;
            W = w;
        }
    }

    /// <summary>终局心魔合成结果（= renderEnding 的 finalDemon / transformed 两个输出）。</summary>
    public readonly struct FinalDemonResult
    {
        public readonly double FinalDemon;
        public readonly int Transformed;

        public FinalDemonResult(double finalDemon, int transformed)
        {
            FinalDemon = finalDemon;
            Transformed = transformed;
        }
    }

    /// <summary>
    /// PersonalitySystem（迁移规格 §4.1，对应 JS applyEvidence / 心境恢复 / 终局心魔）。
    /// 职责：证据 → 画像（T/C/doubt）、心魔累计、心境加减、怀疑期、冲突分级、终局心魔计算。
    /// 输入：GameState（取 PlayerState）、EvidenceDef、ctx、label、isQuiz、PrototypeConfig。
    /// 输出：就地更新 T/C/doubt/demon/conflicted/mood；发出 FeedbackNote；返回 EvidenceRecord 行。
    /// 可改状态：Player.Personality.*、Player.Mood、GameState.Feedback/ChoiceConflict/ChoiceHeal。
    /// 禁改状态：World、Npcs、Player.Memory/Relationships、任何 NPC 人格。
    /// 依赖：PrototypeConfig。
    /// 【冻结】v0.4-FREEZE：公式、阈值、舍入与执行顺序逐行不可改（铁律①）。
    ///
    /// 与冻结件的唯一差异（不改变行为）：冻结件在函数内 LOG.push，本工程按既定裁定把
    /// LOG 挂在 GameRoot 顶层（S6 再补字段），因此该行以返回值交付，由调用方追加。
    /// 每次调用恰好产出一行，语义与冻结件一一对应。
    /// </summary>
    public sealed class PersonalitySystem
    {
        /// <summary>
        /// 情境加法（= JS ctxAddSum）：按 ctx 声明序累加 CFG.ctxAdd[dimension][label]。
        /// 维度或标签不存在时贡献 0（与 JS 的 `tbl &amp;&amp; ctx[k] in tbl` 等价）。
        /// </summary>
        public static int CtxAddSum(IReadOnlyList<CtxEntry> ctx, PrototypeConfig config)
        {
            if (ctx == null) return 0;
            int sum = 0;
            for (int i = 0; i < ctx.Count; i++)
            {
                sum += config.CtxAdd.Lookup(ctx[i].Dimension, ctx[i].Label);
            }
            return sum;
        }

        /// <summary>
        /// 应用一条证据（= JS applyEvidence，冻结件 L695-751，逐行对照）。
        /// 返回 EvidenceRecord 行（冻结件中的 LOG.push 内容），由调用方追加到 GameRoot.Log。
        /// </summary>
        public string ApplyEvidence(GameState state, EvidenceDef evidence, IReadOnlyList<CtxEntry> ctx, string label, bool isQuiz, PrototypeConfig config)
        {
            PlayerState player = state.Player;
            PlayerPersonality personality = player.Personality;
            AxisState a = personality.Axes[evidence.Axis];

            string doubtNote = "";
            if (a.Doubt > 0)
            {
                a.Doubt--;
                doubtNote = "｜怀疑期×1.3(余" + a.Doubt + ")";
            }

            double E;
            if (isQuiz)
            {
                E = JsNum.R1(evidence.W * config.QuizW);
            }
            else
            {
                double add = CtxAddSum(ctx, config) * (doubtNote.Length > 0 ? config.DoubtMult : 1);
                E = JsNum.Clamp(evidence.W + add, config.EMin, config.EMax);
            }

            bool same = (a.T * evidence.Dir >= 0) || Math.Abs(a.T) < 2;
            string note;
            FeedbackNote fb = null;

            if (same)
            {
                a.T = JsNum.Clamp(a.T + evidence.Dir * E * 0.5, -10, 10);
                a.C = JsNum.Clamp(a.C + E * 6, 0, 100);
                note = "一致/新建";
                if (!state.ChoiceConflict && E >= config.StableE && personality.Demon > 0)
                {
                    personality.Demon = JsNum.R1(Math.Max(0, personality.Demon - config.HealAmt));
                    state.ChoiceHeal = true;
                    note += "｜心魔-" + JsNum.ToJsString(config.HealAmt) + "（安定感）";
                }
            }
            else if (E < config.LowE)
            {
                a.T = JsNum.Clamp(a.T + evidence.Dir * E * 0.5, -10, 10);
                note = "低证据反向：仅记录，不构成冲突";
            }
            else
            {
                double wc = a.C < config.ConflictGateC ? 0 : JsNum.Clamp((a.C - config.ConflictGateC) / config.WcSpan, 0, 1);
                double eCap = Math.Min(1, E / 6);
                double dDemon = JsNum.R1((config.DemonBase + config.DemonSlope * wc) * eCap);
                double dMood = JsNum.R1(config.MoodBase + config.MoodSlope * wc * eCap);
                double dC = JsNum.R1(config.CDropBase + config.CDropSlope * wc);
                double kT = config.KTBase - config.KTSlope * wc;
                double cAt = a.C;

                personality.Demon = JsNum.Clamp(JsNum.R1(personality.Demon + dDemon), 0, 100);
                player.Mood = JsNum.Clamp(JsNum.R1(player.Mood - dMood), 0, 100);
                a.T = JsNum.Clamp(a.T + evidence.Dir * E * kT, -10, 10);

                double cAfter = JsNum.Clamp(a.C - dC, 0, 100);
                double regain = JsNum.R1(E * config.RegainPerE * (1 - wc));
                if (regain > 0.5) cAfter = JsNum.Clamp(cAfter + Math.Min(regain, config.RegainCap), 0, 100);
                a.C = cAfter;

                personality.Conflicted[evidence.Axis] = JsNum.RoundHalfUp(cAt);
                state.ChoiceConflict = true;

                string tier = dDemon >= config.StrongDemon ? "强烈" : dDemon >= config.MidDemon ? "中度" : "轻度";
                if (tier == "强烈") a.Doubt = config.DoubtLen;

                note = "<b style=\"color:" + (tier == "强烈" ? "#a05c5c" : "#b8845c") + "\">" + tier + "自我矛盾</b>：心魔+"
                    + JsNum.ToJsString(dDemon) + " 心境-" + JsNum.ToJsString(dMood) + " 可信-" + JsNum.ToJsString(dC)
                    + (regain > 0.5 ? "｜重新认识+" + JsNum.ToJsString(Math.Min(regain, config.RegainCap)) : "")
                    + (tier == "强烈" ? "｜进入怀疑期" : "");

                fb = tier == "轻度"
                    ? new FeedbackNote { Type = "旁白", Text = "你发现自己这一次的选择，与过去有些不同。" }
                    : tier == "中度"
                        ? new FeedbackNote { Type = "NPC", Text = "孙七看着你，欲言又止：「我记得你以前……不会这么做。」" }
                        : new FeedbackNote { Type = "心魔", Text = "「你说自己不在乎。」一个声音在你识海里笑，「可你的手，刚才停了三次。」" };
            }

            string ctxStr = isQuiz ? "问卷(弱权重)" : JoinCtx(ctx);
            string line = "【" + label + "】" + evidence.Axis.ToJs() + " " + (evidence.Dir > 0 ? "+" : "-")
                + "向｜E" + JsNum.ToJsString(E) + "（" + ctxStr + "）" + doubtNote + "｜" + note
                + "｜现 T" + JsNum.ToJsString(JsNum.R1(a.T)) + " C" + JsNum.RoundHalfUp(a.C) + "%";

            if (fb != null) state.Feedback = fb;
            return line;
        }

        /// <summary>JS `Object.entries(ctx).map(([k,v])=&gt;k+":"+v).join(" ")`。</summary>
        private static string JoinCtx(IReadOnlyList<CtxEntry> ctx)
        {
            if (ctx == null || ctx.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < ctx.Count; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(ctx[i].Dimension).Append(':').Append(ctx[i].Label);
            }
            return sb.ToString();
        }

        /// <summary>玩家心境恢复（= worldTick 阶段②：心境 +1）。不碰 T/C/demon。</summary>
        public void RecoverMood(PlayerState player, PrototypeConfig config)
        {
            player.Mood = JsNum.Clamp(JsNum.R1(player.Mood + config.Time.MoodRecoverPerDay), 0, 100);
        }

        /// <summary>单个 NPC 心境恢复（worldTick 阶段③）。</summary>
        public void RecoverMood(NpcState npc, PrototypeConfig config)
        {
            npc.Mood = JsNum.Clamp(JsNum.R1(npc.Mood + config.Time.NpcMoodRecoverPerDay), 0, 100);
        }

        /// <summary>全部 NPC 心境恢复（worldTick 阶段③，按插入序遍历）。</summary>
        public void RecoverMood(NpcRegistry npcs, PrototypeConfig config)
        {
            foreach (KeyValuePair<string, NpcState> kv in npcs) RecoverMood(kv.Value, config);
        }

        /// <summary>
        /// 终局心魔计算（= renderEnding 的 finalDemon / transformed 合成，冻结件 L2842-2861）。
        /// 按 AXES 顺序遍历 conflicted；同时把结果写回 player.FinalDemon / player.Transformed
        /// （与冻结件 S.player.finalDemon / S.player.transformed 一致）。
        /// </summary>
        public FinalDemonResult FinalDemon(PlayerState player, string acceptAns, PrototypeConfig config)
        {
            double factor = ResolveFactor(acceptAns, config);
            double finalDemon = player.Personality.Demon;
            int transformed = 0;

            foreach (string axisJs in JsNames.AxisOrder)
            {
                PersonalityAxis axis = JsNames.AxisFromJs(axisJs);
                int cAt;
                if (!player.Personality.Conflicted.TryGetValue(axis, out cAt)) continue;

                double quizT = 0;
                player.QuizT.TryGetValue(axis, out quizT);
                AxisState a = player.Personality.Axes[axis];

                // 冻结件：Math.abs(quizT || 0) >= flickMinQuiz && quizT * T < 0 && C >= establishC
                bool flipped = Math.Abs(quizT) >= config.FlipMinQuiz && quizT * a.T < 0 && a.C >= config.EstablishC;
                double depth = JsNum.R1(config.DepthBase + cAt * config.DepthPerC);

                if (acceptAns == "accept" && flipped)
                {
                    finalDemon = JsNum.R1(Math.Max(0, finalDemon - config.AcceptClear));
                    transformed++;
                }
                else
                {
                    finalDemon = JsNum.R1(finalDemon + JsNum.R1(depth * factor));
                }
            }

            player.FinalDemon = finalDemon;
            player.Transformed = transformed;
            return new FinalDemonResult(finalDemon, transformed);
        }

        /// <summary>CFG.resolve[ans]：same / accept / dontknow / forced。</summary>
        private static double ResolveFactor(string ans, PrototypeConfig config)
        {
            switch (ans)
            {
                case "same": return config.Resolve.Same;
                case "accept": return config.Resolve.Accept;
                case "dontknow": return config.Resolve.DontKnow;
                case "forced": return config.Resolve.Forced;
                default: throw new ArgumentException("未知筑基之问自答：" + ans, nameof(ans));
            }
        }
    }
}
