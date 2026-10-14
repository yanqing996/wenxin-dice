using System;
using System.Collections.Generic;
using System.Text;
using WenxinMirror.Core;
using WenxinMirror.Npc;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// CurrentActionSystem（迁移规格 §4.10，对应 JS startNpcAction / updateNpcActions / completeNpcAction）。
    /// 职责：只执行已有 CurrentAction，不做选择。
    /// 输入：GameState、PrototypeConfig.npcAction、ContentDatabase。
    /// 输出：ActionResult；完成时写 EventMemory（经 MemorySystem）。
    /// 可改状态：Npc.CurrentAction（仅本类 StartAction 写，铁律②）、Npc.Resources/Mood 等行动效果。
    /// 禁改状态：不得直接写 RelationshipState 的 trust/debt/grievance/familiarity，只能写记忆（由 RelationshipSystem 派生）；
    ///           Blocked/Failed 分支不转移资源、不写记忆、不写关系、不记"完成"（铁律⑦）。
    /// 依赖：MemorySystem、RelationshipSystem、WorldTimeSystem、ActionTemplate。
    /// 约束：只有本类的 StartAction 写 CurrentAction（§4.10）。
    ///
    /// 与冻结件的唯一差异（不改变行为）：冻结件在各分支内 LOG.push，本工程按既定裁定把 LOG 挂在
    /// GameRoot 顶层（S6 已补字段），故本类构造时注入同一个 List&lt;string&gt; 直接追加。
    /// </summary>
    public sealed class CurrentActionSystem
    {
        private readonly List<string> _log;
        private readonly MemorySystem _memory;
        private readonly WorldTimeSystem _time = new WorldTimeSystem();

        /// <summary>log = GameRoot.Log（同一实例）；memory 必须与 RelationshipSystem 共享同一实例。</summary>
        public CurrentActionSystem(List<string> log, MemorySystem memory)
        {
            _log = log;
            _memory = memory;
        }

        /// <summary>
        /// 开始一个行动（= JS startNpcAction，冻结件 L1004-1022）：调用方决定 type，本模块不决策。
        /// 冻结件全部调用点只传 { type, targetId? }（无 data / duration），故 duration 恒取模板值。
        /// </summary>
        public void StartAction(GameState state, PrototypeConfig config, string npcId, string actionType, string targetId, string locationId, int? chapterDuration = null)
        {
            NpcState n;
            if (!state.Npcs.TryGetValue(npcId, out n)) return;          // if (!n) return;
            NpcActionDef cfg = ActionTemplate.Resolve(config, actionType);
            if (cfg == null) return;                                    // if (!cfg) return;
            GameTime now = state.World.Time;
            int duration = chapterDuration ?? cfg.Duration;
            var ca = new CurrentAction
            {
                Type = actionType,
                Status = ActionStatus.Active,
                TargetId = EmptyToNull(targetId),                       // actionDef.targetId || null
                LocationId = EmptyToNull(locationId),
                StartedAt = now,
                EndsAt = _time.AddDays(now, duration, config),
                Data = new ActionData(),                                // actionDef.data || {}
                Result = null
            };
            n.CurrentAction = ca;
            GameTime e = ca.EndsAt.Value;
            _log.Add("【行动开始】" + n.Identity.Name + " 开始" + ActionText(ca) + "，预计 " + duration
                + " 天后完成（" + now.Year + "年" + now.Month + "月" + now.Day + "日 → "
                + e.Year + "年" + e.Month + "月" + e.Day + "日）");
        }

        /// <summary>
        /// 推进所有 active 行动，到期则完成（= JS updateNpcActions，冻结件 L1025-1036，worldTick 阶段④）。
        /// 按插入序遍历（= JS `for (const id in NPCS)`）；只比天数，到达 endsAt 当天即完成。
        /// </summary>
        public void UpdateActions(GameState state, PrototypeConfig config, ContentDatabase content)
        {
            GameTime now = state.World.Time;
            int nowAbs = _time.ToDays(now, config);
            foreach (KeyValuePair<string, NpcState> kv in state.Npcs)
            {
                CurrentAction ca = kv.Value.CurrentAction;
                if (ca.Status != ActionStatus.Active || ca.EndsAt == null) continue;
                if (nowAbs >= _time.ToDays(ca.EndsAt.Value, config)) CompleteAction(state, config, content, kv.Key);
            }
        }

        /// <summary>
        /// 完成一个行动（= JS completeNpcAction，冻结件 L1040-1159，逐行对照）：
        /// 效果 → 三态结算 → 写 EventMemory → 重置 idle；Blocked/Failed 零副作用（铁律⑦）。
        /// </summary>
        public ActionResult CompleteAction(GameState state, PrototypeConfig config, ContentDatabase content, string npcId)
        {
            NpcState n;
            if (!state.Npcs.TryGetValue(npcId, out n)) return null;
            CurrentAction ca = n.CurrentAction;
            if (ca.Status != ActionStatus.Active) return null;          // if (ca.status !== "active") return;
            NpcActionDef cfg = ActionTemplate.Resolve(config, ca.Type);
            if (cfg == null) return null;
            GameTime now = state.World.Time;

            var result = new ActionResult
            {
                Source = "npcAction",
                ActorId = npcId,
                Type = ca.Type,
                OptionId = null,
                Status = ResultStatus.Succeeded,
                Reason = null,
                Check = null,
                Tier = null,
                Score = null,
                Effects = new Dictionary<string, FlagValue>(),
                MemoryIds = new List<string>(),
                At = now
            };

            // ── 应用效果（世界状态变化）：JS `if (eff.x)` 的真值语义 = 数值非 0 / 文本非空 ──
            int cult = EffectInt(cfg, "cultivation");
            if (cult != 0)
            {
                if (LivingWorldService.Enabled(state) && content.LivingWorld != null)
                {
                    int before=n.Cultivation.Level,progress=LivingWorldService.Int(state,"practice_"+npcId);
                    LivingWorldService.Practice(state,npcId,cult * cfg.Duration,content.LivingWorld);
                    result.Effects["practice_progress"]=new FlagValue(LivingWorldService.Int(state,"practice_"+npcId)-progress);
                    if(n.Cultivation.Level!=before)result.Effects["cultivation"]=new FlagValue(n.Cultivation.Level-before);
                }
                else
                {
                    n.Cultivation.Level = Math.Min(9, n.Cultivation.Level + cult);
                    result.Effects["cultivation"] = new FlagValue(cult);
                }
            }
            int lingGu = EffectInt(cfg, "lingGu");
            if (lingGu != 0)
            {
                n.Resources.LingGu += lingGu;
                result.Effects["lingGu"] = new FlagValue(lingGu);
            }
            int mood = EffectInt(cfg, "mood");
            if (mood != 0)
            {
                n.Mood = JsNum.Clamp(n.Mood + mood, 0, 100);
                result.Effects["mood"] = new FlagValue(mood);
            }
            string loc = EffectText(cfg, "location");
            if (!string.IsNullOrEmpty(loc))
            {
                ca.LocationId = loc;
                result.Effects["location"] = new FlagValue(loc);
            }

            // ── 写 EventMemory：社交互动（visit/trade/share_info）涉及双方，记忆双方共有 ──
            bool isSocial = ca.Type == "visit" || ca.Type == "trade" || ca.Type == "share_info";
            NpcState target = null;
            if (ca.TargetId != null) state.Npcs.TryGetValue(ca.TargetId, out target);

            if (isSocial && ca.TargetId != null && target != null)
            {
                if (ca.Type == "visit")
                {
                    EventMemory mem = _memory.AddEventMemory(state,
                        n.Identity.Name + "拜访了" + target.Identity.Name, 2,
                        new List<string> { npcId, ca.TargetId }, "npc_visit",
                        new RelationEffect { Familiarity = 5 }, null, null);
                    n.Memory.EventMemoryIds.Add(mem.Id);
                    target.Memory.EventMemoryIds.Add(mem.Id);
                    result.MemoryIds.Add(mem.Id);
                    _log.Add("【拜访】" + n.Identity.Name + " 拜访 " + target.Identity.Name + "（双方熟悉度+）");
                    Trace(state, config, npcId, TraceKind.Relation, new NpcTraceDetail
                    {
                        TargetName = target.Identity.Name,
                        Effect = new Dictionary<string, double> { { "familiarity", 5 } }
                    });
                    Trace(state, config, ca.TargetId, TraceKind.Relation, new NpcTraceDetail
                    {
                        TargetName = n.Identity.Name,
                        Effect = new Dictionary<string, double> { { "familiarity", 5 } }
                    });
                }
                else if (ca.Type == "trade")
                {
                    const int amount = 3;
                    if (n.Resources.LingGu < amount)
                    {
                        // 资源不足 → blocked：不转移灵谷、不写记忆、不产生关系影响，也不记为"完成"
                        result.Status = ResultStatus.Blocked;
                        result.Reason = "灵谷不足（需 " + amount + "，现有 " + n.Resources.LingGu + "）";
                        _log.Add("【交易受阻】" + n.Identity.Name + " 欲向 " + target.Identity.Name + " 购买 "
                            + amount + " 灵谷，但" + result.Reason + "，交易未发生");
                        Trace(state, config, npcId, TraceKind.Blocked, new NpcTraceDetail
                        {
                            Action = ca.Type,
                            TargetName = target.Identity.Name,
                            Reason = result.Reason
                        });
                    }
                    else
                    {
                        n.Resources.LingGu -= amount;
                        target.Resources.LingGu += amount;
                        result.Effects["lingGu"] = new FlagValue(-amount);
                        EventMemory mem = _memory.AddEventMemory(state,
                            n.Identity.Name + "向" + target.Identity.Name + "购买了" + amount + "灵谷", 2,
                            new List<string> { npcId, ca.TargetId }, "npc_trade",
                            new RelationEffect { Debt = 3, Familiarity = 2 }, null, null);
                        n.Memory.EventMemoryIds.Add(mem.Id);
                        target.Memory.EventMemoryIds.Add(mem.Id);
                        result.MemoryIds.Add(mem.Id);
                        _log.Add("【交易】" + n.Identity.Name + " → " + target.Identity.Name + "：" + amount + "灵谷");
                        Trace(state, config, npcId, TraceKind.Relation, new NpcTraceDetail
                        {
                            TargetName = target.Identity.Name,
                            Effect = new Dictionary<string, double>
                            {
                                { "debt", 3 }, { "familiarity", 2 }, { "lingGu", -amount }
                            }
                        });
                        Trace(state, config, ca.TargetId, TraceKind.Relation, new NpcTraceDetail
                        {
                            TargetName = n.Identity.Name,
                            Effect = new Dictionary<string, double>
                            {
                                { "debt", 3 }, { "familiarity", 2 }, { "lingGu", amount }
                            }
                        });
                    }
                }
                else // share_info
                {
                    string shareable = n.Memory.EventMemoryIds.Count > 0
                        ? n.Memory.EventMemoryIds[n.Memory.EventMemoryIds.Count - 1] : null;
                    if (shareable != null)
                    {
                        EventMemory mem = _memory.GetMemById(state, shareable);
                        if (!target.Memory.EventMemoryIds.Contains(shareable))
                            target.Memory.EventMemoryIds.Add(shareable);
                        if (mem != null && !mem.KnownBy.Contains(ca.TargetId))
                            mem.KnownBy.Add(ca.TargetId);
                        result.Effects["sharedMemory"] = new FlagValue(shareable);
                        string text = mem != null ? mem.Text : "(未知)";
                        _log.Add("【传讯】" + n.Identity.Name + " 告诉 " + target.Identity.Name + "：" + text);
                        Trace(state, config, ca.TargetId, TraceKind.Learn, new NpcTraceDetail
                        {
                            FromName = n.Identity.Name,
                            Text = text,
                            MemoryId = shareable
                        });
                    }
                }
            }
            else if (isSocial && ca.TargetId != null)
            {
                // 社交行动的目标已不存在 → failed：不写记忆、不产生关系影响，也不记为"完成"
                result.Status = ResultStatus.Failed;
                result.Reason = "目标不存在（" + ca.TargetId + "）";
                _log.Add("【行动失败】" + n.Identity.Name + " 的" + ActionText(ca) + "未能执行：" + result.Reason);
                Trace(state, config, npcId, TraceKind.Failed, new NpcTraceDetail
                {
                    Action = ca.Type,
                    Reason = result.Reason
                });
            }
            else
            {
                // 非社交行动：写通用记忆（relationEffect 由 data 声明，默认 null）
                RelationEffect relationEffect = ca.Data != null ? ca.Data.RelationEffect : null;
                EventMemory mem = _memory.AddEventMemory(state,
                    n.Identity.Name + "完成了" + ActionText(ca), 1,
                    new List<string> { npcId }, "npc_action", relationEffect, null, null);
                n.Memory.EventMemoryIds.Add(mem.Id);
                result.MemoryIds.Add(mem.Id);
            }

            ca.Result = result;
            // 只有真正成功才记"完成"；blocked / failed 已在各自分支留下受阻/失败记录
            if (result.Status == ResultStatus.Succeeded)
            {
                _log.Add("【行动完成】" + n.Identity.Name + " 完成" + ActionText(ca) + "，效果：" + EffectsJson(result.Effects));
                Trace(state, config, npcId, TraceKind.Complete, new NpcTraceDetail
                {
                    Action = ca.Type,
                    TargetName = (ca.TargetId != null && target != null) ? target.Identity.Name : null,
                    Effects = new Dictionary<string, FlagValue>(result.Effects)
                });
            }

            // 重置为 idle，保留 result 供面板展示
            n.CurrentAction = new CurrentAction
            {
                Type = "idle",
                Status = ActionStatus.Idle,
                TargetId = null,
                LocationId = ca.LocationId,
                StartedAt = null,
                EndsAt = null,
                Data = new ActionData(),
                Result = result
            };
            return result;
        }

        /// <summary>= JS npcTrace（冻结件 L981-990）：只追加记录，不参与任何计算/判定。</summary>
        private void Trace(GameState state, PrototypeConfig config, string npcId, TraceKind kind, NpcTraceDetail detail)
        {
            NpcState n;
            if (!state.Npcs.TryGetValue(npcId, out n)) return;
            GameTime t = state.World.Time;
            n.Trajectory.Add(new NpcTraceEntry
            {
                Day = t.Year + "年" + t.Month + "月" + t.Day + "日",
                AbsDay = _time.ToDays(t, config),
                Kind = kind,
                Detail = detail
            });
        }

        /// <summary>= JS actionText(ca)：labels[ca.type] || ca.type（表在 ActionTemplate，避免重复字面量）。</summary>
        private static string ActionText(CurrentAction ca)
        {
            return ca == null ? null : ActionTemplate.Label(ca.Type);
        }

        private static string EmptyToNull(string s) { return string.IsNullOrEmpty(s) ? null : s; }

        public void UpdateCanalDeadline(GameState state, PrototypeConfig config)
        {
            NpcState n;
            if (!state.Npcs.TryGetValue("sun7",out n) || n.CurrentAction == null || n.CurrentAction.Type != "repair_canal") return;
            int remaining = LivingWorldService.Int(state,"sun_end") - LivingWorldService.Day(state,config);
            n.CurrentAction.EndsAt = _time.AddDays(state.World.Time,Math.Max(0,remaining),config);
        }

        /// <summary>模板效果按 key 取数值（JS `eff[key]`）；未声明返回 0。</summary>
        private static int EffectInt(NpcActionDef cfg, string key)
        {
            List<NpcActionEffectEntry> list = cfg.Effect;
            if (list == null) return 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Key == key) return list[i].Value;
            return 0;
        }

        /// <summary>模板效果按 key 取文本值（如 location 的 "arrived"）；未声明返回 null。</summary>
        private static string EffectText(NpcActionDef cfg, string key)
        {
            List<NpcActionEffectEntry> list = cfg.Effect;
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Key == key) return list[i].TextValue;
            return null;
        }

        /// <summary>= JS `JSON.stringify(result.effects)`（仅用于 LOG 文本，不参与任何判定与比对）。</summary>
        private static string EffectsJson(Dictionary<string, FlagValue> effects)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, FlagValue> kv in effects)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(kv.Key).Append("\":").Append(FlagToJs(kv.Value));
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string FlagToJs(FlagValue v)
        {
            if (v == null) return "null";
            if (v.IsInt) return JsNum.ToJsString(v.AsInt());
            if (v.IsDouble) return JsNum.ToJsString(v.AsDouble());
            if (v.IsBool) return v.AsBool() ? "true" : "false";
            if (v.IsString) return "\"" + v.AsString() + "\"";
            return "null";
        }
    }
}
