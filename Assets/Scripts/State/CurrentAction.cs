using System;
using WenxinMirror.Core;

namespace WenxinMirror.State
{
    /// <summary>行动数据（§3.6 CurrentAction.data）：当前仅承载 relationEffect（由记忆派生的关系来源）。</summary>
    [Serializable]
    public sealed class ActionData
    {
        public RelationEffect RelationEffect;
    }

    /// <summary>
    /// 当前行动（§3.6 / 映射表 #8、#10）。
    /// 只有 CurrentActionSystem.StartAction 写本对象（铁律②）。
    /// result 完成后保留，供 recentActionPenalty 读取 .Type。
    /// </summary>
    [Serializable]
    public sealed class CurrentAction
    {
        public string Type;            // "idle" 或 ActionType 字符串
        public ActionStatus Status;
        public string TargetId;
        public string LocationId;
        public GameTime? StartedAt;
        public GameTime? EndsAt;
        public ActionData Data = new ActionData();  // { relationEffect? }
        public ActionResult Result;                 // 完成后保留
    }
}
