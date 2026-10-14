using System;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 验收用 LCG 随机源，逐位复刻验收门禁
    /// `.trae/skills/freeze-parity-check/scripts/freeze-parity.js` 第 47 行。
    ///
    ///   state = seed                                  // 默认 12345；玩家全流程 987654；v0.4 结局 555
    ///   next()  { state = (state * 1103515245 + 12345) % 2147483648; return state / 2147483648 }
    ///   rollDie(sides) = 1 + floor(next() * sides)
    ///
    /// 【与迁移规格 §9.2.1 的已裁定偏差 —— 禁止改回 long 精确算】
    /// 规格 §9.2.1 建议「state 用 long，乘积 &lt; 2^62 不溢出」；但实测（node 探针 8 步比对）表明
    /// 门禁脚本是 JS double 算术：state 最大接近 2^31，乘 1103515245 后约 2.4e18 已超 2^53，
    /// double 丢精度后从第 2 项起与 long 精确算永久分叉：
    ///     double：0.6551540484651923, 0.30481433868408203, 0.6324834823608398, ...
    ///     long  ：0.6551540484651923, 0.30481432331725955, 0.6749606337398291, ...
    /// 规格总原则是「任何 C# 行为与冻结件不一致，一律以冻结件为准」，且历史上全部期望哈希
    /// （7DBCACC36DF4 / BF26981F85C8 / B237E7CA3CA0）都由该门禁脚本产出，故此处必须复刻
    /// double 舍入才能逐位一致。求值顺序（先乘 → 加 → 取模）也不得重排。
    /// </summary>
    public sealed class LcgRng : IRng
    {
        public const long DefaultSeed = 12345L;
        public const long PlayerFullRunSeed = 987654L;
        public const long V04EndingSeed = 555L;

        private const double Multiplier = 1103515245d;
        private const double Increment = 12345d;
        private const double Modulus = 2147483648d;

        private double _state;

        public LcgRng(long seed = DefaultSeed)
        {
            _state = (double)seed;
        }

        /// <summary>当前内部状态（诊断用；不参与存档）。恒为 [0, 2^31) 内的整数值 double。</summary>
        public double State
        {
            get { return _state; }
        }

        public double NextUnit()
        {
            _state = (_state * Multiplier + Increment) % Modulus;
            return _state / Modulus;
        }

        public int RollDie(int sides)
        {
            return 1 + (int)Math.Floor(NextUnit() * sides);
        }
    }
}
