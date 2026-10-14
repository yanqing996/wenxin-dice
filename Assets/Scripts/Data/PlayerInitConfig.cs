using System;
using System.Collections.Generic;
using WenxinMirror.State;

namespace WenxinMirror.Data
{
    /// <summary>
    /// 玩家初始配置（迁移规格 §5.2 PLAYER_INIT / 映射表 #27）。
    /// 与运行时 PlayerState 分离（§2.2 PlayerState：必须分离）。
    /// 字段逐条对应 Assets/Data/player-init.json（由冻结件 reset() 的玩家字面量 + PLAYER_INIT 导出）；
    /// 人格核心输出（axes/demon/conflicted/finalDemon/…）不在配置内，由 GameRoot.Reset() 按冻结件字面量生成。
    /// 纯 [Serializable] POCO，无 UnityEngine 依赖。
    /// </summary>
    [Serializable]
    public sealed class PlayerInitConfig
    {
        public Identity Identity;                                                   // identity
        public Ability Ability;                                                     // ability
        public CultivationState Cultivation;                                       // { realmId, realm, level }
        public InnateTraits InnateTraits;                                          // innateTraits
        public double Mood;                                                         // mood
        public LifeState Life;                                                      // life
        public GoalSet Goals;                                                       // goals
        public string Location;                                                     // locationId
        public Dictionary<string, int> Resources = new Dictionary<string, int>();   // { resourceId: quantity }
        public Dictionary<string, int> Items = new Dictionary<string, int>();       // { itemId: quantity }
    }
}
