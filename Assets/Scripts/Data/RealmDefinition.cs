using System;

namespace WenxinMirror.Data
{
    /// <summary>
    /// 境界定义（迁移规格 §5.2 REALMS / 映射表 #17、§8.9）。
    /// REALMS 是有序数组（从低到高），由 RealmTable 有序持有；禁止用字典迭代序推断境界（铁律⑩）。
    /// </summary>
    [Serializable]
    public sealed class RealmDefinition
    {
        public string Id;
        public string Name;
        public int? MaxLevel;    // null = 无层级境界
        public string Next;      // 下一境界 id；null = 不可再突破
        public int? Gate;        // 突破门槛层数；null = 不可突破
        public string BreakName; // 突破后的境界名（如 "筑基"）
    }
}
