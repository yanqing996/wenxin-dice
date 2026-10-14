using System;
using System.Collections.Generic;
using System.Text.Json;
using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.Save
{
    /// <summary>
    /// 存档服务（迁移规格 §4.9 / §5.1 存档层）：序列化 / 校验 / 加载 / 档位 / 只读检查的保存层实现。
    /// 约束：只序列化一份 actors（铁律⑪）；RNG 不入档（铁律⑫）；
    ///       Load 只在【校验全部通过后】整体替换；InspectSlot 与 Load 完全分离实现路径（§8.6）。
    /// </summary>
    public sealed class SaveService
    {
        /// <summary>序列化（= JS serializeWorld）：GameState + LOG → SaveEnvelope（不含 Actors / RNG）。</summary>
        public SaveEnvelope Serialize(GameState state, List<string> log)
        {
            var env = new SaveEnvelope
            {
                SaveVersion = SaveVersionConst.Current,
                SavedAt = state.World.Time.Year + "年" + state.World.Time.Month + "月" + state.World.Time.Day + "日",
                S = SaveMapper.ToDto(state),
                Log = log != null ? new List<string>(log) : new List<string>()
            };

            // NPCS 单独一处序列化（铁律⑪），按 NpcRegistry 插入序
            foreach (KeyValuePair<string, NpcState> kv in state.Npcs)
            {
                env.Npcs.Add(new NpcEntry { Id = kv.Key, Npc = SaveMapper.ToDto(kv.Value) });
            }

            return env;
        }

        /// <summary>把 SaveEnvelope 序列化为 JSON 字符串（= JS JSON.stringify(serializeWorld())）。</summary>
        public string ToJson(SaveEnvelope env)
        {
            return JsonSerializer.Serialize(env, ContentDatabase.JsonWriteOptions);
        }

        /// <summary>
        /// 读档（= JS loadWorld）：解析 → 版本校验 → 结构校验 → 整体替换 + 引用重绑 + 索引重建。
        /// 四类非法存档下零副作用（不修改 root.State）。
        /// memory 用于重建派生索引（D6：索引不序列化）。
        /// </summary>
        public SaveResult Load(string json, GameRoot root, ContentDatabase content, MemorySystem memory)
        {
            // ① 解析
            SaveEnvelope env;
            try
            {
                env = JsonSerializer.Deserialize<SaveEnvelope>(json, ContentDatabase.JsonOptions);
            }
            catch (Exception e)
            {
                return Blocked("存档 JSON 损坏，无法解析：" + e.Message);
            }
            if (env == null) return Blocked("存档 JSON 损坏，无法解析");

            // ② 版本校验
            if (env.SaveVersion != SaveVersionConst.Current)
                return Blocked("存档版本不符（存档 " + (env.SaveVersion ?? "未知") + " / 当前 " + SaveVersionConst.Current + "）");

            // ③ 结构校验（先校验后替换：此步不触碰当前状态）
            SaveResult shape = SaveShapeValidator.Validate(json, content);
            if (shape.Status != ResultStatus.Succeeded)
                return Blocked("存档结构非法：" + shape.Reason);

            // ④ 整体替换（校验全部通过后才执行）
            GameState newState = SaveMapper.ToState(env.S);

            // NPCS 重建 NpcRegistry（保持插入序）
            var registry = new NpcRegistry();
            foreach (NpcEntry entry in env.Npcs)
            {
                registry.Add(entry.Id, SaveMapper.ToState(entry.Npc));
            }
            newState.Npcs = registry;

            // ⑤ 引用重绑：World.Actors = Npcs（同一引用，铁律⑪）
            newState.World.Actors = newState.Npcs;

            // ⑥ 索引重建（派生，不入档，D6）
            memory.RebuildIndex(newState);

            // ⑦ 替换 root 状态（唯一赋值点）
            root.State = newState;

            // LOG 替换（保持引用稳定：Clear + AddRange，而非重新赋值）
            root.Log.Clear();
            if (env.Log != null)
            {
                foreach (string line in env.Log) root.Log.Add(line);
            }

            return Ok();
        }

        /// <summary>写入档位（= JS saveToSlot）。</summary>
        public SaveResult SaveToSlot(int slot, GameState state, List<string> log, ISlotStore store)
        {
            try
            {
                SaveEnvelope env = Serialize(state, log);
                string json = ToJson(env);
                store.Set(slot, json);
                return Ok();
            }
            catch (Exception e)
            {
                return Blocked("写入档位失败：" + e.Message);
            }
        }

        /// <summary>从档位读取（= JS loadFromSlot）。</summary>
        public SaveResult LoadFromSlot(int slot, GameRoot root, ContentDatabase content, MemorySystem memory, ISlotStore store)
        {
            string json = store.Get(slot);
            if (json == null) return Blocked("档位 " + slot + " 是空的");
            return Load(json, root, content, memory);
        }

        /// <summary>档位元数据（= JS slotInfo）：只读，不加载。</summary>
        public SlotMeta SlotInfo(int slot, ISlotStore store)
        {
            string json = store.Get(slot);
            if (json == null) return null;
            try
            {
                using (var doc = JsonDocument.Parse(json))
                {
                    JsonElement root = doc.RootElement;
                    string ver = root.TryGetProperty("saveVersion", out var v) ? v.GetString() : null;
                    string at = root.TryGetProperty("savedAt", out var a) ? a.GetString() : null;
                    return new SlotMeta { SaveVersion = ver, SavedAt = at };
                }
            }
            catch
            {
                return new SlotMeta { SaveVersion = "（损坏）", SavedAt = null };
            }
        }

        /// <summary>
        /// 存档只读检查（= JS inspectSlot / F-3）：与 Load 完全分离实现路径。
        /// 不写档、不加载到 root、不修改当前世界。
        /// </summary>
        public SaveInspectResult InspectSlot(int slot, ISlotStore store, ContentDatabase content)
        {
            string json = store.Get(slot);
            if (json == null) return new SaveInspectResult { Status = ResultStatus.Blocked, Reason = "档位 " + slot + " 是空的" };

            JsonDocument doc;
            try { doc = JsonDocument.Parse(json); }
            catch { return new SaveInspectResult { Status = ResultStatus.Blocked, Reason = "档位 " + slot + " JSON 损坏" }; }

            using (doc)
            {
                JsonElement root = doc.RootElement;
                string ver = root.TryGetProperty("saveVersion", out var vEl) ? vEl.GetString() : "?";

                JsonElement s = root.TryGetProperty("S", out var sEl) ? sEl : default;
                JsonElement p = s.TryGetProperty("player", out var pEl) ? pEl : default;
                JsonElement world = s.TryGetProperty("world", out var wEl) ? wEl : default;
                JsonElement time = world.TryGetProperty("time", out var tEl) ? tEl : default;

                int year = time.TryGetProperty("year", out var y) ? y.GetInt32() : 0;
                int month = time.TryGetProperty("month", out var m) ? m.GetInt32() : 0;
                int day = time.TryGetProperty("day", out var d) ? d.GetInt32() : 0;

                int npcCount = root.TryGetProperty("NPCS", out var npcsEl) ? npcsEl.GetArrayLength() : 0;
                JsonElement wMem = world.TryGetProperty("memory", out var wmEl) ? wmEl : default;
                int memCount = wMem.TryGetProperty("eventMemories", out var emEl) ? emEl.GetArrayLength() : 0;

                JsonElement personality = p.TryGetProperty("personality", out var persEl) ? persEl : default;
                JsonElement axes = personality.TryGetProperty("axes", out var axesEl) ? axesEl : default;
                var axisParts = new List<string>();
                if (axes.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty ap in axes.EnumerateObject())
                    {
                        double t = ap.Value.TryGetProperty("T", out var tval) ? tval.GetDouble() : 0;
                        double c = ap.Value.TryGetProperty("C", out var cval) ? cval.GetDouble() : 0;
                        axisParts.Add(ap.Name + " T" + Math.Round(t, 1).ToString("0.0") + " C" + Math.Round(c));
                    }
                }
                string axesStr = axisParts.Count > 0 ? string.Join(" / ", axisParts) : "无";

                double demon = personality.TryGetProperty("demon", out var dEl) ? dEl.GetDouble() : 0;
                double mood = p.TryGetProperty("mood", out var moodEl) ? moodEl.GetDouble() : 0;

                string cult = "未知";
                if (p.TryGetProperty("cultivation", out var cultEl))
                {
                    string realmId = cultEl.TryGetProperty("realmId", out var ridEl) ? ridEl.GetString() : null;
                    var realm = realmId != null ? content.RealmById(realmId) : null;
                    cult = realm != null ? realm.Name : (realmId ?? "未知");
                }

                string res = "无";
                if (p.TryGetProperty("resources", out var resEl) && resEl.ValueKind == JsonValueKind.Object)
                {
                    var rParts = new List<string>();
                    foreach (JsonProperty rp in resEl.EnumerateObject())
                        rParts.Add(content.ResourceName(rp.Name) + rp.Value.GetInt32());
                    if (rParts.Count > 0) res = string.Join(" / ", rParts);
                }

                string items = "无";
                if (p.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Object)
                {
                    var iParts = new List<string>();
                    foreach (JsonProperty ip in itemsEl.EnumerateObject())
                    {
                        int qty = ip.Value.GetInt32();
                        if (qty > 0) iParts.Add(content.ItemName(ip.Name) + "×" + qty);
                    }
                    if (iParts.Count > 0) items = string.Join("；", iParts);
                }

                string summary = "版本 " + ver + " ｜ 时间 " + year + "年" + month + "月" + day + "日"
                    + " ｜ NPC " + npcCount + " ｜ 记忆 " + memCount
                    + " ｜ 境界 " + cult + " ｜ 心境 " + Math.Round(mood, 1).ToString("0.0")
                    + " ｜ 心魔 " + Math.Round(demon, 1).ToString("0.0")
                    + " ｜ 人格 " + axesStr + " ｜ 资源 " + res + " ｜ 物品 " + items;

                return new SaveInspectResult { Status = ResultStatus.Succeeded, Summary = summary };
            }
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
