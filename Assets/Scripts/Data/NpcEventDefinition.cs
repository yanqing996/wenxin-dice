using System;
using System.Collections.Generic;

namespace WenxinMirror.Data
{
    // S13：NPC 事件内容定义（新增内容表，不触碰冻结的玩家 EventData 结构）。
    // 设计依据：冻结件中 NPC 作为行为主体的唯一结算路径是 completeNpcAction——
    // NPC 事件的效果/记忆/关系语义逐行对齐该冻结函数，只是参数来自数据（数据驱动原则）。
    // 本 DTO 是纯内容配置，不是新系统：NpcEventService 只是编排门面（同 S11 PlayerActionService 模式）。

    /// <summary>
    /// NPC 事件定义（Assets/Data/Events/npc-events.json）。
    /// 与玩家 EventData 同构部分：id/title/text/options；NPC 特有：ActorId（行为主体）、TargetId（目标）。
    /// </summary>
    [Serializable]
    public sealed class NpcEventDefinition
    {
        public string Id;
        public string ActorId;       // 行为 NPC id（必填，RunNpcEvent 会校验与调用 npcId 一致）
        public string Title;
        public string Text;
        public List<DialogueLine> Dialogue;
        public string TargetId;      // 目标 id："player" / 其它 NPC id / null（独行事件）
        public bool? ConditionStatic;   // 事件级前置（可空=恒通过）
        public List<NpcEventOption> Options = new List<NpcEventOption>();
    }

    /// <summary>NPC 事件选项：仅复用冻结 NPC 结算支持的效果面（mood / cultivation / resource）+ 记忆。</summary>
    [Serializable]
    public sealed class NpcEventOption
    {
        public string Id;
        public string Text;
        public string Reply;
        public int PlayerAp;          // 新章节中明确的玩家行动成本，缺省0
        public bool Once;             // 作者声明一次性授课／领悟，不是通用聊天冷却
        public string GiftItem;       // NPC自带剧情物品，交付一次
        public int PayLingGu;         // 从NPC现有灵谷支付玩家
        public bool? ConditionStatic;   // 选项级前置
        // 允许的 EffectDef.Kind：Mood / Cultivation / Resource（key 仅 lingGu / spiritStone）。
        // 其余 kind 在预检阶段被拒绝（= blocked，零副作用），因为冻结 NPC 结算没有对应语义。
        public List<EffectDef> Effects = new List<EffectDef>();
        public MemorySpec Memory;       // relationEffect=NPC→目标视角；playerRelationEffect=玩家→NPC 视角（目标为 player 时）
    }
}
