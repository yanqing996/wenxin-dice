using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Data
{
    /// <summary>
    /// 规范化 JSON 导入 / 导出（迁移规格 §5.1 D4「SO 编辑 + 规范化 JSON 比对」双形态 / §9.2 阶段 A）。
    ///
    /// 规范化形态（与 JS 探针导出的 fixtures/content-export.json 逐字节比对）：
    ///   ① 顶层键固定为 axes/config/events/items/locations/npcs/playerInit/quiz/realms/resources；
    ///   ② 对象键一律按 ordinal（UTF-16 code unit）升序，数组保序；
    ///   ③ 数字走最短往返表示（JS JSON.stringify 与 .NET 对 double 均为最短往返）；
    ///   ④ 缩进 2 空格、非 ASCII 不转义（UnsafeRelaxedJsonEscaping）；
    ///   ⑤ 末尾补一个换行。
    /// 全链路 double（D8），POCO 字段名经 camelCase 命名策略得到资产键名。
    /// </summary>
    public static class JsonContentImporter
    {
        /// <summary>从规范化 JSON 导入全部内容表，产出只读 ContentDatabase（与 Export 往返一致）。</summary>
        public static ContentDatabase Import(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));

            JsonNode root = JsonNode.Parse(json, null, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            if (root == null) throw new JsonException("内容 JSON 为空");
            if (!(root is JsonObject)) throw new JsonException("内容 JSON 顶层应为对象");

            return new ContentDatabase(
                Child<List<EventDefinition>>(root, "events"),
                Child<List<EventDefinition>>(root, "quiz"),
                Child<List<RealmDefinition>>(root, "realms"),
                Child<List<ResourceDef>>(root, "resources"),
                Child<List<ItemDef>>(root, "items"),
                Child<List<LocationDef>>(root, "locations"),
                Child<PlayerInitConfig>(root, "playerInit"),
                Child<List<NpcInitData>>(root, "npcs"),
                Child<PrototypeConfig>(root, "config"));
        }

        /// <summary>把内容表导出为规范化 JSON（键序固定，供与 JS 导出逐字节比对）。</summary>
        public static string Export(ContentDatabase content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));

            var axes = new JsonArray();
            foreach (string axis in JsNames.AxisOrder) axes.Add((JsonNode)axis);

            var root = new JsonObject();
            root["axes"] = axes;
            root["config"] = Node(content.Config);
            root["events"] = Node(content.Events);
            root["items"] = Node(content.Items);
            root["locations"] = Node(content.Locations);
            root["npcs"] = Node(content.NpcInit);
            root["playerInit"] = Node(content.PlayerInit);
            root["quiz"] = Node(content.Quiz);
            root["realms"] = Node(content.Realms);
            root["resources"] = Node(content.Resources);

            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
            {
                Indented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }))
            {
                WriteCanonical(writer, root);
            }

            // Utf8JsonWriter 缩进换行取 Environment.NewLine（Windows 为 CRLF），
            // 而 JS JSON.stringify 恒为 LF。此处统一为 LF：字符串字面量内的换行已被 writer
            // 转义为 \n 两个字符，故原文中不可能出现裸 CRLF，替换只作用于缩进换行。
            string text = Encoding.UTF8.GetString(buffer.WrittenSpan).Replace("\r\n", "\n");
            return text + "\n";
        }

        private static T Child<T>(JsonNode root, string key)
        {
            JsonNode node = root[key];
            if (node == null) throw new JsonException("内容 JSON 缺少字段：" + key);
            T value = node.Deserialize<T>(ContentDatabase.JsonOptions);
            if (value == null) throw new JsonException("内容 JSON 字段反序列化为空：" + key);
            return value;
        }

        private static JsonNode Node(object value)
        {
            return JsonSerializer.SerializeToNode(value, ContentDatabase.JsonOptions);
        }

        /// <summary>
        /// 规范化写出：对象键排序后重写（JSON null 走 WriteNullValue，不经 JsonObject 索引器）。
        /// </summary>
        private static void WriteCanonical(Utf8JsonWriter writer, JsonNode node)
        {
            if (node == null) { writer.WriteNullValue(); return; }

            if (node is JsonObject obj)
            {
                var keys = new List<string>();
                foreach (KeyValuePair<string, JsonNode> kv in obj) keys.Add(kv.Key);
                keys.Sort(StringComparer.Ordinal);

                writer.WriteStartObject();
                foreach (string key in keys)
                {
                    writer.WritePropertyName(key);
                    WriteCanonical(writer, obj[key]);
                }
                writer.WriteEndObject();
                return;
            }

            if (node is JsonArray arr)
            {
                writer.WriteStartArray();
                foreach (JsonNode item in arr) WriteCanonical(writer, item);
                writer.WriteEndArray();
                return;
            }

            node.WriteTo(writer, ContentDatabase.JsonWriteOptions);
        }
    }
}
