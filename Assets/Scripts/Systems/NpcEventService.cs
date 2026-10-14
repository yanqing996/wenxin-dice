using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// NpcEventService（S13）：NPC 事件接入入口——S11 PlayerActionService 的 NPC 对称门面。
    /// 定位为纯编排：本类不承载任何新规则，NPC 事件的效果/记忆/关系语义逐行对齐
    /// 冻结件 completeNpcAction（L1040-1159），仅把参数来源由硬编码 cfg 换成数据（npc-events.json）。
    ///
    /// 冻结语义对照：
    ///   cultivation → n.Cultivation.Level = Math.Min(9, level+delta)（D10 NPC 硬编码上限 9；静默封顶，不 blocked）
    ///   lingGu      → n.Resources.LingGu += delta（不足 → blocked，= 冻结交易受阻，零副作用）
    ///   spiritStone → n.Resources.SpiritStone += delta
    ///   mood        → n.Mood = clamp(n.Mood+delta, 0, 100)
    ///   memory      → AddEventMemory + 双方引用 + 双向 Derive（= EventSystem.WriteEventMemory 的双向落地模式）
    /// 三态：success / blocked（前置不满足或资源不足，零副作用）/ failed（声明目标不存在，零互动副作用）。
    /// 注：visit/trade/share_info 的自身效果在配置中为空，故「全量预检→应用」原子化与冻结结算完全等价。
    /// </summary>
    public sealed class NpcEventService
    {
        private readonly MemorySystem _memory;
        private readonly RelationshipSystem _relationship;
        private readonly List<string> _log;

        public NpcEventService(MemorySystem memory, RelationshipSystem relationship, List<string> log)
        {
            _memory = memory;
            _relationship = relationship;
            _log = log;
        }

        /// <summary>某 NPC 当前可触发的事件（ActorId 匹配且事件前置通过），按数据表顺序。</summary>
        public List<NpcEventDefinition> AvailableEvents(GameState state, string npcId, ContentDatabase content)
        {
            var list = new List<NpcEventDefinition>();
            foreach (NpcEventDefinition ev in content.NpcEvents)
            {
                if (ev.ActorId != npcId) continue;
                if (ev.ConditionStatic.HasValue && !ev.ConditionStatic.Value) continue;
                list.Add(ev);
            }
            return list;
        }

        /// <summary>取 NPC 事件定义（按 id）。</summary>
        public NpcEventDefinition FindEvent(ContentDatabase content, string evId)
        {
            foreach (NpcEventDefinition ev in content.NpcEvents)
                if (ev.Id == evId) return ev;
            return null;
        }

        /// <summary>
        /// NPC 触发事件选项（id 版）：按 evId 查表 → ActorId 校验 → 核心执行。
        /// NPC/事件/选项不匹配或 ActorId 串用 → null（零副作用，防呆）。
        /// </summary>
        public ActionResult RunNpcEvent(GameState state, string npcId, string evId, string optId,
            PrototypeConfig config, ContentDatabase content)
        {
            if (!state.Npcs.ContainsKey(npcId)) return null;
            NpcEventDefinition ev = FindEvent(content, evId);
            if (ev == null || ev.ActorId != npcId) return null;
            return RunNpcEvent(state, npcId, ev, optId, config, content);
        }

        /// <summary>
        /// NPC 触发事件选项（核心版，直接接收事件定义）。
        /// 前置不满足 / 效果不支持 / 资源不足 → blocked；目标不存在 → failed；否则 success。
        /// </summary>
        public ActionResult RunNpcEvent(GameState state, string npcId, NpcEventDefinition ev, string optId,
            PrototypeConfig config, ContentDatabase content)
        {
            if(string.IsNullOrEmpty(npcId))return null;
            NpcState n;
            if (!state.Npcs.TryGetValue(npcId, out n)) return null;
            if (ev == null || ev.ActorId != npcId) return null;
            NpcEventOption opt = null;
            foreach (NpcEventOption o in ev.Options)
                if (o.Id == optId) { opt = o; break; }
            if (opt == null) return null;

            var res = new ActionResult
            {
                Source = "npcEvent",
                ActorId = npcId,
                Type = ev.Id,
                OptionId = opt.Id,
                Status = ResultStatus.Succeeded,
                Reason = null,
                Check = null,
                Tier = null,
                Score = null,
                Effects = new Dictionary<string, FlagValue>(),
                MemoryIds = new List<string>(),
                At = state.World.Time
            };

            // ① 前置条件（事件级 + 选项级）→ blocked
            if ((ev.ConditionStatic.HasValue && !ev.ConditionStatic.Value)
                || (opt.ConditionStatic.HasValue && !opt.ConditionStatic.Value))
            {
                res.Status = ResultStatus.Blocked;
                res.Reason = "前置条件不满足";
                _log.Add("【NPC事件受阻】" + n.Identity.Name + "｜" + ev.Title + "｜" + res.Reason);
                return res;
            }

            // ② 目标解析：声明目标但世界中不存在 → failed（= 冻结「目标不存在」，不写互动记忆/关系）
            string targetId = string.IsNullOrEmpty(ev.TargetId) ? null : ev.TargetId;
            bool targetIsPlayer = targetId == "player";
            NpcState targetNpc = null;
            if (targetId != null && !targetIsPlayer)
            {
                if (!state.Npcs.TryGetValue(targetId, out targetNpc) || targetNpc == null)
                {
                    res.Status = ResultStatus.Failed;
                    res.Reason = "目标不存在（" + targetId + "）";
                    _log.Add("【NPC事件失败】" + n.Identity.Name + "｜" + ev.Title + "｜" + res.Reason);
                    return res;
                }
            }

            // ③ 全量效果预检（原子：任一不可行 → 整条 blocked，世界不变）
            string onceKey="npc_once_"+ev.Id+"_"+opt.Id;
            bool chapter=LivingWorldService.Enabled(state);
            if((opt.Once&&LivingWorldService.Int(state,onceKey)==1) || DailyActionService.ApLeft(state)<opt.PlayerAp)
            {
                res.Status=ResultStatus.Blocked;res.Reason=opt.Once&&LivingWorldService.Int(state,onceKey)==1?
                    "这次讲解已经完成，不能重复领取进展":"今日行动不足";return res;
            }
            var effects = opt.Effects ?? new List<EffectDef>();
            string todayKey="npc_day_"+ev.Id;int today=LivingWorldService.Day(state,config);FlagValue lastVisit;
            if(state.Player.Flags.TryGetValue(todayKey,out lastVisit)&&lastVisit.IsInt&&lastVisit.AsInt()==today)
            {res.Status=ResultStatus.Blocked;res.Reason="今日已谈过这件事，明日再来，不会重复领取回应。";return res;}
            if((opt.PayLingGu>0||!string.IsNullOrEmpty(opt.GiftItem))&&ev.TargetId!="player")
            {res.Status=ResultStatus.Blocked;res.Reason="交付未指定玩家。";return res;}
            if(opt.PayLingGu>n.Resources.LingGu)
            {res.Status=ResultStatus.Blocked;res.Reason="对方灵谷不足，尚未收取行动。";return res;}
            if(!string.IsNullOrEmpty(opt.GiftItem))
            {
                bool known=false;foreach(var item in content.Items)if(item.Id==opt.GiftItem)known=true;
                if(!known){res.Status=ResultStatus.Blocked;res.Reason="交付物品未注册。";return res;}
                if(LivingWorldService.Int(state,"gift_delivered_"+ev.Id)==1)
                {res.Status=ResultStatus.Blocked;res.Reason="这件物品已经交给你。";return res;}
            }
            for (int i = 0; i < effects.Count; i++)
            {
                string reason = PrecheckEffect(effects[i], n);
                if (reason != null)
                {
                    res.Status = ResultStatus.Blocked;
                    res.Reason = reason;
                    _log.Add("【NPC事件受阻】" + n.Identity.Name + "｜" + ev.Title + "｜" + reason);
                    return res;
                }
            }

            // ④ 应用效果（按数据顺序；语义 = 冻结 completeNpcAction 的自身效果段）
            state.Player.Flags[todayKey]=new FlagValue(today);
            {
                if(opt.Once)LivingWorldService.Set(state,onceKey,1);
                if(opt.PlayerAp>0)state.Player.Flags[DailyActionService.FlagAp]=new FlagValue(DailyActionService.ApLeft(state)-opt.PlayerAp);
            }
            for (int i = 0; i < effects.Count; i++)
                ApplyEffect(effects[i], n, res, state, npcId, content);
            if(opt.PayLingGu>0)
            {
                n.Resources.LingGu-=opt.PayLingGu;int balance;state.Player.Resources.TryGetValue("lingGu",out balance);
                state.Player.Resources["lingGu"]=balance+opt.PayLingGu;res.Effects["player_lingGu"]=new FlagValue(opt.PayLingGu);
            }
            if(!string.IsNullOrEmpty(opt.GiftItem))
            {
                int held;state.Player.Items.TryGetValue(opt.GiftItem,out held);state.Player.Items[opt.GiftItem]=held+1;
                LivingWorldService.Set(state,"gift_delivered_"+ev.Id,1);res.Effects["player_item_"+opt.GiftItem]=new FlagValue(1);
            }

            // ⑤ 记忆 + 关系（= 冻结社交结算：双方共有记忆，关系只能由记忆派生）
            if (opt.Memory != null)
            {
                MemorySpec spec = opt.Memory;
                var involved = targetId != null
                    ? new List<string> { npcId, targetId }
                    : new List<string> { npcId };
                EventMemory mem = _memory.AddEventMemory(state,
                    spec.Text,
                    spec.Importance ?? 1,
                    involved,
                    string.IsNullOrEmpty(spec.Type) ? "npc_event" : spec.Type,
                    spec.RelationEffect,
                    null,
                    spec.PlayerRelationEffect);

                AddIdDistinct(n.Memory.EventMemoryIds, mem.Id);
                res.MemoryIds.Add(mem.Id);

                if (targetIsPlayer)
                {
                    AddIdDistinct(state.Player.Memory.EventMemoryIds, mem.Id);
                    _relationship.Derive(n, "player", "relationEffect", state, config);
                    _relationship.Derive(state.Player, npcId, "playerRelationEffect", state, config);
                }
                else if (targetNpc != null)
                {
                    AddIdDistinct(targetNpc.Memory.EventMemoryIds, mem.Id);
                    _relationship.Derive(n, targetId, "relationEffect", state, config);
                    _relationship.Derive(targetNpc, npcId, "relationEffect", state, config);
                }
            }

            _log.Add("【NPC事件】" + n.Identity.Name + "｜" + ev.Title + "｜status=success（source=npcEvent）｜effects="
                + EffectsJson(res.Effects));
            return res;
        }

        // ── 预检/应用 ──────────────────────────────────────────────────────

        /// <summary>预检单个效果；null=可行，非 null=受阻原因。</summary>
        private static string PrecheckEffect(EffectDef eff, NpcState n)
        {
            int delta = (int)eff.Delta;
            if (eff.Kind == EffectKind.Mood) return null;
            if (eff.Kind == EffectKind.Cultivation) return null;   // 冻结语义：静默 min(9) 封顶
            if (eff.Kind == EffectKind.Resource)
            {
                if (eff.Key != "lingGu" && eff.Key != "spiritStone")
                    return "NPC事件不支持的资源：" + eff.Key;
                int cur = eff.Key == "spiritStone" ? n.Resources.SpiritStone : n.Resources.LingGu;
                int next = cur + delta;
                if (next < 0)
                {
                    string name = eff.Key == "spiritStone" ? "灵石" : "灵谷";
                    return name + "不足（需 " + (-delta) + "，现有 " + cur + "）";
                }
                return null;
            }
            return "NPC事件不支持的效果种类：" + eff.Kind.ToJs();
        }

        /// <summary>应用单个效果（= 冻结 completeNpcAction 自身效果）。</summary>
        private static void ApplyEffect(EffectDef eff, NpcState n, ActionResult res, GameState state, string npcId, ContentDatabase content)
        {
            int delta = (int)eff.Delta;
            if (eff.Kind == EffectKind.Mood)
            {
                n.Mood = JsNum.Clamp(n.Mood + delta, 0, 100);
                Accumulate(res, "mood", eff.Delta);
            }
            else if (eff.Kind == EffectKind.Cultivation)
            {
                // = JS n.cultivation.level = Math.min(9, n.cultivation.level + eff.cultivation)
                if(LivingWorldService.Enabled(state) && content.LivingWorld!=null)
                {
                    int before=n.Cultivation.Level,progress=LivingWorldService.Int(state,"practice_"+npcId);
                    LivingWorldService.Practice(state,npcId,delta,content.LivingWorld);
                    Accumulate(res,"practice_progress",LivingWorldService.Int(state,"practice_"+npcId)-progress);
                    if(n.Cultivation.Level!=before)Accumulate(res,"cultivation",n.Cultivation.Level-before);
                }
                else
                {
                    n.Cultivation.Level = Math.Min(9, n.Cultivation.Level + delta);
                    Accumulate(res, "cultivation", eff.Delta);
                }
            }
            else if (eff.Kind == EffectKind.Resource)
            {
                if (eff.Key == "spiritStone") n.Resources.SpiritStone += delta;
                else n.Resources.LingGu += delta;
                Accumulate(res, eff.Key, eff.Delta);
            }
        }

        /// <summary>res.Effects[key] 累加声明值（= 冻结 result.effects 口径，多个同键相加）。</summary>
        private static void Accumulate(ActionResult res, string key, double delta)
        {
            FlagValue old;
            double cur = res.Effects.TryGetValue(key, out old) && old != null
                ? (old.IsDouble ? old.AsDouble() : (old.IsInt ? old.AsInt() : 0))
                : 0;
            res.Effects[key] = new FlagValue(JsNum.R1(cur + delta));
        }

        private static void AddIdDistinct(List<string> ids, string id)
        {
            if (!ids.Contains(id)) ids.Add(id);
        }

        /// <summary>= 冻结风格 JSON.stringify(result.effects)，仅用于 LOG 文本。</summary>
        private static string EffectsJson(Dictionary<string, FlagValue> effects)
        {
            if (effects == null || effects.Count == 0) return "{}";
            var sb = new System.Text.StringBuilder("{");
            bool first = true;
            foreach (KeyValuePair<string, FlagValue> kv in effects)
            {
                if (!first) sb.Append(",");
                first = false;
                sb.Append('"').Append(kv.Key).Append("\":");
                FlagValue v = kv.Value;
                if (v == null) sb.Append("null");
                else if (v.IsDouble) sb.Append(JsNum.ToJsString(v.AsDouble()));
                else if (v.IsInt) sb.Append(JsNum.ToJsString(v.AsInt()));
                else if (v.IsBool) sb.Append(v.AsBool() ? "true" : "false");
                else if (v.IsString) sb.Append('"').Append(v.AsString()).Append('"');
            }
            sb.Append("}");
            return sb.ToString();
        }
    }
}
