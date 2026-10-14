using System;
using WenxinMirror.Core;

namespace WenxinMirror.Save
{
    /// <summary>
    /// 保存 / 读取结果（迁移规格 §4.9 输出 SaveResult{ Status, Reason }）。
    /// 对应 JS { status:"success"|"blocked", reason }。
    /// </summary>
    [Serializable]
    public sealed class SaveResult
    {
        public ResultStatus Status;
        public string Reason;
    }

    /// <summary>档位元数据（对应 JS slotInfo）：只读展示，不加载。</summary>
    [Serializable]
    public sealed class SlotMeta
    {
        public string SaveVersion;
        public string SavedAt;
    }

    /// <summary>
    /// 存档只读检查结果（对应 JS inspectSlot / F-3）。只读，不写档、不改当前世界。
    /// </summary>
    [Serializable]
    public sealed class SaveInspectResult
    {
        public ResultStatus Status;
        public string Summary;
        public string Reason;
    }
}
