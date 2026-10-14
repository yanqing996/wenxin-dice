using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using WenxinMirror.State;

namespace WenxinMirror.Save
{
    /// <summary>
    /// 存档顶层封装（迁移规格 §2.2 Save/Load / 映射表 #18）。
    /// 与运行时对象分离：serializeWorld() → { saveVersion, savedAt, S(剔除 world.actors), NPCS, LOG }。
    /// 铁律⑪：actors 只序列化一份（NPCS 一处）；铁律⑫：无任何 RNG 字段。
    /// 顶层键名与冻结件 JS 一致（S / NPCS / LOG 大写），其余走 camelCase。
    /// </summary>
    [Serializable]
    public sealed class SaveEnvelope
    {
        public string SaveVersion;      // 对应 SAVE_VERSION（JS "0.6-E.1"，映射关系见 §9.5 门禁 4）
        public string SavedAt;          // 人类可读展示串，不参与加载（允许表示层差异）

        [JsonPropertyName("S")]
        public SaveDto S;

        /// <summary>NPC 列表，顺序 = 插入序（D1）；不用 Dictionary 枚举序（§8.4）。</summary>
        [JsonPropertyName("NPCS")]
        public List<NpcEntry> Npcs = new List<NpcEntry>();

        [JsonPropertyName("LOG")]
        public List<string> Log = new List<string>();   // 人类可读日志，不参与等价比对
    }

    /// <summary>NPCS 的一项（id + 运行时快照 DTO）。</summary>
    [Serializable]
    public sealed class NpcEntry
    {
        public string Id;
        public NpcDto Npc;
    }

    /// <summary>存档版本号（= 冻结件 SAVE_VERSION = "0.6-E.1"）。版本不符一律 blocked。</summary>
    public static class SaveVersionConst
    {
        public const string Current = "0.6-E.1";
    }
}
