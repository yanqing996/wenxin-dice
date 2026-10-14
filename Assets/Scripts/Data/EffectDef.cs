using System;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Data
{
    /// <summary>
    /// 效果定义（§5.2 / 映射表 #19、#20）。kind 分派走 IEffectApplier 注册表（D5），不在系统内 switch。
    /// 按 kind 取用对应字段：
    ///   evidence    → Axis / Dir / W
    ///   flag        → Key / Value
    ///   mood        → Delta
    ///   resource    → Key / Delta
    ///   item        → Id / Delta
    ///   location    → Id
    ///   cultivation → Delta
    ///   realm       → Id
    /// Delta 统一用 double（全链路 double，D8；JS 数值无 int/double 之分）。
    /// </summary>
    [Serializable]
    public sealed class EffectDef
    {
        public EffectKind Kind;

        // evidence
        public PersonalityAxis Axis;
        public int Dir;
        public double W;

        // flag
        public string Key;
        public FlagValue Value;

        // mood / resource / item / cultivation
        public double Delta;

        // item / location / realm
        public string Id;
    }
}
