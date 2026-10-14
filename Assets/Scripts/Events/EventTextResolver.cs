using System;
using System.Collections.Generic;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Events
{
    /// <summary>Read-only text providers migrated from the original prototype's event text functions.</summary>
    public static class EventTextResolver
    {
        private static readonly Dictionary<string, Func<GameState, string>> Providers =
            new Dictionary<string, Func<GameState, string>>
            {
                { "fn:e2_cuigucao.text", Cuigucao },
                { "fn:e5_zhujidan.text", Zhujidan }
            };

        public static bool Supports(string id) => string.IsNullOrEmpty(id) || Providers.ContainsKey(id);

        public static string Resolve(EventDefinition ev, GameState state)
        {
            if (ev == null) return "";
            if (!string.IsNullOrEmpty(ev.TextProviderId) && Providers.TryGetValue(ev.TextProviderId, out var provider))
                return provider(state);
            return ev.Text ?? "";
        }

        private static bool Flag(GameState state, string id)
        {
            return state?.Player?.Flags != null && state.Player.Flags.TryGetValue(id, out var value)
                && value != null && value.IsBool && value.AsBool();
        }

        private static string Cuigucao(GameState state)
        {
            return "后山，你发现一株淬骨草，能调养，也能用于筑基准备。坊市药商愿出四枚灵石。孙七的旧疾也用得上，他说：「若你愿意借草，我给你立字据。」无论赠送、借出、炼化还是卖掉，这株草都只能交付一次。"
                + (Flag(state, "helped_sun7") ? "\n他看你的眼神，像看一个旧相识。" : "");
        }

        private static string Zhujidan(GameState state)
        {
            var secrets = new List<string>();
            if (Flag(state, "helped_sun7")) secrets.Add("孙七的病历");
            if (Flag(state, "refused") || Flag(state, "silent") || Flag(state, "twoface")) secrets.Add("你同屋贩药的细节");
            if (secrets.Count == 0) secrets.Add("你这一路知道的所有秘密");
            return "执法堂传讯之后，蒙面人托送一封匿名信，附上一枚筑基丹。他没有现身。信中声称此丹能助冲关，却没有交代药的来路；修为未圆满时仍不能筑基。\n他只要一样东西："
                + string.Join("、", secrets) + "。写下来，交给他。\n信末写着：「你放心，没人会知道。」你知道这只是对方的许诺。";
        }
    }
}
