using System;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// V1.2 演示层「心 · 体 · 名」外挂（非冻结核心）。
    /// 全部状态走既有 Player.Flags 通道 → 零存档 schema 变更、零 Parity 影响。
    ///
    /// 三条互不干扰的线：
    ///   ① 心境层次（凡心→定心→明心→澄心→道心）+ 阅历：与「境界」解耦的「心」线；
    ///   ② 资质：由灵根品阶派生，只影响修炼速率（**不进**冻结突破评分公式）；
    ///   ③ 名声：为人处世的外界评价（演示层展示，**允许**与人格三轴背离）。
    ///
    /// 本类不引用 UnityEngine，不触碰人格 / Memory / Relationship / WorldTick / 突破公式。
    /// </summary>
    public static class PathService
    {
        // ═══════════════════════════════════════════════════════════════
        // ① 心境层次 · 阅历
        // 与「境界」是两条独立的进阶线：心境只由阅历推动，不需要修为。
        // ═══════════════════════════════════════════════════════════════

        public const string FlagExp = "experience";     // 阅历
        public const string FlagMind = "mind_stage";    // 心境层次 1..5

        /// <summary>各层次所需累计阅历（索引 = 层次 - 1）。</summary>
        public static readonly int[] MindThresholds = { 0, 12, 30, 60, 100 };

        private static readonly string[] MindNames = { "凡心", "定心", "明心", "澄心", "道心" };

        public const int MindMax = 5;

        /// <summary>当前阅历（无记录 = 0）。</summary>
        public static int Experience(GameState st)
        {
            int v;
            return IntFlag(st, FlagExp, out v) ? v : 0;
        }

        /// <summary>当前心境层次 1..5（无记录 = 1 凡心）。</summary>
        public static int MindStage(GameState st)
        {
            int v;
            int s = IntFlag(st, FlagMind, out v) ? v : 1;
            if (s < 1) s = 1;
            if (s > MindMax) s = MindMax;
            return s;
        }

        /// <summary>层次名（1 凡心 … 5 道心）。</summary>
        public static string MindName(int stage)
        {
            int i = stage - 1;
            if (i < 0) i = 0;
            if (i >= MindNames.Length) i = MindNames.Length - 1;
            return MindNames[i];
        }

        /// <summary>当前心境层次全称（「明心（第 3 阶）」）。</summary>
        public static string MindStageName(GameState st)
        {
            int s = MindStage(st);
            return MindName(s) + "（第 " + s + " 阶）";
        }

        /// <summary>距下一层次还需的阅历（已至最高层次 → 0）。</summary>
        public static int ExpToNext(GameState st)
        {
            int s = MindStage(st);
            if (s >= MindMax) return 0;
            int need = MindThresholds[s];
            int have = Experience(st);
            return need > have ? need - have : 0;
        }

        /// <summary>
        /// 阅历 +n（日常行止 / 情境问心 / 剧情节点皆可调用）。
        /// 跨越层次阈值 → 层次 +1，返回提示语；否则返回 null。
        /// </summary>
        public static string AddExperience(GameState st, int n)
        {
            if (st == null || st.Player == null || n == 0) return null;
            int exp = Experience(st) + n;
            if (exp < 0) exp = 0;
            st.Player.Flags[FlagExp] = new FlagValue(exp);

            int s = MindStage(st);
            int ns = s;
            while (ns < MindMax && exp >= MindThresholds[ns]) ns++;
            if (ns == s) return null;

            st.Player.Flags[FlagMind] = new FlagValue(ns);
            return "心境有所进境——「" + MindName(ns) + "」（第 " + ns + " 阶）";
        }

        // ═══════════════════════════════════════════════════════════════
        // ② 资质
        // 来源：Flags 覆盖优先，否则由先天灵根品阶派生。
        // 作用面只限「修炼速率」——突破判定仍完全由冻结公式决定。
        // ═══════════════════════════════════════════════════════════════

        public const string FlagAptitude = "aptitude";

        /// <summary>资质 1..9（下品 3 / 中品 5 / 上品 8）。</summary>
        public static int Aptitude(GameState st)
        {
            int v;
            if (IntFlag(st, FlagAptitude, out v)) return Clamp1To9(v);

            string root = (st != null && st.Player != null && st.Player.InnateTraits != null)
                ? st.Player.InnateTraits.SpiritRoot : null;
            if (!string.IsNullOrEmpty(root))
            {
                if (root.Contains("上品") || root.Contains("天灵")) return 8;
                if (root.Contains("下品") || root.Contains("废")) return 3;
            }
            return 5;
        }

        /// <summary>资质品阶文案（上品 / 中上 / 中品 / 中下 / 下品）。</summary>
        public static string AptitudeGrade(GameState st)
        {
            int a = Aptitude(st);
            if (a >= 8) return "上品";
            if (a >= 6) return "中上";
            if (a >= 4) return "中品";
            if (a >= 2) return "中下";
            return "下品";
        }

        /// <summary>修炼速率系数（基准 1.0；资质 1→0.6，资质 9→1.4）。</summary>
        public static double CultSpeed(GameState st)
        {
            double k = 1.0 + (Aptitude(st) - 5) * 0.1;
            if (k < 0.6) k = 0.6;
            if (k > 1.4) k = 1.4;
            return k;
        }

        /// <summary>按资质折算修炼所得修为（向下取整后至少为 1）。</summary>
        public static int ScaleCultGain(int baseGain, GameState st)
        {
            int v = (int)Math.Floor(baseGain * CultSpeed(st) + 0.5);
            return v < 1 ? 1 : v;
        }

        // ═══════════════════════════════════════════════════════════════
        // ③ 名声
        // 世人评价：由「为人处世」的可见行为累积，允许与人格三轴背离
        // （内心慈悲却行事狠厉者，名声自会不同）。
        // ═══════════════════════════════════════════════════════════════

        public const string FlagFame = "fame";

        public static int Fame(GameState st)
        {
            int v;
            return IntFlag(st, FlagFame, out v) ? v : 0;
        }

        /// <summary>名声增减（就地夹取到 [−100, 100]）。</summary>
        public static void AddFame(GameState st, int n)
        {
            if (st == null || st.Player == null || n == 0) return;
            int v = Fame(st) + n;
            if (v < -100) v = -100;
            if (v > 100) v = 100;
            st.Player.Flags[FlagFame] = new FlagValue(v);
        }

        /// <summary>名声文案。</summary>
        public static string FameLabel(GameState st)
        {
            int f = Fame(st);
            if (f >= 60) return "声名远播";
            if (f >= 25) return "小有名气";
            if (f >= 5) return "略有口碑";
            if (f > -5) return "默默无闻";
            if (f > -25) return "略有非议";
            if (f > -60) return "声名狼藉";
            return "人人避之";
        }

        // ── 小工具 ────────────────────────────────────────────────────

        private static bool IntFlag(GameState st, string key, out int value)
        {
            value = 0;
            if (st == null || st.Player == null || st.Player.Flags == null) return false;
            FlagValue f;
            if (!st.Player.Flags.TryGetValue(key, out f) || f == null || !f.IsInt) return false;
            value = f.AsInt();
            return true;
        }

        private static int Clamp1To9(int v)
        {
            if (v < 1) return 1;
            if (v > 9) return 9;
            return v;
        }
    }
}