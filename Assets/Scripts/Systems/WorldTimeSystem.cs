using System;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// WorldTimeSystem（迁移规格 §4.4，对应 JS daysBetween / toDays / addDays）。
    /// 职责：绝对日计数、日期加天、单日推进（含月/年进位）。
    /// 输入：GameTime、天数、PrototypeConfig.time。
    /// 输出：新 GameTime / int absDay。
    /// 可改状态：仅 World.Time（经 AdvanceOneDay）。
    /// 禁改状态：其余一切。
    /// 依赖：PrototypeConfig.time（30 天/月、12 月/年、360 天/年）。
    /// 约束（§8.8）：ToDays 为 year*360+(month-1)*30+day（1 基）；
    ///               AddDays 进位条件必须是 d &gt; daysPerMonth（严格大于）。
    /// </summary>
    public sealed class WorldTimeSystem
    {
        /// <summary>绝对日计数（= JS toDays）：year*daysPerYear + (month-1)*daysPerMonth + day（1 基）。</summary>
        public int ToDays(GameTime t, PrototypeConfig config)
        {
            TimeConfig c = config.Time;
            return t.Year * c.DaysPerYear + (t.Month - 1) * c.DaysPerMonth + t.Day;
        }

        /// <summary>
        /// 加 N 天（= JS addDays，冻结件 L964-974，逐行对照）：
        ///   let d = time.day + days, m = time.month, y = time.year;
        ///   while (d &gt; CFG.time.daysPerMonth) { d -= CFG.time.daysPerMonth; m++; if (m &gt; monthsPerYear) { m = 1; y++; } }
        ///   return { year:y, month:m, day:d };
        /// 进位条件必须是 d &gt; daysPerMonth（严格大于，允许 d == daysPerMonth）。
        /// </summary>
        public GameTime AddDays(GameTime t, int days, PrototypeConfig config)
        {
            TimeConfig c = config.Time;
            int d = t.Day + days;
            int m = t.Month;
            int y = t.Year;
            while (d > c.DaysPerMonth)
            {
                d -= c.DaysPerMonth;
                m++;
                if (m > c.MonthsPerYear) { m = 1; y++; }
            }
            return new GameTime(y, m, d);
        }

        /// <summary>
        /// 单日推进（= JS worldTick 阶段①，冻结件 L838-841，逐行对照）：
        ///   time.day++; if (time.day &gt; daysPerMonth) { day = 1; month++; if (month &gt; monthsPerYear) { month = 1; year++; } }
        /// 与 AddDays(t, 1) 逐位等价（day ∈ 1..daysPerMonth ⇒ day+1 ∈ 2..daysPerMonth+1，至多一次进位）。
        /// </summary>
        public GameTime AdvanceOneDay(GameTime t, PrototypeConfig config)
        {
            return AddDays(t, 1, config);
        }

        /// <summary>两时间点相差天数（= JS daysBetween）：toDays(t2)-toDays(t1)，下界 0。</summary>
        public int DaysBetween(GameTime t1, GameTime t2, PrototypeConfig config)
        {
            int d1 = ToDays(t1, config);
            int d2 = ToDays(t2, config);
            return d2 - d1 > 0 ? d2 - d1 : 0;
        }
    }
}
