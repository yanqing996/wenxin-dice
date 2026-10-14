using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.DevTools
{
    /// <summary>
    /// ParitySnapshot 导出器（= C# 版 b6Snapshot + 玩家投影，迁移规格 §9.4）。
    /// 生成规范化投影用于与 JS 快照做 SHA256 等价比对。
    /// 【硬性要求】剔除字段必须写在投影代码里，不允许"比对时人工忽略"（§9.3）。
    /// 剔除项见 ExcludedFields（投影时显式跳过）。
    ///
    /// 本文件当前只实现 <see cref="ExportB6Json"/>（= 冻结件 b6Snapshot 的逐字节等价物），
    /// 供 S8/S9/S11 的三条世界哈希门禁使用（30 天 7DBCACC36DF4 / 90 天 BF26981F85C8 / 360 天 B237E7CA3CA0）。
    /// 含玩家投影的完整 ParitySnapshot 在 S13 落地（<see cref="Export"/>）。
    /// </summary>
    public static class ParitySnapshotExporter
    {
        /// <summary>投影中显式剔除的字段（允许表示层差异，不计入 FAIL，§9.3）。</summary>
        public static readonly string[] ExcludedFields =
        {
            "EventMemory.Id 的时间戳段",           // Date.now() 不可复现，只比对 em_{count}_ 前缀
            "SaveEnvelope.SavedAt",                // 人类可读展示串
            "LOG 全部内容",                        // 仅比 logCount
            "NpcTraceEntry.Detail 的 JSON 键序",   // 序列化器差异
            "GameState.DiceResult",                // 表现层文案
            "NpcReaction.Text",                    // 表现层文案（tone 取值仍须一致）
            "FeedbackNote 文案"                    // 表现层（type 与触发时机仍须一致）
        };

        /// <summary>导出规范化 ParitySnapshot（§9.4）。</summary>
        public static string Export(GameState state, ContentDatabase content, PrototypeConfig config)
        {
            throw new NotImplementedException("S0 骨架：含玩家投影的 ParitySnapshot 导出在 S13 实现（剔除字段见 ExcludedFields）");
        }

        /// <summary>
        /// = 冻结件 b6Snapshot（L1399-1420）的逐字节等价 JSON（JSON.stringify 口径）。
        /// 结构：{ time, memTotal, playerStep, npcs{ id{ level, mood, lingGu, mem, rel, action, status, ends, traj } } }。
        /// 键序 = 冻结件字面量序；npcs 键序 = NPCS 插入序；rel 按 key 的 ordinal 升序。
        /// </summary>
        public static string ExportB6Json(GameState state, PrototypeConfig config)
        {
            var sb = new StringBuilder();
            GameTime t = state.World.Time;
            sb.Append("{\"time\":").Append(JsJson.Str(t.Year + "年" + t.Month + "月" + t.Day + "日"));
            sb.Append(",\"memTotal\":").Append(state.World.Memory.EventMemories.Count.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"playerStep\":").Append(state.Step.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"npcs\":{");
            bool firstNpc = true;
            foreach (KeyValuePair<string, NpcState> kv in state.Npcs)
            {
                if (!firstNpc) sb.Append(',');
                firstNpc = false;
                NpcState n = kv.Value;
                CurrentAction ca = n.CurrentAction;
                sb.Append(JsJson.Str(kv.Key)).Append(":{");
                sb.Append("\"level\":").Append(n.Cultivation.Level.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"mood\":").Append(JsNum.ToJsString(JsNum.R1(n.Mood)));
                sb.Append(",\"lingGu\":").Append(n.Resources.LingGu.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"mem\":").Append(n.Memory.EventMemoryIds.Count.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"rel\":").Append(RelJson(n));
                sb.Append(",\"action\":").Append(JsJson.Str(ca != null ? ca.Type : null));
                sb.Append(",\"status\":").Append(JsJson.Str(ca != null ? ca.Status.ToJs() : null));
                sb.Append(",\"ends\":").Append(ca != null && ca.EndsAt.HasValue
                    ? new WorldTimeSystem().ToDays(ca.EndsAt.Value, config).ToString(CultureInfo.InvariantCulture)
                    : "null");
                sb.Append(",\"traj\":").Append(TrajJson(n));
                sb.Append('}');
            }
            sb.Append("}}");
            return sb.ToString();
        }

        /// <summary>
        /// = JS `Object.keys(n.relationships).sort().map(k =&gt; [k, r1(trust), r1(familiarity), r1(debt), r1(grievance)])`。
        /// </summary>
        private static string RelJson(NpcState n)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, RelationshipState> kv in n.Relationships) keys.Add(kv.Key);
            keys.Sort(StringComparer.Ordinal);   // JS 默认排序 = UTF-16 码元序；键为 ASCII id，ordinal 等价
            var sb = new StringBuilder("[");
            for (int i = 0; i < keys.Count; i++)
            {
                RelationshipState r = n.Relationships[keys[i]];
                if (i > 0) sb.Append(',');
                sb.Append('[').Append(JsJson.Str(keys[i]));
                sb.Append(',').Append(JsNum.ToJsString(JsNum.R1(r.Trust)));
                sb.Append(',').Append(JsNum.ToJsString(JsNum.R1(r.Familiarity)));
                sb.Append(',').Append(JsNum.ToJsString(JsNum.R1(r.Debt)));
                sb.Append(',').Append(JsNum.ToJsString(JsNum.R1(r.Grievance)));
                sb.Append(']');
            }
            sb.Append(']');
            return sb.ToString();
        }

        /// <summary>
        /// = JS b6Snapshot 的 traj 归一化（L1410-1415）：
        ///   `${absDay}|${kind}|${detail.action||""}|${JSON.stringify(sig)}`，
        ///   sig 取值优先级 effects &gt; scores &gt; effect &gt; text &gt; reason &gt; ""；
        ///   含 sharedMemory 时替换为 `{...effects, sharedMemory: true}`（id 含 Date.now() 时间戳，属元数据）。
        /// </summary>
        private static string TrajJson(NpcState n)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < n.Trajectory.Count; i++)
            {
                NpcTraceEntry e = n.Trajectory[i];
                if (i > 0) sb.Append(',');
                NpcTraceDetail d = e.Detail;
                string sig;
                if (d != null && d.Effects != null) sig = EffectsSig(d.Effects);
                else if (d != null && d.Scores != null) sig = ScoresSig(d.Scores);
                else if (d != null && d.Effect != null) sig = EffectSig(d.Effect);
                else if (d != null && d.Text != null) sig = JsJson.Str(d.Text);
                else if (d != null && d.Reason != null) sig = JsJson.Str(d.Reason);
                else sig = "\"\"";
                string action = d != null && d.Action != null ? d.Action : "";
                sb.Append(JsJson.Str(e.AbsDay + "|" + e.Kind.ToJs() + "|" + action + "|" + sig));
            }
            sb.Append(']');
            return sb.ToString();
        }

        /// <summary>= `JSON.stringify(d.effects)`，sharedMemory 时替换为 true（不含时间戳 id）。</summary>
        private static string EffectsSig(Dictionary<string, FlagValue> effects)
        {
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (KeyValuePair<string, FlagValue> kv in effects)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(JsJson.Str(kv.Key)).Append(':');
                if (kv.Key == "sharedMemory") sb.Append("true");
                else sb.Append(FlagJson(kv.Value));
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string ScoresSig(Dictionary<string, double> scores)
        {
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (KeyValuePair<string, double> kv in scores)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(JsJson.Str(kv.Key)).Append(':');
                sb.Append(double.IsInfinity(kv.Value) ? "null" : JsNum.ToJsString(kv.Value));
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string EffectSig(Dictionary<string, double> effect)
        {
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (KeyValuePair<string, double> kv in effect)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(JsJson.Str(kv.Key)).Append(':').Append(JsNum.ToJsString(kv.Value));
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string FlagJson(FlagValue v)
        {
            if (v == null) return "null";
            if (v.IsBool) return v.AsBool() ? "true" : "false";
            if (v.IsString) return JsJson.Str(v.AsString());
            if (v.IsInt) return v.AsInt().ToString(CultureInfo.InvariantCulture);
            return JsNum.ToJsString(v.AsDouble());
        }
    }

    /// <summary>JSON.stringify 口径的字符串与数值编码（仅本项目取值域：无控制字符、无科学计数法）。</summary>
    internal static class JsJson
    {
        public static string Str(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
