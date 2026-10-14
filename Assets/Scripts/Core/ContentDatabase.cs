using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 只读内容库，对应冻结件 EVENTS/QUIZ/REALMS/RESOURCES/ITEMS/LOCATIONS/PLAYER_INIT/NPC 初始（迁移规格 §1.2 ContentDatabase Content / §5.1）。
    /// 只读持有；配置层不得被系统层修改。含 PrototypeConfig（配置层）。
    /// </summary>
    public sealed class ContentDatabase
    {
        public IReadOnlyList<EventDefinition> Events { get; private set; }
        public IReadOnlyList<EventDefinition> Quiz { get; private set; }
        public IReadOnlyList<RealmDefinition> Realms { get; private set; }   // 有序（铁律⑩）
        public IReadOnlyList<ResourceDef> Resources { get; private set; }
        public IReadOnlyList<ItemDef> Items { get; private set; }
        public IReadOnlyList<LocationDef> Locations { get; private set; }
        public PlayerInitConfig PlayerInit { get; private set; }
        public IReadOnlyList<NpcInitData> NpcInit { get; private set; }      // 顺序即插入序（D1）
        public PrototypeConfig Config { get; private set; }
        public LivingWorldDefinition LivingWorld { get; private set; }

        /// <summary>S13：NPC 事件表（Assets/Data/Events/npc-events.json；文件缺失时为空表，纯新增内容表）。</summary>
        public IReadOnlyList<NpcEventDefinition> NpcEvents { get; private set; }

        public ContentDatabase(
            IReadOnlyList<EventDefinition> events,
            IReadOnlyList<EventDefinition> quiz,
            IReadOnlyList<RealmDefinition> realms,
            IReadOnlyList<ResourceDef> resources,
            IReadOnlyList<ItemDef> items,
            IReadOnlyList<LocationDef> locations,
            PlayerInitConfig playerInit,
            IReadOnlyList<NpcInitData> npcInit,
            PrototypeConfig config,
            IReadOnlyList<NpcEventDefinition> npcEvents = null, LivingWorldDefinition livingWorld = null)
        {
            Events = events;
            Quiz = quiz;
            Realms = realms;
            Resources = resources;
            Items = items;
            Locations = locations;
            PlayerInit = playerInit;
            NpcInit = npcInit;
            Config = config;
            NpcEvents = npcEvents ?? new List<NpcEventDefinition>();
            LivingWorld = livingWorld;
        }

        /// <summary>
        /// 按 id 取境界（极简只读查找，对应 JS realmById）。有序数组线性查找，禁止用字典迭代序推断境界（铁律⑩）。
        /// </summary>
        public RealmDefinition RealmById(string id)
        {
            for (int i = 0; i < Realms.Count; i++)
            {
                if (Realms[i].Id == id) return Realms[i];
            }
            return null;
        }

        /// <summary>= JS resName(k)：返回 name；未登记回显 id。</summary>
        public string ResourceName(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Resources.Count; i++)
                if (Resources[i].Id == id) return Resources[i].Name;
            return id;
        }

        /// <summary>= JS itemName(k)：返回 name；未登记回显 id。</summary>
        public string ItemName(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].Id == id) return Items[i].Name;
            return id;
        }

        /// <summary>= JS locName(k)：返回 name；未登记回显 id。</summary>
        public string LocationName(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Locations.Count; i++)
                if (Locations[i].Id == id) return Locations[i].Name;
            return id;
        }

        /// <summary>按 id 取资源定义（只读查找）。</summary>
        public ResourceDef ResourceById(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Resources.Count; i++)
                if (Resources[i].Id == id) return Resources[i];
            return null;
        }

        /// <summary>按 id 取物品定义（只读查找）。</summary>
        public ItemDef ItemById(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].Id == id) return Items[i];
            return null;
        }

        /// <summary>按 id 取地点定义（只读查找）。</summary>
        public LocationDef LocationById(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Locations.Count; i++)
                if (Locations[i].Id == id) return Locations[i];
            return null;
        }

        // ====================================================================
        // 资产装载（S3）：内容一律来自 Assets/Data 下的分表 JSON，禁止写死在 C# 代码里（§5.3 原则 5）。
        //   入口既有「按目录装载」（Unity 与验收共用），也有 JsonContentImporter.Import（规范化聚合形态）。
        // ====================================================================

        /// <summary>分表资产的文件名（相对 Assets/Data）。</summary>
        private static readonly string[] RequiredFiles =
        {
            "Config/config.json",
            "Events/events.json",
            "Events/quiz.json",
            "Realms/realms.json",
            "Resources/resources.json",
            "Items/items.json",
            "Locations/locations.json",
            "player-init.json",
            "NPC/npc-init.json"
        };

        /// <summary>由 Assets/Data 目录装载全部分表资产；任一文件缺失即抛出（不静默降级）。</summary>
        public static ContentDatabase LoadFromDataDirectory(string dataDir)
        {
            foreach (string rel in RequiredFiles)
            {
                string p = Path.Combine(dataDir, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(p)) throw new FileNotFoundException("内容资产缺失：" + p, p);
            }

            // S13：NPC 事件表为纯新增内容表——文件存在则加载，缺失不阻断其余内容（可选表）。
            string npcEventsPath = Path.Combine(dataDir, "Events", "npc-events.json");
            IReadOnlyList<NpcEventDefinition> npcEvents = File.Exists(npcEventsPath)
                ? ReadJson<List<NpcEventDefinition>>(npcEventsPath)
                : new List<NpcEventDefinition>();

            return new ContentDatabase(
                ReadJson<List<EventDefinition>>(Path.Combine(dataDir, "Events", "events.json")),
                ReadJson<List<EventDefinition>>(Path.Combine(dataDir, "Events", "quiz.json")),
                ReadJson<List<RealmDefinition>>(Path.Combine(dataDir, "Realms", "realms.json")),
                ReadJson<List<ResourceDef>>(Path.Combine(dataDir, "Resources", "resources.json")),
                ReadJson<List<ItemDef>>(Path.Combine(dataDir, "Items", "items.json")),
                ReadJson<List<LocationDef>>(Path.Combine(dataDir, "Locations", "locations.json")),
                ReadJson<PlayerInitConfig>(Path.Combine(dataDir, "player-init.json")),
                ReadNpcInit(Path.Combine(dataDir, "NPC", "npc-init.json")),
                ReadJson<PrototypeConfig>(Path.Combine(dataDir, "Config", "config.json")),
                npcEvents) { LivingWorld = File.Exists(Path.Combine(dataDir,"Events","living-world.json"))
                    ? ReadJson<LivingWorldDefinition>(Path.Combine(dataDir,"Events","living-world.json")) : null };
        }

        private static T ReadJson<T>(string path)
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions);
        }

        /// <summary>npc-init.json 顶层形态为 { "npcs": [ ... ] }（顺序即插入序，D1）。</summary>
        private static List<NpcInitData> ReadNpcInit(string path)
        {
            using (var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            }))
            {
                JsonElement npcArray;
                return doc.RootElement.TryGetProperty("npcs", out npcArray)
                    ? npcArray.Deserialize<List<NpcInitData>>(JsonOptions)
                    : new List<NpcInitData>();
            }
        }

        // ====================================================================
        // JSON 选项（读取 / 写出）
        //   全链路 POCO public 字段 + camelCase 命名（与 Assets/Data 资产键名一一对应）。
        //   枚举一律经 JsNames 走 JS 原始字符串，禁止在别处再写字面量。
        // ====================================================================

        /// <summary>读取用选项（宽容：注释、尾逗号、大小写不敏感）。</summary>
        internal static readonly JsonSerializerOptions JsonOptions = BuildJsonOptions(false);

        /// <summary>写出用选项（WriteIndented + 中文不转义，与 JS JSON.stringify(x,null,2) 同形）。</summary>
        internal static readonly JsonSerializerOptions JsonWriteOptions = BuildJsonOptions(true);

        private static JsonSerializerOptions BuildJsonOptions(bool indented)
        {
            var options = new JsonSerializerOptions
            {
                IncludeFields = true,                       // 全部 State/Data POCO 使用 public 字段
                PropertyNameCaseInsensitive = true,         // genGu → GenGu
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
                WriteIndented = indented
            };
            if (indented) options.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
            options.Converters.Add(new GoalTypeJsonConverter());
            options.Converters.Add(new NpcPersonalityJsonConverter());
            options.Converters.Add(new PersonalityAxisJsonConverter());
            options.Converters.Add(new EffectKindJsonConverter());
            options.Converters.Add(new FlagValueJsonConverter());
            // 状态层枚举（存档序列化用；内容层不使用这些枚举，不影响内容 JSON）
            options.Converters.Add(new ActionStatusJsonConverter());
            options.Converters.Add(new ResultStatusJsonConverter());
            options.Converters.Add(new ResultTierJsonConverter());
            options.Converters.Add(new TraceKindJsonConverter());
            return options;
        }

        /// <summary>
        /// GoalType ↔ JS 原始字符串（"cultivation"/"resource"/"recovery"/"social"）。
        /// 唯一映射点仍为 Core/Enums.cs 的 JsNames，此处只做 JSON 载体转换。
        /// </summary>
        private sealed class GoalTypeJsonConverter : JsonConverter<GoalType>
        {
            public override GoalType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.String) return JsNames.GoalFromJs(reader.GetString());
                if (reader.TokenType == JsonTokenType.Number) return (GoalType)reader.GetInt32();
                throw new JsonException("GoalType 仅支持字符串或整数");
            }

            public override void Write(Utf8JsonWriter writer, GoalType value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value.ToJs());
            }
        }

        /// <summary>PersonalityAxis ↔ JS 中文轴名（"慈悲"/"谨慎"/"世故"）。支持字典键。</summary>
        private sealed class PersonalityAxisJsonConverter : JsonConverter<PersonalityAxis>
        {
            public override PersonalityAxis Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType != JsonTokenType.String) throw new JsonException("人格轴应为字符串");
                return JsNames.AxisFromJs(reader.GetString());
            }

            public override void Write(Utf8JsonWriter writer, PersonalityAxis value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value.ToJs());
            }

            // 字典键支持（PlayerPersonality.Axes / Conflicted / PlayerState.QuizT）
            public override PersonalityAxis ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("人格轴键应为字符串");
                return JsNames.AxisFromJs(reader.GetString());
            }

            public override void WriteAsPropertyName(Utf8JsonWriter writer, PersonalityAxis value, JsonSerializerOptions options)
            {
                writer.WritePropertyName(value.ToJs());
            }
        }

        /// <summary>EffectKind ↔ JS effects[].kind（8 种）。</summary>
        private sealed class EffectKindJsonConverter : JsonConverter<EffectKind>
        {
            public override EffectKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType != JsonTokenType.String) throw new JsonException("effect.kind 应为字符串");
                return JsNames.EffectKindFromJs(reader.GetString());
            }

            public override void Write(Utf8JsonWriter writer, EffectKind value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value.ToJs());
            }
        }

        /// <summary>
        /// FlagValue ↔ JS 任意值（bool / number / string）。number 优先取 int32（JS 无 int/double 之分，
        /// 但 flag 取值只有 true 与字符串；保留数值分支以备将来）。
        /// </summary>
        private sealed class FlagValueJsonConverter : JsonConverter<FlagValue>
        {
            public override FlagValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.True: return new FlagValue(true);
                    case JsonTokenType.False: return new FlagValue(false);
                    case JsonTokenType.String: return new FlagValue(reader.GetString());
                    case JsonTokenType.Number:
                        int i;
                        return reader.TryGetInt32(out i) ? new FlagValue(i) : new FlagValue(reader.GetDouble());
                    default: throw new JsonException("flag 值仅支持 bool/number/string");
                }
            }

            public override void Write(Utf8JsonWriter writer, FlagValue value, JsonSerializerOptions options)
            {
                if (value == null) { writer.WriteNullValue(); return; }
                switch (value.Kind)
                {
                    case FlagKind.Bool: writer.WriteBooleanValue(value.AsBool()); break;
                    case FlagKind.Int: writer.WriteNumberValue(value.AsInt()); break;
                    case FlagKind.Double: writer.WriteNumberValue(value.AsDouble()); break;
                    default: writer.WriteStringValue(value.AsString()); break;
                }
            }
        }

        /// <summary>
        /// NPC 静态人格的三轴键为中文「慈悲 / 谨慎 / 世故」，字段名却是 Compassion/Caution/Worldliness，
        /// 无法靠命名策略匹配，故单独转换（顺序照录 AXES = 慈悲, 谨慎, 世故）。
        /// </summary>
        private sealed class NpcPersonalityJsonConverter : JsonConverter<NpcPersonality>
        {
            public override NpcPersonality Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("personality 应为对象");
                var personality = new NpcPersonality();
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndObject) return personality;
                    if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("personality 键值格式非法");
                    string key = reader.GetString();
                    reader.Read();
                    int value = reader.GetInt32();
                    switch (key)
                    {
                        case "慈悲": personality.Compassion = value; break;
                        case "谨慎": personality.Caution = value; break;
                        case "世故": personality.Worldliness = value; break;
                    }
                }
                throw new JsonException("personality 对象未闭合");
            }

            public override void Write(Utf8JsonWriter writer, NpcPersonality value, JsonSerializerOptions options)
            {
                writer.WriteStartObject();
                writer.WriteNumber("慈悲", value.Compassion);
                writer.WriteNumber("谨慎", value.Caution);
                writer.WriteNumber("世故", value.Worldliness);
                writer.WriteEndObject();
            }
        }

        // ── 状态层枚举转换器（存档序列化用；内容层不触发）──

        /// <summary>ActionStatus ↔ JS 字符串（"idle"/"active"）。</summary>
        private sealed class ActionStatusJsonConverter : JsonConverter<ActionStatus>
        {
            public override ActionStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.String)
                    return reader.GetString() == "active" ? ActionStatus.Active : ActionStatus.Idle;
                if (reader.TokenType == JsonTokenType.Number) return (ActionStatus)reader.GetInt32();
                throw new JsonException("ActionStatus 仅支持字符串或整数");
            }

            public override void Write(Utf8JsonWriter writer, ActionStatus value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value.ToJs());
            }
        }

        /// <summary>ResultStatus ↔ JS 字符串（"success"/"blocked"/"failed"）。</summary>
        private sealed class ResultStatusJsonConverter : JsonConverter<ResultStatus>
        {
            public override ResultStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.String)
                {
                    switch (reader.GetString())
                    {
                        case "success": return ResultStatus.Succeeded;
                        case "blocked": return ResultStatus.Blocked;
                        case "failed": return ResultStatus.Failed;
                    }
                }
                if (reader.TokenType == JsonTokenType.Number) return (ResultStatus)reader.GetInt32();
                throw new JsonException("ResultStatus 仅支持 success/blocked/failed 字符串或整数");
            }

            public override void Write(Utf8JsonWriter writer, ResultStatus value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value.ToJs());
            }
        }

        /// <summary>ResultTier ↔ JS 字符串（"none"/"clear"/"flaw"）。</summary>
        private sealed class ResultTierJsonConverter : JsonConverter<ResultTier>
        {
            public override ResultTier Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.String) return JsNames.TierFromJs(reader.GetString());
                if (reader.TokenType == JsonTokenType.Number) return (ResultTier)reader.GetInt32();
                throw new JsonException("ResultTier 仅支持字符串或整数");
            }

            public override void Write(Utf8JsonWriter writer, ResultTier value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value.ToJs());
            }
        }

        /// <summary>TraceKind ↔ JS 字符串（"decision"/"complete"/"relation"/"learn"/"blocked"/"failed"）。</summary>
        private sealed class TraceKindJsonConverter : JsonConverter<TraceKind>
        {
            public override TraceKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.String)
                {
                    switch (reader.GetString())
                    {
                        case "decision": return TraceKind.Decision;
                        case "complete": return TraceKind.Complete;
                        case "relation": return TraceKind.Relation;
                        case "learn": return TraceKind.Learn;
                        case "blocked": return TraceKind.Blocked;
                        case "failed": return TraceKind.Failed;
                    }
                }
                if (reader.TokenType == JsonTokenType.Number) return (TraceKind)reader.GetInt32();
                throw new JsonException("TraceKind 仅支持字符串或整数");
            }

            public override void Write(Utf8JsonWriter writer, TraceKind value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value.ToJs());
            }
        }
    }
}
