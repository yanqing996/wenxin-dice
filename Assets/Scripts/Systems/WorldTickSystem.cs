using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>
    /// WorldTickSystem（迁移规格 §4.5，对应 JS worldTick / advanceTime）。
    /// 职责：只按 §1.4 固定顺序调度；AdvanceTime(N) = 循环 N 次 Tick()。
    /// 输入：GameState、N、PrototypeConfig、ContentDatabase、IRng。
    /// 输出：世界状态推进。
    /// 可改状态：无自身状态；通过被调系统间接修改。
    /// 禁改状态：不承载任何业务规则（铁律⑧）。
    /// 依赖：全部系统（作为唯一调度者）。
    /// 约束：AdvanceTime(N) ≡ N 次 Tick()（铁律⑨）；不得在循环外做批处理优化。
    /// </summary>
    public sealed class WorldTickSystem
    {
        private readonly List<string> _log;                                  // GameRoot.Log（= JS 顶层 LOG）
        private readonly WorldTimeSystem _time = new WorldTimeSystem();
        private readonly PersonalitySystem _personality = new PersonalitySystem();
        private readonly MemorySystem _memory;                               // 与 RelationshipSystem / CurrentActionSystem 共享同一实例
        private readonly CurrentActionSystem _actions;
        private readonly RelationshipSystem _relationships;
        private readonly NpcNpcEventSystem _npcEvents = new NpcNpcEventSystem();
        private readonly NpcDecisionSystem _decisions;
        private readonly NpcReactionSystem _reaction = new NpcReactionSystem();

        /// <summary>
        /// 构造：注入 GameRoot.Log（= JS 顶层 LOG 的同一数组）。
        /// 关系派生与行动完成所用的 MemorySystem 与调度器共享同一实例，保证记忆索引（派生物）在
        /// Tick 内新增记忆后立刻可见（§3.6 / D6）；CurrentActionSystem 也必须拿到同一实例。
        /// </summary>
        public WorldTickSystem(List<string> log)
        {
            _log = log;
            _memory = new MemorySystem();
            _relationships = new RelationshipSystem(_memory);
            _actions = new CurrentActionSystem(log, _memory);
            _decisions = new NpcDecisionSystem(_actions, log);
        }

        /// <summary>
        /// 一次世界推进（= JS worldTick，冻结件 L836-867）。方法体内只允许出现 §1.4 的 7 次系统调用，
        /// 禁止 if / 计算分支（铁律⑧）。
        ///   ① WorldTimeSystem.AdvanceOneDay          → S.world.time.day++（含月/年进位）
        ///   ② PersonalitySystem.RecoverMood(player)  → 玩家心境 +1
        ///   ③ PersonalitySystem.RecoverMood(npcs)    → 全部 NPC 心境 +1（按插入序）
        ///   ④ CurrentActionSystem.UpdateActions      → 到期行动 → 完成
        ///   ⑤ RelationshipSystem.DeriveAll           → 所有 NPC 对（含 player）关系重算
        ///   ⑥ NpcNpcEventSystem.Process              → 冻结件中为空实现占位
        ///   ⑦ NpcDecisionSystem.DecideAll            → 为 idle 的 NPC 决策并启动行动
        /// 说明：④⑦ 分别在 S7/S8 落地前会抛 NotImplementedException —— 顺序与调用形式已按冻结件写死，不再改动。
        /// </summary>
        public void Tick(GameState state, PrototypeConfig config, ContentDatabase content, IRng rng)
        {
            state.World.Time = _time.AdvanceOneDay(state.World.Time, config);   // ①
            _personality.RecoverMood(state.Player, config);                     // ②
            _personality.RecoverMood(state.Npcs, config);                       // ③
            _actions.UpdateActions(state, config, content);                     // ④（S7）
            _relationships.DeriveAll(state, config);                            // ⑤
            _npcEvents.Process(state, config, content);                         // ⑥（空实现）
            _decisions.DecideAll(state, config);                                // ⑦（S8）
        }

        /// <summary>
        /// 推进 N 天（= JS advanceTime，冻结件 L824-831）：只写 for(i&lt;N) Tick()，禁止批量捷径（铁律⑨）；
        /// 循环后追加一行「【时间】推进 N 天 → …（worldTick×N，批量≡逐天）」，再刷新 NPC 反应缓存。
        /// 注意：days &lt;= 0 时 JS 同样不循环、同样 push 该行 —— 本实现保持一致。
        /// </summary>
        public void AdvanceTime(GameState state, int days, PrototypeConfig config, ContentDatabase content, IRng rng)
        {
            for (int i = 0; i < days; i++) Tick(state, config, content, rng);

            GameTime e = state.World.Time;
            _log.Add("【时间】推进 " + days + " 天 → " + e.Year + "年" + e.Month + "月" + e.Day + "日（worldTick×"
                + days + "，批量≡逐天）");

            _reaction.RefreshCurrentReaction(state, config);   // = JS L830（S8 落地前会抛 NIE）
        }

        public void AdvanceChapterDay(GameState state,PrototypeConfig config,ContentDatabase content,IRng rng)
        {
            AdvanceTime(state,1,config,content,rng);
            LivingWorldService.AfterDay(state,config,content,_memory,_relationships);
        }
        public void AssistChapterCanal(GameState state,PrototypeConfig config,ContentDatabase content)
        {
            LivingWorldService.AssistCanal(state,config,content.LivingWorld);
            _actions.UpdateCanalDeadline(state,config);
        }
        public void ReserveChapterSupport(GameState state,PrototypeConfig config)
        {
            NpcState n;
            if(!state.Npcs.TryGetValue("sun7",out n)||n.CurrentAction==null||n.CurrentAction.Status!=ActionStatus.Idle)return;
            int days=LivingWorldService.Int(state,"support_until")-LivingWorldService.Day(state,config);
            if(days>0)_actions.StartAction(state,config,"sun7","secure_rope",null,"duanjianya",days);
        }
    }
}
