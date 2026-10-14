using System;
using System.Globalization;
using WenxinMirror.Core;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// DiceSystem（迁移规格 §4.7，对应 JS rollDie / rollCheck）。
    /// 职责：唯一随机源入口；解析 NdM 表达式；骰子结果结构。
    /// 输入：IRng、骰式字符串（"d20"/"2d6"/"d100"）、sides。
    /// 输出：RollResult{ Expr, Rolls[], Total }。
    /// 可改状态：自身 RNG 状态（在传入的 IRng 上推进）。
    /// 禁改状态：一切世界状态；不得修改 attitude/willingness（骰子只影响 tone 与判定结果）。
    /// 依赖：IRng（接口归属澄清见 Core/IRng.cs 注释）。
    /// 约束：RNG 状态不入档（铁律⑫）；正式实现用 UnityRandomRng，验收用 LcgRng。
    /// </summary>
    public sealed class DiceSystem
    {
        public sealed class D20Roll
        {
            public int[] Faces;
            public int Selected;
            public string Mode;
        }
        /// <summary>普通检定专用；不改变NdM求和，优势与劣势同时存在时抵消。</summary>
        public static D20Roll RollD20(IRng rng,bool advantage,bool disadvantage)
        {
            if(rng==null)throw new ArgumentNullException(nameof(rng));
            int first=rng.RollDie(20);
            if(advantage==disadvantage)return new D20Roll {Faces=new[]{first},Selected=first,Mode="普通"};
            int second=rng.RollDie(20);
            return new D20Roll {Faces=new[]{first,second},Selected=advantage?Math.Max(first,second):Math.Min(first,second),Mode=advantage?"优势":"劣势"};
        }
        /// <summary>对应 JS rollDie(sides) = 1 + floor(random()*sides)。sides&lt;1 时 JS 不会调用，此处守卫返回 0。</summary>
        public int RollDie(IRng rng, int sides)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (sides < 1) return 0;
            return rng.RollDie(sides);
        }

        /// <summary>滚一次骰式（如 Roll(new RollExpr(2,6))）；解析失败返回 Total=0。</summary>
        public RollResult Roll(IRng rng, RollExpr? expr)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var res = new RollResult { Expr = expr.HasValue ? expr.Value.ToString() : "" };
            if (!expr.HasValue) { res.Total = 0; return res; }
            RollExpr e = expr.Value;
            for (int i = 0; i < e.Count; i++) res.Rolls.Add(rng.RollDie(e.Sides));
            int total = 0;
            for (int i = 0; i < res.Rolls.Count; i++) total += res.Rolls[i];
            res.Total = total;
            return res;
        }

        /// <summary>
        /// 对应 JS rollCheck(expr)：正则 /^(\d*)d(\d+)$/，n 缺省=1，循环 n 次 rollDie 求和，不匹配返回 0。
        /// 与冻结件 L673-681 逐行对齐。
        /// </summary>
        public int RollCheck(IRng rng, string expr)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (string.IsNullOrEmpty(expr)) return 0;

            // /^(\d*)d(\d+)$/：head 可空（缺省=1），tail 必须全数字且非空
            int d = expr.IndexOf('d');
            if (d < 0 || d == expr.Length - 1) return 0;
            string head = d == 0 ? "" : expr.Substring(0, d);
            string tail = expr.Substring(d + 1);

            int n = 1;
            if (head.Length > 0)
            {
                for (int i = 0; i < head.Length; i++)
                    if (head[i] < '0' || head[i] > '9') return 0;
                n = int.Parse(head, CultureInfo.InvariantCulture);
            }
            for (int i = 0; i < tail.Length; i++)
                if (tail[i] < '0' || tail[i] > '9') return 0;
            int sides;
            if (!int.TryParse(tail, NumberStyles.None, CultureInfo.InvariantCulture, out sides)) return 0;

            int s = 0;
            for (int i = 0; i < n; i++) s += rng.RollDie(sides);
            return s;
        }
    }
}
