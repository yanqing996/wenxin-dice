using System;
using System.Collections.Generic;
using System.Text;
using WenxinMirror.Core;
using WenxinMirror.Npc;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// NpcDecisionSystem（迁移规格 §4.10，对应 JS getNpcGoals / getCandidateActions / canStartNpcAction /
    /// scoreNpcActionParts / scoreNpcAction / chooseNpcAction / decideNpcActions，冻结件 L1171-1340）。
    /// 职责：为 idle 的 NPC 决策并启动行动（只决策，不执行）。
    /// 输入：GameState、PrototypeConfig.npcSelection / npcAction、ContentDatabase。
    /// 输出：选中的 action / target；经 CurrentActionSystem.StartAction 启动。
    /// 可改状态：Npc.LastDecision、Trajectory（诊断）；启动行动经 CurrentActionSystem。
    /// 禁改状态：不得直接改资源/关系/记忆；不得直接写 CurrentAction（只有 CurrentActionSystem.StartAction 写）。
    /// 依赖：CurrentActionSystem（启动）、ActionTemplate、配置候选顺序（声明序，D1）。
    /// 约束（§8.4）：候选遍历严格有序；chooseNpcAction 用严格 &gt; 比较，平局取先出现者。
    /// </summary>
    public sealed class NpcDecisionSystem
    {
        private static readonly string[] SocialTypes = { "visit", "trade", "share_info" };

        private readonly CurrentActionSystem _actions;
        private readonly WorldTimeSystem _time = new WorldTimeSystem();
        private readonly List<string> _log;

        /// <summary>actions / log 必须与 WorldTickSystem 用同一实例（= JS 顶层 LOG 与 startNpcAction）。</summary>
        public NpcDecisionSystem(CurrentActionSystem actions, List<string> log)
        {
            _actions = actions;
            _log = log;
        }

        /// <summary>= JS getNpcGoals：primary 在前，secondary 依序在后。</summary>
        public List<Goal> GetNpcGoals(NpcState npc)
        {
            var list = new List<Goal>();
            if (npc == null || npc.Goals == null) return list;
            if (npc.Goals.Primary != null) list.Add(npc.Goals.Primary);
            if (npc.Goals.Secondary != null)
                for (int i = 0; i < npc.Goals.Secondary.Count; i++)
                    if (npc.Goals.Secondary[i] != null) list.Add(npc.Goals.Secondary[i]);
            return list;
        }

        /// <summary>候选行动（= JS getCandidateActions）：顺序 = CFG.npcAction 声明序。</summary>
        public List<string> GetCandidateActions(GameState state, PrototypeConfig config)
        {
            var list = new List<string>();
            if (config == null || config.NpcAction == null) return list;
            for (int i = 0; i < config.NpcAction.Count; i++)
                if (config.NpcAction[i] != null)
                {
                    string type=config.NpcAction[i].Type;
                    if(type=="repair_canal"||type=="learn_herbs"||type=="teach_class"||type=="secure_rope")continue;
                    list.Add(type);
                }
            return list;
        }

        /// <summary>是否可启动（= JS canStartNpcAction：!!CFG.npcAction[actionType]，不看 npc / target）。</summary>
        public bool CanStartNpcAction(GameState state, PrototypeConfig config, string npcId, string actionType, string targetId)
        {
            return ActionTemplate.Resolve(config, actionType) != null;
        }

        /// <summary>
        /// 评分分项（= JS scoreNpcActionParts，冻结件 L1192-1250）：goal + 人格 + 心境 + 资源 + 关系 + 重复惩罚。
        /// 六项按冻结件的加法次序累加后再 r1（浮点加法次序不可交换，禁止重排）。
        /// 不可评时（NPC 不存在 / 社交无目标）返回 Total = -Infinity（其余分项为 0，冻结件为 undefined）。
        /// </summary>
        public NpcScoreParts ScoreNpcActionParts(GameState state, PrototypeConfig config, string npcId, string actionType, string targetId)
        {
            var parts = new NpcScoreParts();
            NpcState n;
            if (!state.Npcs.TryGetValue(npcId, out n))
            {
                parts.Total = double.NegativeInfinity;
                return parts;
            }
            NpcSelectionConfig sel = config.NpcSelection;
            bool isSocial = IsSocial(actionType);
            if (isSocial && string.IsNullOrEmpty(targetId))
            {
                parts.Total = double.NegativeInfinity;
                return parts;
            }

            // 1 目标权重：Goal 不是 Action，Action 服务于 Goal
            GoalType? goalType = sel.GoalOf(actionType);
            if (goalType.HasValue)
            {
                List<Goal> goals = GetNpcGoals(n);
                for (int i = 0; i < goals.Count; i++)
                    if (goals[i].Type == goalType.Value) parts.Goal += goals[i].Priority;
            }

            // 2 人格倾向（人格是"倾向"不是硬规则）
            for (int i = 0; i < sel.Personality.Count; i++)
            {
                ActionAxisWeights w = sel.Personality[i];
                if (w == null || w.ActionType != actionType) continue;
                for (int j = 0; j < w.Weights.Count; j++)
                {
                    AxisWeight aw = w.Weights[j];
                    parts.Personality += AxisValue(n.Personality, aw.Axis) * aw.Weight;
                }
                break;
            }

            // 3 心境倾向（mood-50 为基准差；负值表示心境低时加分）
            parts.Mood += (n.Mood - 50d) * Scalar(sel.Mood, actionType);

            // 4 资源需求：灵谷低于阈值时，采集加分
            if (actionType == "gather")
            {
                double deficit = Math.Max(0d, sel.LingGuThreshold - n.Resources.LingGu);
                parts.Resource += deficit * sel.GatherResourceBonus;
            }

            // 5 关系倾向：信任越高，拜访意愿越高
            if (actionType == "visit")
            {
                RelationshipState pRel = RelationOf(n, "player");
                parts.Relation += (pRel != null ? pRel.Trust : 0d) * sel.VisitTrustWeight;
            }
            if (isSocial && !string.IsNullOrEmpty(targetId))
            {
                RelationshipState tRel = RelationOf(n, targetId);
                parts.Relation += (tRel != null ? tRel.Familiarity : 0d) * sel.SocialFamiliarityW;
                if (actionType == "trade")
                    parts.Relation += (tRel != null ? tRel.Debt : 0d) * sel.TradeDebtW;
                if (actionType == "share_info")
                {
                    parts.Relation += (tRel != null ? tRel.Trust : 0d) * sel.ShareInfoTrustW;
                    if (n.Memory.EventMemoryIds.Count == 0) parts.Relation -= 100d;
                }
            }

            // 6 最近同行动惩罚（避免死循环）
            string lastType = n.CurrentAction != null && n.CurrentAction.Result != null ? n.CurrentAction.Result.Type : null;
            if (lastType == actionType) parts.Penalty -= sel.RecentActionPenalty;

            parts.Total = JsNum.R1(parts.Goal + parts.Personality + parts.Mood + parts.Resource + parts.Relation + parts.Penalty);
            return parts;
        }

        /// <summary>评分（= JS scoreNpcAction）。</summary>
        public double ScoreNpcAction(GameState state, PrototypeConfig config, string npcId, string actionType, string targetId)
        {
            return ScoreNpcActionParts(state, config, npcId, actionType, targetId).Total;
        }

        /// <summary>
        /// 选择行动（= JS chooseNpcAction，冻结件 L1260-1306）：严格 &gt; 比较，平局取先出现者
        /// （候选序 = CFG.npcAction 声明序；目标序 = NPCS 插入序）。返回 null 表示不决策。
        /// </summary>
        public string ChooseNpcAction(GameState state, PrototypeConfig config, string npcId, out string bestTarget)
        {
            bestTarget = null;
            NpcState n;
            if (!state.Npcs.TryGetValue(npcId, out n)) return null;
            if (n.CurrentAction == null || n.CurrentAction.Status != ActionStatus.Idle) return null;

            List<string> candidates = GetCandidateActions(state, config);
            var filtered = new List<string>();
            for (int i = 0; i < candidates.Count; i++)
                if (CanStartNpcAction(state, config, npcId, candidates[i], null)) filtered.Add(candidates[i]);
            if (filtered.Count == 0) return null;

            var otherIds = new List<string>();
            foreach (KeyValuePair<string, NpcState> kv in state.Npcs)
                if (kv.Key != npcId) otherIds.Add(kv.Key);

            string best = filtered[0];
            double bestScore = double.NegativeInfinity;
            var scores = new Dictionary<string, double>();
            for (int i = 0; i < filtered.Count; i++)
            {
                string a = filtered[i];
                if (IsSocial(a))
                {
                    double bestTS = double.NegativeInfinity;
                    string bestT = null;
                    for (int j = 0; j < otherIds.Count; j++)
                    {
                        double s = ScoreNpcAction(state, config, npcId, a, otherIds[j]);
                        if (s > bestTS) { bestTS = s; bestT = otherIds[j]; }
                    }
                    scores[a] = bestTS;
                    if (bestTS > bestScore) { bestScore = bestTS; best = a; bestTarget = bestT; }
                }
                else
                {
                    double s = ScoreNpcAction(state, config, npcId, a, null);
                    scores[a] = s;
                    if (s > bestScore) { bestScore = s; best = a; bestTarget = null; }
                }
            }

            NpcState target = null;
            if (bestTarget != null) state.Npcs.TryGetValue(bestTarget, out target);
            string targetName = target != null ? target.Identity.Name : null;
            _log.Add("【决策】" + n.Identity.Name + " 选择 " + ActionTemplate.Label(best)
                + (target != null ? "(目标:" + targetName + ")" : "") + "（评分：" + ScoresJson(scores) + "）");

            n.LastDecision = new NpcDecisionSnapshot
            {
                Day = state.World.Time.Year + "年" + state.World.Time.Month + "月" + state.World.Time.Day + "日",
                Action = best,
                TargetId = bestTarget,
                TargetName = targetName,
                Scores = scores,
                Parts = ScoreNpcActionParts(state, config, npcId, best, bestTarget),
                Mood = JsNum.R1(n.Mood),
                LingGu = n.Resources.LingGu,
                Cultivation = n.Cultivation.Level,
                MemoryCount = n.Memory.EventMemoryIds.Count,
                LastAction = n.CurrentAction != null && n.CurrentAction.Result != null ? n.CurrentAction.Result.Type : null,
                Goals = GoalsBrief(n),
                Relations = RelationsBrief(n, state)
            };
            Trace(state, config, npcId, TraceKind.Decision, new NpcTraceDetail
            {
                Action = best,
                TargetName = targetName,
                Scores = scores
            });

            _actions.StartAction(state, config, npcId, best, bestTarget, null);
            return best;
        }

        /// <summary>为所有 idle 的 NPC 决策（= JS decideNpcActions，worldTick 阶段⑦），按插入序遍历。</summary>
        public void DecideAll(GameState state, PrototypeConfig config)
        {
            foreach (KeyValuePair<string, NpcState> kv in state.Npcs)
            {
                if (kv.Value.CurrentAction != null && kv.Value.CurrentAction.Status == ActionStatus.Idle)
                {
                    int duration;
                    string chapterAction=LivingWorldService.ScheduledAction(state,kv.Key,config,out duration);
                    if(chapterAction!=null)
                    {
                        kv.Value.LastDecision=new NpcDecisionSnapshot { Day=state.World.Time.ToString(), Action=chapterAction,
                            Mood=kv.Value.Mood,LingGu=kv.Value.Resources.LingGu,Cultivation=kv.Value.Cultivation.Level,
                            Scores=new Dictionary<string,double>{{chapterAction,1}},Parts=new NpcScoreParts() };
                        if(chapterAction!="available")
                            _actions.StartAction(state,config,kv.Key,chapterAction,null,kv.Key=="sun7"?"lingtian":"qingxuan_outer",duration);
                        continue;
                    }
                    string target;
                    ChooseNpcAction(state, config, kv.Key, out target);
                }
            }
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

        private static bool IsSocial(string actionType)
        {
            for (int i = 0; i < SocialTypes.Length; i++) if (SocialTypes[i] == actionType) return true;
            return false;
        }

        private static double AxisValue(NpcPersonality p, PersonalityAxis axis)
        {
            if (p == null) return 0d;
            if (axis == PersonalityAxis.Compassion) return p.Compassion;
            if (axis == PersonalityAxis.Caution) return p.Caution;
            return p.Worldliness;
        }

        /// <summary>= JS `SEL.mood[actionType] || 0`。</summary>
        private static double Scalar(List<ActionScalar> table, string actionType)
        {
            if (table == null) return 0d;
            for (int i = 0; i < table.Count; i++)
                if (table[i] != null && table[i].ActionType == actionType) return table[i].Value;
            return 0d;
        }

        /// <summary>= JS `n.relationships[key] || null`。</summary>
        private static RelationshipState RelationOf(NpcState n, string key)
        {
            if (key == null) return null;
            RelationshipState r;
            return n.Relationships.TryGetValue(key, out r) ? r : null;
        }

        private static List<GoalBrief> GoalsBrief(NpcState n)
        {
            var list = new List<GoalBrief>();
            if (n.Goals == null) return list;
            if (n.Goals.Primary != null)
                list.Add(new GoalBrief { Type = n.Goals.Primary.Type, Priority = n.Goals.Primary.Priority });
            if (n.Goals.Secondary != null)
                for (int i = 0; i < n.Goals.Secondary.Count; i++)
                    if (n.Goals.Secondary[i] != null)
                        list.Add(new GoalBrief { Type = n.Goals.Secondary[i].Type, Priority = n.Goals.Secondary[i].Priority });
            return list;
        }

        /// <summary>
        /// = JS lastDecision.relations：relationships 中除 "player" 外、且四维至少一项非 0 的项。
        /// who = NPCS[k]?.identity.name ?? k。
        /// </summary>
        private static List<NpcRelationBrief> RelationsBrief(NpcState n, GameState state)
        {
            var list = new List<NpcRelationBrief>();
            foreach (KeyValuePair<string, RelationshipState> kv in n.Relationships)
            {
                if (kv.Key == "player") continue;
                RelationshipState r = kv.Value;
                if (r == null) continue;
                if (r.Trust == 0d && r.Familiarity == 0d && r.Debt == 0d && r.Grievance == 0d) continue;
                NpcState other;
                string who = state.Npcs.TryGetValue(kv.Key, out other) && other.Identity != null
                    ? other.Identity.Name : kv.Key;
                list.Add(new NpcRelationBrief
                {
                    Who = who, Attitude = r.Attitude, Trust = r.Trust,
                    Familiarity = r.Familiarity, Debt = r.Debt, Grievance = r.Grievance
                });
            }
            return list;
        }

        /// <summary>
        /// = JS `JSON.stringify(scores)`（仅用于 LOG 文本）。JS 的 -Infinity 经 JSON 序列化为 null，
        /// 本方法保持一致（LOG 不参与等价比对，§9.3）。
        /// </summary>
        private static string ScoresJson(Dictionary<string, double> scores)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, double> kv in scores)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(kv.Key).Append("\":");
                if (double.IsInfinity(kv.Value)) sb.Append("null");
                else sb.Append(JsNum.ToJsString(kv.Value));
            }
            sb.Append('}');
            return sb.ToString();
        }
    }
}
