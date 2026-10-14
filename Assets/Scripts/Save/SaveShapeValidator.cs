using System;
using System.Text.Json.Nodes;
using WenxinMirror.Core;

namespace WenxinMirror.Save
{
    /// <summary>
    /// 存档结构校验器（迁移规格 §4.9 / §8.6 / 铁律⑪⑫）。
    /// 先校验后替换：校验期不触碰当前状态。
    /// 拒绝口径四类：① 版本不符 ② JSON 损坏 ③ 结构缺字段 ④ 字段类型错误
    ///   + 【含 actors 的多余字段必须拒绝】（铁律⑪）。
    /// 校验范围（§8.6，逐条对齐 validateSaveShape）：
    ///   player 13 个容器 + mood/location 类型 + cultivation.realmId 合法性（经 ContentDatabase.RealmById）
    ///   + world.time 数值 + world.memory 结构 + actors 冗余拒绝
    ///   + 每个 NPC 11 个容器 + mood 数值 + trajectory 数组 + memory 结构。
    /// 返回 Succeeded=合法；Blocked=非法（Reason 为拒绝原因）。
    /// </summary>
    public static class SaveShapeValidator
    {
        /// <summary>玩家必须存在的 13 个对象字段（= JS validateSaveShape player 键列表）。</summary>
        private static readonly string[] PlayerObjKeys =
        {
            "identity","ability","cultivation","innateTraits","personality","life","goals",
            "resources","memory","relationships","currentAction","flags","quizT"
        };

        /// <summary>NPC 必须存在的 11 个对象字段（= JS validateSaveShape NPC 键列表）。</summary>
        private static readonly string[] NpcObjKeys =
        {
            "identity","ability","cultivation","innateTraits","personality","life","goals",
            "resources","memory","relationships","currentAction"
        };

        /// <summary>校验原始存档 JSON。返回 Succeeded（合法）或 Blocked（含原因）。</summary>
        public static SaveResult Validate(string json, ContentDatabase content)
        {
            JsonNode root;
            try { root = JsonNode.Parse(json); }
            catch (Exception e) { return Blocked("存档 JSON 损坏，无法解析：" + e.Message); }

            if (root == null || root.GetValueKind() != System.Text.Json.JsonValueKind.Object)
                return Blocked("存档不是对象");

            var obj = root.AsObject();

            // S / NPCS / LOG 三键
            if (!obj.ContainsKey("S") || obj["S"] == null || obj["S"].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                return Blocked("缺 S");
            if (!obj.ContainsKey("NPCS") || obj["NPCS"] == null || obj["NPCS"].GetValueKind() != System.Text.Json.JsonValueKind.Array)
                return Blocked("缺 NPCS");
            if (!obj.ContainsKey("LOG") || obj["LOG"] == null || obj["LOG"].GetValueKind() != System.Text.Json.JsonValueKind.Array)
                return Blocked("缺 LOG");

            var S = obj["S"].AsObject();

            // player
            if (!S.ContainsKey("player") || S["player"] == null || S["player"].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                return Blocked("缺 player");
            var p = S["player"].AsObject();

            foreach (string k in PlayerObjKeys)
            {
                if (!p.ContainsKey(k) || p[k] == null || p[k].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                    return Blocked("player." + k + " 缺失或类型错误");
            }
            if (!p.ContainsKey("mood") || p["mood"] == null || p["mood"].GetValueKind() != System.Text.Json.JsonValueKind.Number)
                return Blocked("player.mood 类型错误");
            if (!p.ContainsKey("location") || p["location"] == null || p["location"].GetValueKind() != System.Text.Json.JsonValueKind.String)
                return Blocked("player.location 类型错误");

            // cultivation.realmId 合法性
            var cult = p["cultivation"].AsObject();
            if (!cult.ContainsKey("realmId") || cult["realmId"] == null || cult["realmId"].GetValueKind() != System.Text.Json.JsonValueKind.String)
                return Blocked("player.cultivation.realmId 类型错误");
            string realmId = cult["realmId"].GetValue<string>();
            if (content.RealmById(realmId) == null)
                return Blocked("player.cultivation.realmId 非法：" + realmId);

            // memory 结构
            var pMem = p["memory"].AsObject();
            if (!IsArray(pMem, "eventMemoryIds")) return Blocked("player.memory.eventMemoryIds 结构错误");
            if (!IsArray(pMem, "knownWorldMemoryIds")) return Blocked("player.memory.knownWorldMemoryIds 结构错误");

            // S.step / S.phase
            if (!S.ContainsKey("step") || S["step"] == null || S["step"].GetValueKind() != System.Text.Json.JsonValueKind.Number)
                return Blocked("S.step 类型错误");
            if (!S.ContainsKey("phase") || S["phase"] == null || S["phase"].GetValueKind() != System.Text.Json.JsonValueKind.String)
                return Blocked("S.phase 类型错误");

            // world.time
            if (!S.ContainsKey("world") || S["world"] == null || S["world"].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                return Blocked("缺 world");
            var w = S["world"].AsObject();
            if (!w.ContainsKey("time") || w["time"] == null || w["time"].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                return Blocked("缺 world.time");
            var t = w["time"].AsObject();
            foreach (string k in new[] { "year", "month", "day" })
                if (!t.ContainsKey(k) || t[k] == null || t[k].GetValueKind() != System.Text.Json.JsonValueKind.Number)
                    return Blocked("world.time." + k + " 类型错误");

            // world.memory
            if (!w.ContainsKey("memory") || w["memory"] == null || w["memory"].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                return Blocked("缺 world.memory");
            var wMem = w["memory"].AsObject();
            if (!IsArray(wMem, "eventMemories")) return Blocked("world.memory.eventMemories 结构错误");
            if (!IsArray(wMem, "worldMemories")) return Blocked("world.memory.worldMemories 结构错误");

            // actors 冗余拒绝（铁律⑪）
            if (w.ContainsKey("actors")) return Blocked("存档含冗余 actors 引用（结构非法）");

            // NPCS 非空 + 每项结构
            var npcs = obj["NPCS"].AsArray();
            if (npcs.Count == 0) return Blocked("NPCS 为空");
            foreach (JsonNode entry in npcs)
            {
                if (entry == null || entry.GetValueKind() != System.Text.Json.JsonValueKind.Object)
                    return Blocked("NPCS 项不是对象");
                var e = entry.AsObject();
                if (!e.ContainsKey("id") || e["id"] == null || e["id"].GetValueKind() != System.Text.Json.JsonValueKind.String)
                    return Blocked("NPCS 项缺 id");
                string id = e["id"].GetValue<string>();
                if (!e.ContainsKey("npc") || e["npc"] == null || e["npc"].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                    return Blocked("NPCS." + id + " 缺 npc");
                var n = e["npc"].AsObject();

                foreach (string k in NpcObjKeys)
                {
                    if (!n.ContainsKey(k) || n[k] == null || n[k].GetValueKind() != System.Text.Json.JsonValueKind.Object)
                        return Blocked("NPCS." + id + "." + k + " 缺失或类型错误");
                }
                if (!n.ContainsKey("mood") || n["mood"] == null || n["mood"].GetValueKind() != System.Text.Json.JsonValueKind.Number)
                    return Blocked("NPCS." + id + ".mood 类型错误");
                if (!IsArray(n, "trajectory")) return Blocked("NPCS." + id + ".trajectory 缺失或类型错误");
                var nMem = n["memory"].AsObject();
                if (!IsArray(nMem, "eventMemoryIds")) return Blocked("NPCS." + id + ".memory.eventMemoryIds 结构错误");
                if (!IsArray(nMem, "knownWorldMemoryIds")) return Blocked("NPCS." + id + ".memory.knownWorldMemoryIds 结构错误");
            }

            return Ok();
        }

        private static bool IsArray(JsonObject obj, string key)
        {
            return obj.ContainsKey(key) && obj[key] != null
                && obj[key].GetValueKind() == System.Text.Json.JsonValueKind.Array;
        }

        /// <summary>
        /// netstandard2.0 兼容垫片：JsonNode.GetValueKind() 实例方法是 .NET 8 新增 API，
        /// Unity 构建使用 STJ 6.0 的 netstandard2.0 版本，没有该实例方法。
        /// Unity 构建中本扩展方法被调用；.NET 8（Parity）构建中实例方法优先、本方法不参与绑定，行为零变化。
        /// 判定语义与 .NET 8 实例方法一致：Parse 路径产生的 JsonValue 内部持有 JsonElement。
        /// </summary>
        internal static System.Text.Json.JsonValueKind GetValueKind(this JsonNode node)
        {
            if (node == null) return System.Text.Json.JsonValueKind.Null;
            if (node is JsonObject) return System.Text.Json.JsonValueKind.Object;
            if (node is JsonArray) return System.Text.Json.JsonValueKind.Array;
            if (node is JsonValue jv && jv.TryGetValue<System.Text.Json.JsonElement>(out var el))
                return el.ValueKind;
            return System.Text.Json.JsonValueKind.Undefined;
        }

        private static SaveResult Ok()
        {
            return new SaveResult { Status = ResultStatus.Succeeded, Reason = null };
        }

        private static SaveResult Blocked(string reason)
        {
            return new SaveResult { Status = ResultStatus.Blocked, Reason = reason };
        }
    }
}
