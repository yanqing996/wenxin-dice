using System;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 正式运行用随机源（包装 UnityEngine.Random）。
    ///
    /// 依赖 UnityEngine，**不参与** 独立 .NET Parity 测试工程（Tests/Parity 会排除本文件）。
    /// 验收一律使用 LcgRng；本类只用于正式游戏运行。
    /// </summary>
    public sealed class UnityRandomRng : IRng
    {
        public double NextUnit()
        {
            return (double)UnityEngine.Random.value;
        }

        public int RollDie(int sides)
        {
            return 1 + (int)Math.Floor(NextUnit() * sides);
        }
    }
}
