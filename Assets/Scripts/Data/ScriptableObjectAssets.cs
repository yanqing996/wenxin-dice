using System;
using System.Collections.Generic;
using UnityEngine;
using WenxinMirror.Core;

namespace WenxinMirror.Data
{
    // 本文件：唯一允许 using UnityEngine 的数据外壳（迁移规格 §6.1 / D4）。
    // 均为 ScriptableObject 包装 POCO，对应「SO 编辑 + 规范化 JSON 比对」双形态。
    // Parity 测试工程会排除本文件。

    /// <summary>PrototypeConfig 的 SO 外壳（CFG）。</summary>
    public sealed class PrototypeConfigAsset : ScriptableObject
    {
        public PrototypeConfig Value;
    }

    /// <summary>单条事件定义的 SO 外壳（Data/Events/*.asset）。</summary>
    public sealed class EventDefinitionAsset : ScriptableObject
    {
        public EventDefinition Value;
    }

    /// <summary>境界表 SO 外壳（有序）。</summary>
    public sealed class RealmTableAsset : ScriptableObject
    {
        public List<RealmDefinition> Value = new List<RealmDefinition>();
    }

    /// <summary>资源表 SO 外壳。</summary>
    public sealed class ResourceTableAsset : ScriptableObject
    {
        public List<ResourceDef> Value = new List<ResourceDef>();
    }

    /// <summary>物品表 SO 外壳。</summary>
    public sealed class ItemTableAsset : ScriptableObject
    {
        public List<ItemDef> Value = new List<ItemDef>();
    }

    /// <summary>地点表 SO 外壳。</summary>
    public sealed class LocationTableAsset : ScriptableObject
    {
        public List<LocationDef> Value = new List<LocationDef>();
    }

    /// <summary>NPC 初始数据表 SO 外壳（列表顺序即插入序，D1）。</summary>
    public sealed class NpcInitTableAsset : ScriptableObject
    {
        public List<NpcInitData> Value = new List<NpcInitData>();
    }

    /// <summary>玩家初始配置 SO 外壳（PLAYER_INIT）。</summary>
    public sealed class PlayerInitAsset : ScriptableObject
    {
        public PlayerInitConfig Value;
    }

    /// <summary>内容库总装 SO 外壳，聚合以上全部内容表。</summary>
    public sealed class ContentDatabaseAsset : ScriptableObject
    {
        public PrototypeConfigAsset Config;
        public List<EventDefinitionAsset> Events = new List<EventDefinitionAsset>();
        public List<EventDefinitionAsset> Quiz = new List<EventDefinitionAsset>();
        public RealmTableAsset Realms;
        public ResourceTableAsset Resources;
        public ItemTableAsset Items;
        public LocationTableAsset Locations;
        public NpcInitTableAsset NpcInit;
        public PlayerInitAsset PlayerInit;
    }
}
