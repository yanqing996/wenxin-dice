using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// RelationshipSystem（迁移规格 §4.3，对应 JS deriveRelationship）。
    /// 职责：从记忆（按 effectKey 选视角）重算六维关系；维护 keyMemoryIds。
    /// 输入：actor（PlayerState 或 NpcState）、targetId、effectKey（"relationEffect" / "playerRelationEffect"）、GameState。
    /// 输出：就地写入 actor.Relationships[targetId]。
    /// 可改状态：仅该 actor 的 Relationships[targetId]。
    /// 禁改状态：记忆、时间、人格、资源、任何其他 actor；
    ///           任何系统不得直接写 RelationshipState 的 trust/debt/grievance/familiarity，只能写记忆（§4 通用禁令）。
    /// 依赖：MemorySystem、WorldTimeSystem。
    /// 约束：无独立时间衰减（铁律③）；trust/familiarity/debt/grievance 各自 clamp 0..100，attitude 线性组合 clamp -100..100。
    /// </summary>
    public sealed class RelationshipSystem
    {
        /// <summary>记忆读取依赖（GetMemById / GetMemoryWeight）。构造注入（§4.3 依赖声明）。</summary>
        private readonly MemorySystem _memory;

        public RelationshipSystem(MemorySystem memory)
        {
            _memory = memory;
        }

        /// <summary>玩家对某目标的关系重算。</summary>
        public RelationshipState Derive(PlayerState actor, string targetId, string effectKey, GameState state, PrototypeConfig config)
        {
            return DeriveCore(actor.Relationships, actor.Memory, targetId, effectKey, state, config);
        }

        /// <summary>NPC 对某目标的关系重算。</summary>
        public RelationshipState Derive(NpcState actor, string targetId, string effectKey, GameState state, PrototypeConfig config)
        {
            return DeriveCore(actor.Relationships, actor.Memory, targetId, effectKey, state, config);
        }

        /// <summary>worldTick 阶段⑤：所有 NPC 对（含 player）关系重算。</summary>
        public void DeriveAll(GameState state, PrototypeConfig config)
        {
            NpcRegistry npcs = state.Npcs;
            foreach (string id in npcs.Keys)
            {
                NpcState actor = npcs[id];
                foreach (string tid in npcs.Keys)
                {
                    if (tid == id) continue;
                    Derive(actor, tid, "relationEffect", state, config);
                }
                Derive(actor, "player", "relationEffect", state, config);
            }
        }

        /// <summary>
        /// = JS deriveRelationship 主体：仅由 actor.Memory.EventMemoryIds 顺序累加，无独立时间衰减（铁律③）。
        /// keyIds 需同时满足「该视角 relationEffect 存在」且 importance ≥ keyMemoryImportance。
        /// </summary>
        private RelationshipState DeriveCore(Dictionary<string, RelationshipState> relationships, MemoryRefs memory,
            string targetId, string effectKey, GameState state, PrototypeConfig config)
        {
            string key = string.IsNullOrEmpty(effectKey) ? "relationEffect" : effectKey;   // effectKey || "relationEffect"
            bool playerView = key == "playerRelationEffect";

            RelationshipState rel;
            if (!relationships.TryGetValue(targetId, out rel) || rel == null)
            {
                rel = new RelationshipState();   // { attitude:0, trust:0, familiarity:0, debt:0, grievance:0, keyMemoryIds:[] }
            }

            double trust = 0, familiarity = 0, debt = 0, grievance = 0;
            var keyIds = new List<string>();

            List<string> ids = memory.EventMemoryIds;
            for (int i = 0; i < ids.Count; i++)
            {
                EventMemory mem = _memory.GetMemById(state, ids[i]);
                if (mem == null) continue;                                       // mem && mem[key]
                RelationEffect eff = playerView ? mem.PlayerRelationEffect : mem.RelationEffect;
                if (eff == null) continue;

                double w = _memory.GetMemoryWeight(mem, state.World.Time, config);
                trust += (eff.Trust ?? 0) * w;
                familiarity += (eff.Familiarity ?? 0) * w;
                debt += (eff.Debt ?? 0) * w;
                grievance += (eff.Grievance ?? 0) * w;
                if (mem.Importance >= config.Npc.KeyMemoryImportance) keyIds.Add(mem.Id);
            }

            rel.Trust = JsNum.Clamp(trust, 0, 100);
            rel.Familiarity = JsNum.Clamp(familiarity, 0, 100);
            rel.Debt = JsNum.Clamp(debt, 0, 100);
            rel.Grievance = JsNum.Clamp(grievance, 0, 100);
            rel.Attitude = JsNum.Clamp(
                rel.Trust * config.Npc.AttitudeTrustW
                + rel.Debt * config.Npc.AttitudeDebtW
                - rel.Grievance * config.Npc.AttitudeGrievanceW, -100, 100);
            rel.KeyMemoryIds = keyIds;
            relationships[targetId] = rel;
            return rel;
        }
    }
}
