using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// V0.8 日常行动门面（纯外壳层，非冻结核心）。
    /// 六项每日行动：修炼 / 探索 / 采集 / 拜访（UI 层） / 交易 / 休息；每日 3 行动点（AP）。
    /// AP 存于 Player.Flags["ap_left"]（既有 Flags 序列化通道，零存档 schema 变更）。
    /// 效果只写既有字段（Mood / Resources / Items）；掷骰走根 IRng（RNG 不入档铁律不变）。
    /// 本类不用 UnityEngine，Parity 工程可编译；不触碰人格 / Memory / Relationship / WorldTick。
    /// </summary>
    public sealed class DailyActionService
    {
        public const int ApPerDay = 3;
        public const string FlagAp = "ap_left";

        // 行动 id（UI 层引用）
        public const string ActCultivate = "cultivate";
        public const string ActExplore = "explore";
        public const string ActGather = "gather";
        public const string ActRest = "rest";
        public const string ActTradeSell = "trade_sell";   // 以谷换石
        public const string ActTradeBuy = "trade_buy";     // 以石换谷（仅小镇）

        private const string LingGu = "lingGu";
        private const string Stone = "spiritStone";

        // ═══════════════════════════════════════════════════════════════
        // 修为积累（突破门槛 · 演示层；存 Player.Flags，零 schema 变更）
        // 来源：「修炼」行动 + 服用丹药（UI 层）。突破需 cult_progress ≥ CultNeed。
        // ═══════════════════════════════════════════════════════════════

        /// <summary>修为进度旗标键（= 方案 A：复用既有 Flags 通道）。</summary>
        public const string FlagCult = "cult_progress";

        /// <summary>筑基所需修为（炼气圆满阈值）。</summary>
        public const int CultNeed = 40;

        /// <summary>当前已积累修为（无记录 = 0）。</summary>
        public static int CultProgress(GameState st)
        {
            FlagValue f;
            if (st.Player.Flags.TryGetValue(FlagCult, out f) && f.IsInt) return f.AsInt();
            return 0;
        }

        /// <summary>增加修为（就地 clmap 到 [0, CultNeed]）。</summary>
        public static void AddCultProgress(GameState st, int delta)
        {
            int v = CultProgress(st) + delta;
            if (v < 0) v = 0;
            if (v > CultNeed) v = CultNeed;
            st.Player.Flags[FlagCult] = new FlagValue(v);
        }

        /// <summary>修为是否已圆满（可冲击筑基）。</summary>
        public static bool CultReady(GameState st) { return CultProgress(st) >= CultNeed; }

        // ═══════════════════════════════════════════════════════════════
        // AP
        // ═══════════════════════════════════════════════════════════════

        /// <summary>今日剩余行动点（无记录 = 新的一天，视为满额）。</summary>
        public static int ApLeft(GameState st)
        {
            FlagValue f;
            if (st.Player.Flags.TryGetValue(FlagAp, out f) && f.IsInt) return f.AsInt();
            return ApPerDay;
        }

        /// <summary>时间推进（任意天数）后调用：新的一天，AP 回满。</summary>
        public static void AfterTimeAdvance(GameState st)
        {
            st.Player.Flags[FlagAp] = new FlagValue(ApPerDay);
            // 日期本身只刷新行动。治疗由明确的休息／调养行动负责。
        }

        // ═══════════════════════════════════════════════════════════════
        // 移动（不耗 AP）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 移动到指定地点（不耗 AP，直接落地）。
        /// 注意：地点合法性由 UI 层校验（核心表 + 演示层扩展表），
        /// 本服务不做表校验，以免演示层扩展地点被核心冻结表拒绝。
        /// </summary>
        public static void Move(GameState st, string locId)
        {
            st.Player.Location = locId;
        }

        /// <summary>该地点是否可交易（外门 / 小镇）。</summary>
        public static bool CanTrade(string locId)
        {
            return locId == "xiaozhen" || locId == "qingxuan_outer";
        }

        // ═══════════════════════════════════════════════════════════════
        // 行动执行
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 执行每日行动（每次耗 1 AP）。
        /// AP 不足 / 条件不符（如非交易地点）→ 返回 null（零副作用）；
        /// 否则扣除 1 AP 并返回反馈文案（含掷骰结果与剩余行动数）。
        /// </summary>
        public static string Do(GameState st, string act, ContentDatabase db, IRng rng)
        {return Do(st,act,db,rng,out _);}
        public static string Do(GameState st, string act, ContentDatabase db, IRng rng,out CheckResult check)
        {
            check=null;
            if (ApLeft(st) <= 0) return null;

            string msg;
            switch (act)
            {
                case ActCultivate: msg = Cultivate(st, rng,out check); break;
                case ActExplore: msg = Explore(st, rng,out check); break;
                case ActGather: msg = Gather(st, rng,out check); break;
                case ActRest: msg = Rest(st); break;
                case ActTradeSell: msg = TradeSell(st); break;
                case ActTradeBuy: msg = TradeBuy(st); break;
                default: return null;
            }
            if (msg == null) return null;

            int left = ApLeft(st) - 1;
            st.Player.Flags[FlagAp] = new FlagValue(left);
            return msg + "（今日余 " + left + " 行动）";
        }

        // ── 各行动效果（只写既有字段）─────────────────────────────────

        /// <summary>修炼：d20 + 悟性 ≥ 16 入定有成（心境 +2 / 修为 +3），否则心浮气躁（心境 −1 / 修为 +1）。</summary>
        private static string Cultivate(GameState st, IRng rng,out CheckResult check)
        {
            int die = rng.RollDie(20);
            int wu = st.Player.Ability.WuXing;
            bool ok = die + wu >= 16;
            check=DailyCheck(die,wu,16,ok);
            st.Player.Mood = JsNum.Clamp(JsNum.R1(st.Player.Mood + (ok ? 2 : -1)), 0, 100);
            int gain = PathService.ScaleCultGain(ok ? 3 : 1, st);   // 修为增量（V1.2：资质影响修炼速率）
            AddCultProgress(st, gain);
            return ok
                ? "打坐吐纳，气随意走，略有进益（骰 " + die + "+" + wu + "，心境 +2，修为 +" + gain + "）"
                : "枯坐半日，心浮气躁（骰 " + die + "+" + wu + "，心境 −1，修为 +" + gain + "）";
        }

        /// <summary>探索：d20 + 神识 ≥ 14 有所发现（灵谷 ×2 或翠谷草 ×1），否则心境 −1。</summary>
        private static string Explore(GameState st, IRng rng,out CheckResult check)
        {
            int die = rng.RollDie(20);
            int shen = st.Player.Ability.ShenShi;
            check=DailyCheck(die,shen,14,die+shen>=14);
            if (die + shen < 14)
            {
                st.Player.Mood = JsNum.Clamp(JsNum.R1(st.Player.Mood - 1), 0, 100);
                return "四下搜寻，一无所获（骰 " + die + "+" + shen + "，心境 −1）";
            }
            if (rng.NextUnit() < 0.5)
            {
                AddRes(st, LingGu, 2);
                return "探得一处遗落物，拾得灵谷 ×2（骰 " + die + "+" + shen + "）";
            }
            AddItem(st, "cuigu_cao", 1);
            return "草木深处采得一株翠谷草（骰 " + die + "+" + shen + "）";
        }

        /// <summary>采集：灵田/后山 丰（+4），断剑崖 需判定（d20+根骨 ≥12 → +3，否则 +1），其余 +2。</summary>
        private static string Gather(GameState st, IRng rng,out CheckResult check)
        {
            check=null;
            string loc = st.Player.Location;
            int gain;
            string where;
            if (loc == "lingtian" || loc == "qingxuan_hou")
            {
                gain = 4;
                where = loc == "lingtian" ? "灵田" : "后山";
            }
            else if (loc == "duanjianya")
            {
                int die = rng.RollDie(20);
                int gen = st.Player.Ability.GenGu;
                bool ok = die + gen >= 12;
                check=DailyCheck(die,gen,12,ok);
                gain = ok ? 3 : 1;
                where = "断剑崖" + (ok ? "" : "（狼群环伺，仓促而归）");
            }
            else
            {
                gain = 2;
                where = "四下";
            }
            AddRes(st, LingGu, gain);
            return "在" + where + "收取灵谷 ×" + gain;
        }
        private static CheckResult DailyCheck(int die,int modifier,int dc,bool ok)
        {return new CheckResult{Dice="d20",Roll=die,DiceFaces=new[]{die},Modifier=modifier,Total=die+modifier,Dc=dc,Ok=ok,RollMode="普通"};}

        /// <summary>休息：心境 +3。</summary>
        private static string Rest(GameState st)
        {
            st.Player.Mood = JsNum.Clamp(JsNum.R1(st.Player.Mood + 3), 0, 100);
            CombatService.Recover(st);
            return "歇了一晌，神清气爽（心境 +3，战后伤势恢复）";
        }

        /// <summary>以谷换石：小镇 4:1，外门 5:1。谷不足或地点不符 → null。</summary>
        private static string TradeSell(GameState st)
        {
            if (!CanTrade(st.Player.Location)) return null;
            int rate = st.Player.Location == "xiaozhen" ? 4 : 5;
            int gu = Res(st, LingGu);
            if (gu < rate) return null;
            st.Player.Resources[LingGu] = gu - rate;
            AddRes(st, Stone, 1);
            return "以灵谷 " + rate + " 换灵石 1";
        }

        /// <summary>以石换谷：仅小镇，1 石 = 4 谷。石不足或地点不符 → null。</summary>
        private static string TradeBuy(GameState st)
        {
            if (st.Player.Location != "xiaozhen") return null;
            int stone = Res(st, Stone);
            if (stone < 1) return null;
            st.Player.Resources[Stone] = stone - 1;
            AddRes(st, LingGu, 4);
            return "以灵石 1 换灵谷 4";
        }

        // ── 字段小工具 ────────────────────────────────────────────────

        private static int Res(GameState st, string key)
        {
            int v;
            return st.Player.Resources.TryGetValue(key, out v) ? v : 0;
        }

        private static void AddRes(GameState st, string key, int delta)
        {
            st.Player.Resources[key] = Res(st, key) + delta;
        }

        private static void AddItem(GameState st, string itemId, int n)
        {
            int v;
            st.Player.Items.TryGetValue(itemId, out v);
            st.Player.Items[itemId] = v + n;
        }
    }
}
