using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// CultivationSystem（迁移规格 §4.8，对应 JS cultDisplay / attemptBreakthrough + effects cultivation/realm）。
    /// 职责：修为增量、境界跃迁、突破判定、突破落地（成功跃迁 / 失败心境打击 / 写突破记忆）。
    /// 输入：GameState（PlayerState）、ContentDatabase.RealmTable、PrototypeConfig.breakthrough、IRng。
    /// 输出：ActionResult（Blocked / Succeeded(tier=Clear|Flaw) / Failed）；落地后境界与心境。
    /// 可改状态：Player.Cultivation、Player.Mood（仅失败落地）、World.Memory（经 MemorySystem）。
    /// 禁改状态：不得在其他地方"顺手加修为"；心魔不直接进突破评分（§7.1 v0.4 铁律）。
    /// 依赖：MemorySystem、WorldTimeSystem、DiceSystem、RealmTable。
    /// 约束（§8.9/D10）：玩家修为封顶 = 阻止增长并在预检拦下；realm 效果只允许跳到 Realm.Next。
    /// </summary>
    public sealed class CultivationSystem
    {
        /// <summary>= JS CULT_NUM_CN：一..十（cultDisplay 用，索引 = level-1）。</summary>
        public static readonly string[] CultNumCn = { "一", "二", "三", "四", "五", "六", "七", "八", "九", "十" };

        /// <summary>= JS BREAKTHROUGH_FAIL_TITLES。</summary>
        private static readonly HashSet<string> FailTitles = new HashSet<string> { "突破失败", "走火入魔" };

        private readonly MemorySystem _memory;

        public CultivationSystem(MemorySystem memory)
        {
            _memory = memory;
        }

        /// <summary>
        /// 修为显示串（= JS cultDisplay，冻结件 L439-445）：
        /// 有层级境界显示「炼气八层」，无层级只显示境界名「筑基」。
        /// </summary>
        public string CultDisplay(CultivationState cultivation, ContentDatabase content)
        {
            if (cultivation == null || content == null) return "未知境界";
            RealmDefinition rm = content.RealmById(cultivation.RealmId);
            if (rm == null) return cultivation.Realm ?? "未知境界";
            if (rm.MaxLevel != null && cultivation.Level != null)
            {
                int idx = cultivation.Level.Value - 1;
                string num = (idx >= 0 && idx < CultNumCn.Length) ? CultNumCn[idx] : cultivation.Level.Value.ToString();
                return rm.Name + num + "层";
            }
            return rm.Name;
        }

        /// <summary>
        /// 筑基突破判定（= JS attemptBreakthrough，冻结件 L2753-2779）：四层评分，三态 + tier。
        /// d20 = rollCheck("d20") = rng.RollDie(20)（同一 NextUnit 调用，RNG 序列一致）。
        /// </summary>
        public ActionResult AttemptBreakthrough(GameState state, ContentDatabase content, IRng rng)
        {
            var res = new ActionResult
            {
                Source = "breakthrough",
                ActorId = "player",
                Type = "zhuji",
                OptionId = null,
                Status = ResultStatus.Succeeded,
                Reason = null,
                Check = null,
                Tier = null,
                Score = null,
                Effects = new Dictionary<string, FlagValue>(),
                MemoryIds = new List<string>(),
                At = state != null && state.World != null ? state.World.Time : new GameTime()
            };

            BreakthroughConfig bt = content.Config.Breakthrough;
            int gate = bt.Gate;
            CultivationState cur = state.Player.Cultivation;

            if (cur.RealmId != "lianqi" || cur.Level == null || cur.Level.Value < gate)
            {
                res.Status = ResultStatus.Blocked;
                res.Reason = "修为不足（需炼气" + gate + "层，当前" + CultDisplay(cur, content) + "），无法发起筑基";
                return res;
            }

            int cultDiff = cur.Level.Value - gate;
            double cultBonus = cultDiff * bt.CultivationBonus;
            // moodBonus：找到第一个 mood >= band.At 的 band；否则取最后一个 band 的 Bonus
            double moodBonus = bt.MoodBonus[bt.MoodBonus.Count - 1].Bonus;
            for (int i = 0; i < bt.MoodBonus.Count; i++)
            {
                if (state.Player.Mood >= bt.MoodBonus[i].At) { moodBonus = bt.MoodBonus[i].Bonus; break; }
            }
            // = rollCheck("d20")：1d20 → rollDie(20) 一次（同一 NextUnit 推进）
            int d = rng.RollDie(20);
            double diceBonus = JsNum.R1(bt.DiceMap[0] + (d - 1) / 19.0 * (bt.DiceMap[1] - bt.DiceMap[0]));
            double score = JsNum.Clamp(bt.BaseRate + cultBonus + moodBonus + diceBonus, 0, 100);
            bool ok = score >= bt.TierFlaw;

            var check = new CheckResult
            {
                Dice = "d20",
                Roll = d,
                Dc = bt.TierFlaw,
                Ability = null,
                Label = "筑基",
                Ok = ok,
                Score = score,
                Components = new Dictionary<string, double>()
            };
            check.Components["base"] = bt.BaseRate;
            check.Components["cultBonus"] = cultBonus;
            check.Components["moodBonus"] = moodBonus;
            check.Components["diceBonus"] = diceBonus;
            check.Components["cultDiff"] = cultDiff;
            check.Components["gate"] = gate;
            res.Check = check;

            res.Score = JsNum.R1(score);
            res.Status = ok ? ResultStatus.Succeeded : ResultStatus.Failed;
            res.Tier = score >= bt.TierClear ? ResultTier.Clear : (ok ? ResultTier.Flaw : (ResultTier?)null);
            if (!ok) res.Reason = "筑基突破未通过（评分 " + JsNum.ToJsString(JsNum.R1(score)) + "% < " + bt.TierFlaw + "%，火候未到）";
            return res;
        }

        /// <summary>
        /// 突破落地（= JS applyBreakthroughOutcome，冻结件 L2786-2800）：
        /// 成功 → 境界跃迁筑基 + level=null；失败 → 心境打击 failMood（不损修为）。
        /// 然后写突破记忆（importance=3, type="breakthrough", involved=["player"]）。
        /// </summary>
        public string ApplyBreakthroughOutcome(GameState state, string title, ContentDatabase content)
        {
            bool failed = FailTitles.Contains(title);
            if (failed)
            {
                state.Player.Mood = JsNum.Clamp(JsNum.R1(state.Player.Mood + content.Config.Breakthrough.FailMood), 0, 100);
            }
            else
            {
                state.Player.Cultivation.RealmId = "zhuji";
                state.Player.Cultivation.Level = null;
                state.Player.Cultivation.Realm = CultDisplay(state.Player.Cultivation, content);
            }
            // = addEventMemory(`筑基突破·${title}（评分 ${r1(S.player.breakthrough.score)}%）`, 3, ["player"], "breakthrough")
            double score = state.Player.Breakthrough != null ? state.Player.Breakthrough.Score : 0;
            EventMemory mem = _memory.AddEventMemory(state,
                "筑基突破·" + title + "（评分 " + JsNum.ToJsString(JsNum.R1(score)) + "%）",
                3, new List<string> { "player" }, "breakthrough", null, null, null);
            if (!state.Player.Memory.EventMemoryIds.Contains(mem.Id))
                state.Player.Memory.EventMemoryIds.Add(mem.Id);
            return mem.Id;
        }

        /// <summary>应用 cultivation 效果（= applyEventEffect 的 cultivation 分支，玩家路径）。返回 null=成功。</summary>
        public string ApplyCultivationEffect(PlayerState player, double delta, ContentDatabase content)
        {
            throw new NotImplementedException("S0 骨架：ApplyCultivationEffect 在 S11 实现（封顶阻止增长）");
        }

        /// <summary>应用 realm 效果（= applyEventEffect 的 realm 分支）：只允许跳到 Realm.Next。返回 null=成功。</summary>
        public string ApplyRealmEffect(PlayerState player, string realmId, ContentDatabase content)
        {
            throw new NotImplementedException("S0 骨架：ApplyRealmEffect 在 S11 实现（只允许跳到 Realm.Next）");
        }
    }
}
