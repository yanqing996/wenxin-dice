using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;

namespace WenxinMirror.DevTools
{
    /// <summary>数据引用校验结果（错误列表）。</summary>
    public sealed class DataRefResult
    {
        public bool Pass;
        public List<string> Errs = new List<string>();
    }

    /// <summary>
    /// 数据引用校验器（= F-1 validateDataRefs，迁移规格 §9.2 阶段 E / §5.2）。
    /// 扫描 EVENTS/QUIZ/REALMS/PLAYER_INIT 的外部引用 id + REALMS.Next 链，只读不修复。
    /// 开发期只读工具，不新增玩法/数值/状态字段。
    ///
    /// 与冻结件 validateDataRefs（HTML L2266-2305）逐条对应，扫描顺序亦一致：
    ///   QUIZ → EVENTS → REALMS.next → PLAYER_INIT（location/resources/items）。
    /// 冻结件对 options[].effects（不含 effectsOnSuccess/effectsOnFail）与 options[].check.type 取材，
    /// 本实现同。
    /// </summary>
    public static class DataRefValidator
    {
        /// <summary>CHECKS 注册表已知类型（冻结件 knownCheck = {"breakthrough"}）。</summary>
        private static readonly string[] KnownCheckTypes = { "breakthrough" };

        /// <summary>校验全部内容表引用；错误数 0 即通过。只读，不修改任何数据。</summary>
        public static DataRefResult Validate(ContentDatabase content)
        {
            var errs = new List<string>();

            var knownRes = Collect(content.Resources, d => d.Id);
            var knownItem = Collect(content.Items, d => d.Id);
            var knownLoc = Collect(content.Locations, d => d.Id);
            var knownRealm = Collect(content.Realms, d => d.Id);
            var knownCheck = new HashSet<string>(KnownCheckTypes);

            ScanOptions(content.Quiz, "QUIZ", errs, knownRes, knownItem, knownLoc, knownRealm, knownCheck);
            ScanOptions(content.Events, "EVENTS", errs, knownRes, knownItem, knownLoc, knownRealm, knownCheck);

            // REALMS.next 链断点检查
            for (int i = 0; i < content.Realms.Count; i++)
            {
                string next = content.Realms[i].Next;
                if (!string.IsNullOrEmpty(next) && !knownRealm.Contains(next))
                    errs.Add("[REALMS[" + i + "].next] 指向不存在的 realm: " + next);
            }

            // PLAYER_INIT 引用检查
            PlayerInitConfig init = content.PlayerInit;
            if (!string.IsNullOrEmpty(init.Location) && !knownLoc.Contains(init.Location))
                errs.Add("[PLAYER_INIT] 未知 location: " + init.Location);
            if (init.Resources != null)
            {
                foreach (string key in init.Resources.Keys)
                    if (!knownRes.Contains(key)) errs.Add("[PLAYER_INIT.resources] 未知 resource: " + key);
            }
            if (init.Items != null)
            {
                foreach (string key in init.Items.Keys)
                    if (!knownItem.Contains(key)) errs.Add("[PLAYER_INIT.items] 未知 item: " + key);
            }

            return new DataRefResult { Pass = errs.Count == 0, Errs = errs };
        }

        private static void ScanOptions(
            IReadOnlyList<EventDefinition> events,
            string src,
            List<string> errs,
            HashSet<string> knownRes,
            HashSet<string> knownItem,
            HashSet<string> knownLoc,
            HashSet<string> knownRealm,
            HashSet<string> knownCheck)
        {
            for (int i = 0; i < events.Count; i++)
            {
                EventDefinition ev = events[i];
                if (ev.Options == null) continue;
                for (int j = 0; j < ev.Options.Count; j++)
                {
                    EventOption opt = ev.Options[j];
                    string where = "[" + src + "/" + ev.Id + "/" + opt.Id + "] ";

                    if (opt.Effects != null)
                    {
                        for (int k = 0; k < opt.Effects.Count; k++)
                        {
                            EffectDef eff = opt.Effects[k];
                            switch (eff.Kind)
                            {
                                case EffectKind.Resource:
                                    if (!string.IsNullOrEmpty(eff.Key) && !knownRes.Contains(eff.Key))
                                        errs.Add(where + "未知 resource id: " + eff.Key);
                                    break;
                                case EffectKind.Item:
                                    if (!string.IsNullOrEmpty(eff.Id) && !knownItem.Contains(eff.Id))
                                        errs.Add(where + "未知 item id: " + eff.Id);
                                    break;
                                case EffectKind.Location:
                                    if (!string.IsNullOrEmpty(eff.Id) && !knownLoc.Contains(eff.Id))
                                        errs.Add(where + "未知 location id: " + eff.Id);
                                    break;
                                case EffectKind.Realm:
                                    if (!string.IsNullOrEmpty(eff.Id) && !knownRealm.Contains(eff.Id))
                                        errs.Add(where + "未知 realm id: " + eff.Id);
                                    break;
                            }
                        }
                    }

                    if (opt.Check != null && !string.IsNullOrEmpty(opt.Check.Type) && !knownCheck.Contains(opt.Check.Type))
                        errs.Add(where + "未知 check 类型: " + opt.Check.Type);
                }
            }
        }

        private static HashSet<string> Collect<T>(IReadOnlyList<T> items, Func<T, string> id)
        {
            var set = new HashSet<string>();
            for (int i = 0; i < items.Count; i++) set.Add(id(items[i]));
            return set;
        }
    }
}
