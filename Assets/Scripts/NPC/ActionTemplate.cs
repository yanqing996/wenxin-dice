using System.Collections.Generic;
using WenxinMirror.Core;

namespace WenxinMirror.Npc
{
    /// <summary>
    /// 行动模板解析（迁移规格 §2.2 CurrentAction / §5.2 CFG.npcAction）。
    /// 行动模板来自配置 CFG.npcAction，不在代码中硬编码；候选顺序 = 配置声明序（D1）。
    /// </summary>
    public static class ActionTemplate
    {
        /// <summary>
        /// 按行动类型取行动模板（= JS `CFG.npcAction[type]`）；未登记返回 null。
        /// 按声明序线性查找（配置为有序 List，禁止改用无序哈希容器，D1）。
        /// </summary>
        public static NpcActionDef Resolve(PrototypeConfig config, string actionType)
        {
            if (config == null || config.NpcAction == null || actionType == null) return null;
            List<NpcActionDef> list = config.NpcAction;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].Type == actionType) return list[i];
            }
            return null;
        }

        /// <summary>= JS actionText 的 labels 表（冻结件 L2739）：labels[type] || type。</summary>
        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            { "idle", "闲坐" }, { "cultivate", "修炼" }, { "gather", "采集" }, { "travel", "赶路" },
            { "visit", "拜访" }, { "trade", "交易" }, { "share_info", "传讯" }, { "seek", "寻找资源" },
            { "mission", "执行宗门任务" }, { "rest", "休息" }, { "heal", "疗伤" }, { "social", "社交" },
            { "repair_canal", "修补田渠" }, { "learn_herbs", "练习识药" }, { "teach_class", "准备公开讲义" },
            { "secure_rope", "看护崖边绳索" }, { "available", "暂有余暇" }
        };

        /// <summary>= JS actionText(ca)：labels[ca.type] || ca.type。</summary>
        public static string Label(string actionType)
        {
            if (actionType == null) return null;
            string label;
            return Labels.TryGetValue(actionType, out label) ? label : actionType;
        }
    }
}
