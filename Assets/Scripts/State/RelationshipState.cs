using System;
using System.Collections.Generic;

namespace WenxinMirror.State
{
    /// <summary>
    /// 六维关系（§3.6 relationship）。
    /// 全部由 RelationshipSystem.Derive 从记忆重算（无独立衰减，铁律③）；
    /// 外部不得直接写 trust/debt/grievance/familiarity/attitude。
    /// class（引用可变，D2）。
    /// </summary>
    [Serializable]
    public sealed class RelationshipState
    {
        public double Attitude;
        public double Trust;
        public double Familiarity;
        public double Debt;
        public double Grievance;
        public List<string> KeyMemoryIds = new List<string>();
    }
}
