using System;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 与 JS 逐位对齐的数值工具（迁移规格 §8.2 / D9）。
    ///
    /// 【最高优先级隐患】JS Math.round 对 .5 一律向上取整（Math.round(-0.5) === -0），
    /// 而 C# Math.Round 默认是银行家舍入（ToEven）。直接使用 Math.Round 会让
    /// r1() 在大量中间量上产生 ±0.1 偏差，最终导致长期模拟快照哈希分叉。
    ///
    /// 因此：本工程禁止使用 Math.Round 默认重载，一律走本类。
    /// 全链路使用 double（D8），不使用 float / decimal。
    /// </summary>
    public static class JsNum
    {
        /// <summary>
        /// 对应 JS 的 r1(v)。等价于 JS Math.round(v * 10) / 10 —— 对全部实数成立。
        /// </summary>
        public static double R1(double v)
        {
            return Math.Floor(v * 10d + 0.5d) / 10d;
        }

        /// <summary>
        /// 对应 JS 的 Math.round(v)，返回整数（用于 conflicted 写入、C 显示等场景）。
        /// </summary>
        public static int RoundHalfUp(double v)
        {
            return (int)Math.Floor(v + 0.5d);
        }

        /// <summary>对应 JS 手写 clamp(v, lo, hi)。本工程 lo &lt; hi 恒成立。</summary>
        public static double Clamp(double v, double lo, double hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        /// <summary>整数版 clamp。</summary>
        public static int Clamp(int v, int lo, int hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        /// <summary>
        /// 数值的 JS 侧字符串表示（快照比对用）。JS 的 Number→String 是最短往返表示，
        /// 与 C# "R" 在常规取值域内一致（科学计数法阈值不同，游戏取值域不涉及）。
        /// JS 的 String(-0) === "0"，而 C# 的 (-0.0).ToString("R") 为 "-0"，故零一律归一为 "0"。
        /// </summary>
        public static string ToJsString(double v)
        {
            if (v == 0d) return "0";
            return v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
