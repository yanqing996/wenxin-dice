using System;
using WenxinMirror.Data;
using WenxinMirror.State;
namespace WenxinMirror.Systems
{
    public static class StoryDiceRules
    {
        public static bool Low(CheckDef check) => check.Comparison == "le";
        public static int Modifier(PlayerState player, CheckDef check)
        {
            if(check.AbilityCheck != true) return check.Modifier ?? 0;
            int ability=check.Ability=="genGu"?player.Ability.GenGu:check.Ability=="shenShi"?player.Ability.ShenShi:
                check.Ability=="wuXing"?player.Ability.WuXing:0;
            int training=Math.Max(0,Math.Min(5,ability/5));
            return (Low(check)?-training:training)+(check.Modifier??0);
        }
        public static bool CanAssist(PlayerState player, CheckDef check) => !string.IsNullOrEmpty(check.AssistLabel)
            && check.Dice=="d20" && player.Resources.TryGetValue("spiritStone",out int stones) && stones>=1;
        public static string Summary(CheckResult c) => c==null?"未产生骰子结果":c.Score.HasValue?
            "d20 = "+c.Roll+" → 临场修正 "+c.Components["diceBonus"].ToString("0.##")+"；综合评分 "+c.Score.Value.ToString("0.##")+
            "% / 门槛 "+c.Dc+"% · "+(c.Ok==true?"通过":"未通过"):
            (c.RollMode??"普通")+" ["+string.Join(", ",c.DiceFaces??new[]{c.Roll??0})+"] 取 "+c.Roll+
            "，修正 "+(c.Modifier??0)+" → "+(c.Total??c.Roll)+" "+(c.Comparison=="le"?"≤":"≥")+" "+c.Dc+
            " · "+(c.Ok==true?"通过":"未通过");
    }
}
