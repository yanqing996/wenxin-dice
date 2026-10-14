using System;

namespace WenxinMirror.State
{
    /// <summary>变体值类型标记（对应冻结件 S.player.flags 的任意值）。</summary>
    public enum FlagKind
    {
        Bool = 0,
        Int = 1,
        Double = 2,
        String = 3
    }

    /// <summary>
    /// 变体值，对应冻结件 S.player.flags 中的任意值（迁移规格 §2.1 #22：`Dictionary&lt;string, FlagValue&gt;`）。
    /// 提供从 bool/int/double/string 构造与取值；替代 JS 的动态类型字段。
    /// 纯数据容器，无业务方法。
    /// </summary>
    public sealed class FlagValue
    {
        public readonly FlagKind Kind;

        private readonly bool _b;
        private readonly int _i;
        private readonly double _d;
        private readonly string _s;

        public FlagValue(bool v) { Kind = FlagKind.Bool; _b = v; }
        public FlagValue(int v) { Kind = FlagKind.Int; _i = v; }
        public FlagValue(double v) { Kind = FlagKind.Double; _d = v; }
        public FlagValue(string v) { Kind = FlagKind.String; _s = v; }

        public bool IsBool { get { return Kind == FlagKind.Bool; } }
        public bool IsInt { get { return Kind == FlagKind.Int; } }
        public bool IsDouble { get { return Kind == FlagKind.Double; } }
        public bool IsString { get { return Kind == FlagKind.String; } }

        public bool AsBool()
        {
            if (Kind != FlagKind.Bool) throw new InvalidCastException("FlagValue 不是 bool");
            return _b;
        }

        public int AsInt()
        {
            if (Kind != FlagKind.Int) throw new InvalidCastException("FlagValue 不是 int");
            return _i;
        }

        public double AsDouble()
        {
            if (Kind != FlagKind.Double) throw new InvalidCastException("FlagValue 不是 double");
            return _d;
        }

        public string AsString()
        {
            if (Kind != FlagKind.String) throw new InvalidCastException("FlagValue 不是 string");
            return _s;
        }
    }
}
