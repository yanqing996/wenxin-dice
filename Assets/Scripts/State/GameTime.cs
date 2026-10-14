using System;
using System.Text.Json.Serialization;

namespace WenxinMirror.State
{
    /// <summary>
    /// 世界时间，对应冻结件 S.world.time { year, month, day }（迁移规格 §3.3 / 映射表 #14、D3）。
    /// 值语义 struct，由 WorldTimeSystem 的纯函数推进（ToDays / AddDays / AdvanceOneDay）。
    /// </summary>
    public readonly struct GameTime : IEquatable<GameTime>
    {
        public readonly int Year;
        public readonly int Month;
        public readonly int Day;

        [JsonConstructor]
        public GameTime(int year, int month, int day)
        {
            Year = year;
            Month = month;
            Day = day;
        }

        public bool Equals(GameTime other)
        {
            return Year == other.Year && Month == other.Month && Day == other.Day;
        }

        public override bool Equals(object obj)
        {
            return obj is GameTime other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Year, Month, Day);
        }

        /// <summary>显示串，与冻结件 `${year}年${month}月${day}日` 一致（表示层文案，不参与数值比对）。</summary>
        public override string ToString()
        {
            return Year + "年" + Month + "月" + Day + "日";
        }
    }
}
