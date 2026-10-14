using System;
using System.Collections.Generic;

namespace WenxinMirror.Core
{
    /// <summary>
    /// 组装根（场景级），对应冻结件顶层 S / LOG / NPCS 的唯一持有者（迁移规格 §1.2）。
    /// 持有 State / Config / Content / Rng 四个字段（构造函数注入）。
    /// 唯一赋值点：Reset()（= JS reset()）/ SaveSystem.Load()。
    /// 非 MonoBehaviour，保持 Unity 无关。
    /// </summary>
    public sealed class GameRoot
    {
        /// <summary>唯一运行时聚合实例。对应 JS 顶层 let S。</summary>
        public State.GameState State;

        /// <summary>只读配置（对应 JS CFG）。</summary>
        public PrototypeConfig Config;

        /// <summary>只读内容表（EVENTS/QUIZ/REALMS/RESOURCES/ITEMS/LOCATIONS/PLAYER_INIT/NPC 初始）。</summary>
        public ContentDatabase Content;

        /// <summary>唯一随机源（注入，不入档，铁律⑫）。</summary>
        public IRng Rng;

        /// <summary>
        /// 诊断日志（对应 JS 顶层 let LOG；迁移规格 §2.1 #25）。不入等价比对（§9.4 允许表示层差异）。
        /// 语义等同 JS `reset()` 里的 `LOG = []`：本工程内保持引用稳定，改用 Clear() 清空（内容等价）。
        /// </summary>
        public List<string> Log = new List<string>();

        public GameRoot(State.GameState state, PrototypeConfig config, ContentDatabase content, IRng rng)
        {
            State = state;
            Config = config;
            Content = content;
            Rng = rng;
        }

        /// <summary>
        /// = JS reset()，S2 实现。构造初始 GameState / NpcRegistry，并建立 World.Actors 引用同一性（§1.2 / 铁律⑪）。
        /// 玩家 / NPC 初始数据一律来自 Content（配置层），本方法不硬编码任何初始数据（§5.3 原则 5）。
        /// RNG 挂在 GameRoot 上，reset() 不碰它（铁律⑫）；派生索引随新 GameState 自然清空（D6）。
        /// </summary>
        public void Reset()
        {
            Log.Clear();   // = JS reset() 内的 `LOG = []`（保持引用稳定，内容等价）
            var state = new State.GameState();

            // —— 流程 / UI 状态（不属于任何实体），对应 JS reset() 顶部字面量 ——
            state.Step = 0;
            state.Phase = "quiz";
            state.Feedback = null;
            state.DiceResult = null;
            state.ChoiceConflict = false;
            state.ChoiceHeal = false;
            state.CurrentNpcReaction = null;

            // —— PlayerState：与 NPCState 同构，由配置 + 人格核心初始字面量组装 ——
            state.Player = BuildPlayer(Content.PlayerInit);

            // —— WorldState ——
            state.World = new State.WorldState();
            state.World.Time = new State.GameTime(1, 1, 1);                    // { year:1, month:1, day:1 }
            state.World.Memory = new State.WorldMemoryStore();                 // eventMemories / worldMemories 均空

            // —— NPCS：由 npc-init.json 按数组顺序创建（顺序即插入序，D1）——
            state.Npcs = Npc.NpcFactory.CreateAll(Content.NpcInit);

            // v0.6-A：S.world.actors = NPCS（同一引用，非副本）。这里是唯一赋值点（铁律⑪ / §8.5）。
            state.World.Actors = state.Npcs;

            State = state;
        }

        /// <summary>由 player-init.json 构建 PlayerState；人格核心输出按冻结件字面量初始化。</summary>
        private static State.PlayerState BuildPlayer(Data.PlayerInitConfig init)
        {
            if (init == null) init = new Data.PlayerInitConfig();
            var player = new State.PlayerState();

            // 一律深拷贝：init 属于只读配置层，Reset() 必须每次产出全新世界（详见 NpcFactory.Create 说明）。
            player.Identity = init.Identity != null ? init.Identity.Clone() : new State.Identity();
            player.Ability = init.Ability != null ? init.Ability.Clone() : new State.Ability();
            player.Cultivation = init.Cultivation != null ? init.Cultivation.Clone() : new State.CultivationState();
            player.InnateTraits = init.InnateTraits != null ? init.InnateTraits.Clone() : new State.InnateTraits();
            player.Mood = init.Mood;
            player.Life = init.Life != null ? init.Life.Clone() : new State.LifeState();
            player.Goals = init.Goals != null ? init.Goals.Clone() : new State.GoalSet();
            player.Location = init.Location;

            // 玩家特有扩展：人格核心输出（JS reset() 字面量，非配置）
            player.Personality = new State.PlayerPersonality();
            foreach (string axis in JsNames.AxisOrder)   // AXES 顺序 = 慈悲, 谨慎, 世故
            {
                player.Personality.Axes[JsNames.AxisFromJs(axis)] = new State.AxisState { T = 0, C = 0, Doubt = 0 };
            }

            player.Resources = init.Resources != null
                ? new Dictionary<string, int>(init.Resources)
                : new Dictionary<string, int>();
            player.Items = init.Items != null
                ? new Dictionary<string, int>(init.Items)
                : new Dictionary<string, int>();
            player.Memory = new State.MemoryRefs();
            player.Relationships = new Dictionary<string, State.RelationshipState>();
            player.CurrentAction = IdleAction();
            player.Flags = new Dictionary<string, State.FlagValue>();
            player.QuizT = new Dictionary<PersonalityAxis, double>();
            player.Breakthrough = null;
            player.FinalDemon = 0;
            player.Transformed = 0;
            player.AcceptAns = null;
            return player;
        }

        /// <summary>idle 初始行动（对应 JS `{ type:"idle", status:"idle", …, data:{}, result:null }`）。</summary>
        private static State.CurrentAction IdleAction()
        {
            return new State.CurrentAction
            {
                Type = "idle",
                Status = ActionStatus.Idle,
                TargetId = null,
                LocationId = null,
                StartedAt = null,
                EndsAt = null,
                Data = new State.ActionData(),
                Result = null
            };
        }
    }
}
