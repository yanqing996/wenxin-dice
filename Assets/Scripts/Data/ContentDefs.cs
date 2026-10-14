using System;

namespace WenxinMirror.Data
{
    // 本文件：资源 / 物品 / 地点纯数据表（迁移规格 §5.2 RESOURCES/ITEMS/LOCATIONS / 映射表 #27）。
    // 新增一行数据 ≠ 改代码。纯 [Serializable] POCO，无 UnityEngine 依赖。

    /// <summary>资源定义（RESOURCES 一行）。</summary>
    [Serializable]
    public sealed class ResourceDef
    {
        public string Id;
        public string Name;
        public string Unit;
        public string Desc;
    }

    /// <summary>物品定义（ITEMS 一行）。</summary>
    [Serializable]
    public sealed class ItemDef
    {
        public string Id;
        public string Name;
        public bool Stackable;
        public string Desc;
    }

    /// <summary>地点定义（LOCATIONS 一行）。</summary>
    [Serializable]
    public sealed class LocationDef
    {
        public string Id;
        public string Name;
        public string Type;
        public string Desc;
    }
}
