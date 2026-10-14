using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Save
{
    /// <summary>
    /// 存档 DTO ↔ 运行时状态的双向映射（迁移规格 §5.1 存档层 / 铁律⑪）。
    /// 仅在顶层做剔除与投影（World.Actors 不序列化；Npcs 单独一处序列化）；
    /// 子结构直接复用 State 层类型，不做深拷贝（存档是只读快照）。
    /// 唯一职责：字段搬运；不做任何校验或业务逻辑。
    /// </summary>
    public static class SaveMapper
    {
        // ── GameState → SaveDto（Serialize 方向）──

        public static SaveDto ToDto(GameState state)
        {
            return new SaveDto
            {
                Step = state.Step,
                Phase = state.Phase,
                Feedback = state.Feedback,
                DiceResult = state.DiceResult,
                ChoiceConflict = state.ChoiceConflict,
                ChoiceHeal = state.ChoiceHeal,
                CurrentNpcReaction = state.CurrentNpcReaction,
                Player = ToDto(state.Player),
                World = ToDto(state.World)
            };
        }

        public static PlayerDto ToDto(PlayerState p)
        {
            return new PlayerDto
            {
                Identity = p.Identity,
                Ability = p.Ability,
                Cultivation = p.Cultivation,
                InnateTraits = p.InnateTraits,
                Personality = p.Personality,
                Mood = p.Mood,
                Life = p.Life,
                Goals = p.Goals,
                Resources = p.Resources,
                Location = p.Location,
                Items = p.Items,
                Memory = p.Memory,
                Relationships = p.Relationships,
                CurrentAction = p.CurrentAction,
                Flags = p.Flags,
                QuizT = p.QuizT,
                Breakthrough = p.Breakthrough,
                FinalDemon = p.FinalDemon,
                Transformed = p.Transformed,
                AcceptAns = p.AcceptAns
            };
        }

        public static WorldDto ToDto(WorldState w)
        {
            return new WorldDto
            {
                Time = w.Time,
                Memory = w.Memory
                // Actors 不序列化（铁律⑪）
            };
        }

        public static NpcDto ToDto(NpcState n)
        {
            return new NpcDto
            {
                Identity = n.Identity,
                Ability = n.Ability,
                Cultivation = n.Cultivation,
                InnateTraits = n.InnateTraits,
                Personality = n.Personality,
                Mood = n.Mood,
                Life = n.Life,
                Goals = n.Goals,
                Resources = n.Resources,
                Memory = n.Memory,
                Relationships = n.Relationships,
                CurrentAction = n.CurrentAction,
                Trajectory = n.Trajectory,
                LastDecision = n.LastDecision
            };
        }

        // ── SaveDto → GameState（Load 方向）──

        public static GameState ToState(SaveDto dto)
        {
            var state = new GameState
            {
                Step = dto.Step,
                Phase = dto.Phase,
                Feedback = dto.Feedback,
                DiceResult = dto.DiceResult,
                ChoiceConflict = dto.ChoiceConflict,
                ChoiceHeal = dto.ChoiceHeal,
                CurrentNpcReaction = dto.CurrentNpcReaction,
                Player = ToState(dto.Player),
                World = ToState(dto.World)
            };
            return state;
        }

        public static PlayerState ToState(PlayerDto d)
        {
            return new PlayerState
            {
                Identity = d.Identity,
                Ability = d.Ability,
                Cultivation = d.Cultivation,
                InnateTraits = d.InnateTraits,
                Personality = d.Personality,
                Mood = d.Mood,
                Life = d.Life,
                Goals = d.Goals,
                Resources = d.Resources ?? new Dictionary<string, int>(),
                Location = d.Location,
                Items = d.Items ?? new Dictionary<string, int>(),
                Memory = d.Memory ?? new MemoryRefs(),
                Relationships = d.Relationships ?? new Dictionary<string, RelationshipState>(),
                CurrentAction = d.CurrentAction,
                Flags = d.Flags ?? new Dictionary<string, FlagValue>(),
                QuizT = d.QuizT ?? new Dictionary<PersonalityAxis, double>(),
                Breakthrough = d.Breakthrough,
                FinalDemon = d.FinalDemon,
                Transformed = d.Transformed,
                AcceptAns = d.AcceptAns
            };
        }

        public static WorldState ToState(WorldDto d)
        {
            return new WorldState
            {
                Time = d.Time,
                Memory = d.Memory ?? new WorldMemoryStore()
                // Actors 在 Load 末尾由 SaveService 重绑
            };
        }

        public static NpcState ToState(NpcDto d)
        {
            return new NpcState
            {
                Identity = d.Identity,
                Ability = d.Ability,
                Cultivation = d.Cultivation,
                InnateTraits = d.InnateTraits,
                Personality = d.Personality,
                Mood = d.Mood,
                Life = d.Life,
                Goals = d.Goals,
                Resources = d.Resources,
                Memory = d.Memory ?? new MemoryRefs(),
                Relationships = d.Relationships ?? new Dictionary<string, RelationshipState>(),
                CurrentAction = d.CurrentAction,
                Trajectory = d.Trajectory ?? new List<NpcTraceEntry>(),
                LastDecision = d.LastDecision
            };
        }
    }
}
