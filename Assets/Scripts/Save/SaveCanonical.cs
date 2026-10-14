using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using WenxinMirror.Core;

namespace WenxinMirror.Save
{
    /// <summary>
    /// 规范化 JSON 序列化器（S12 round-trip 比对用）。
    /// 所有对象键按 Ordinal 升序输出，数组保序；数字走最短往返表示。
    /// 目的：消除 System.Text.Json 对 Dictionary 枚举序的不确定性，
    ///       使「save 前」与「load 后」的状态序列化结果逐字节可比。
    /// </summary>
    public static class SaveCanonical
    {
        /// <summary>把对象序列化为规范化 JSON（键排序、紧凑、非 ASCII 不转义）。</summary>
        public static string Serialize(object value)
        {
            JsonNode node = JsonSerializer.SerializeToNode(value, ContentDatabase.JsonWriteOptions);
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
            {
                Indented = false,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }))
            {
                WriteNode(writer, node);
            }
            return Encoding.UTF8.GetString(buffer.WrittenSpan);
        }

        private static void WriteNode(Utf8JsonWriter writer, JsonNode node)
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
                    WriteNode(writer, obj[key]);
                }
                writer.WriteEndObject();
                return;
            }

            if (node is JsonArray arr)
            {
                writer.WriteStartArray();
                foreach (JsonNode item in arr) WriteNode(writer, item);
                writer.WriteEndArray();
                return;
            }

            node.WriteTo(writer, ContentDatabase.JsonWriteOptions);
        }
    }
}
