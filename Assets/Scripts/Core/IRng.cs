using System;
using System.Collections.Generic;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 唯一随机源（迁移规格 §4.7 / 铁律⑫）。
    /// RNG 状态不入档；禁止在其它任何地方调用 UnityEngine.Random。
    ///
    /// 说明（接口归属澄清，不改变任何行为）：
    /// 骰式解析（NdM）属于 DiceSystem 的职责（§4.7），因此 IRng 只暴露
    /// 纯随机源原语 NextUnit / RollDie；Roll / RollCheck 由 DiceSystem 提供，
    /// 两者都只依赖 NextUnit，随机序列与 JS 完全一致。
    /// </summary>
    public interface IRng
    {
        /// <summary>对应 JS Math.random()：返回 [0, 1) 的 double。</summary>
        double NextUnit();

        /// <summary>对应 JS rollDie(sides) = 1 + floor(random() * sides)。</summary>
        int RollDie(int sides);
    }

    /// <summary>骰式表达式，支持 "d20" 与 "2d6" 两种形态。</summary>
    public readonly struct RollExpr
    {
        public readonly int Count;
        public readonly int Sides;

        public RollExpr(int count, int sides)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            if (sides < 1) throw new ArgumentOutOfRangeException(nameof(sides));
            Count = count;
            Sides = sides;
        }

        /// <summary>
        /// 解析 "NdM" / "dM"；与冻结件 rollCheck 的解析口径一致。
        /// 正则 /^(\d*)d(\d+)$/：n 缺省 1；不匹配返回 null（rollCheck 据此返回 0）。
        /// </summary>
        public static RollExpr? Parse(string expr)
        {
            if (string.IsNullOrEmpty(expr)) return null;
            // 与冻结件 rollCheck 同口径：匹配 "NdM" 或 "dM"
            int d = expr.IndexOf('d');
            if (d < 0 || d == expr.Length - 1) return null;
            string head = d == 0 ? null : expr.Substring(0, d);
            string tail = expr.Substring(d + 1);
            int count = 1;
            if (head != null)
            {
                // JS ^(\d*) 允许空串=缺省；非数字字符则不匹配
                for (int i = 0; i < head.Length; i++)
                    if (head[i] < '0' || head[i] > '9') return null;
                if (head.Length > 0) count = int.Parse(head, System.Globalization.CultureInfo.InvariantCulture);
            }
            int sides;
            for (int i = 0; i < tail.Length; i++)
                if (tail[i] < '0' || tail[i] > '9') return null;
            if (!int.TryParse(tail, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out sides)) return null;
            if (count < 1 || sides < 1) return null;   // JS "0d20" 由 RollCheck 直接返回 0，不构造 RollExpr
            return new RollExpr(count, sides);
        }

        public override string ToString()
        {
            return Count + "d" + Sides;
        }
    }

    /// <summary>骰子结果结构。对应冻结件的 rollCheck 返回值。</summary>
    public sealed class RollResult
    {
        public string Expr;
        public List<int> Rolls = new List<int>();
        public int Total;
    }
}
