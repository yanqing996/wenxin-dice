using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    /// <summary>Local Demo activities. Preflight before spending AP/RNG; preserve the old daily service.</summary>
    public static class RegionalActionService
    {
        public const string Leaf="qingling_ye",Ore="xuaniron_fragment",Pill="yangqi_dan",Scout="regional_hou_scout";
        public sealed class LocalAction
        {
            public readonly string Id,Location,Title,Note;public readonly int Tab;
            public LocalAction(string id,string location,int tab,string title,string note)
            {Id=id;Location=location;Tab=tab;Title=title;Note=note;}
        }
        public static readonly LocalAction[] Actions={
            new LocalAction("sect_errand","qingxuan_outer",0,"宗务跑腿","1 行动 · 灵谷 +3 / 名声 +1"),
            new LocalAction("sect_lecture","qingxuan_outer",0,"听传功讲道","1 行动 · 修为 +4 / 心境 +1"),
            new LocalAction("forest_herb","qingxuan_hou",0,"辨识青灵叶","1 行动 · d20+神识修正 ≥12，成功得药材 ×2"),
            new LocalAction("forest_scout","qingxuan_hou",0,"查探入魔修士","1 行动 · 下一场后山战斗敌人命中 −2"),
            new LocalAction("cliff_train","duanjianya",0,"迎风炼体","1 行动 · 成功修为 +8 / 心境 −1，失手 +2 / 心境 −3"),
            new LocalAction("cliff_ore","duanjianya",0,"搜寻玄铁碎片","1 行动 · 成功得矿材 ×2，失手得 ×1"),
            new LocalAction("field_harvest","lingtian",0,"收割灵谷","1 行动 · 灵谷 +6，稳定补给"),
            new LocalAction("field_irrigate","lingtian",0,"引灵灌溉","1 行动 · 灵谷 +2 / 修为 +2"),
            new LocalAction("field_herb","lingtian",0,"照料药圃","1 行动 · 青灵叶 ×1，稳定药材来源"),
            new LocalAction("furnace_assist","danfang",0,"照料炉火","1 行动 · 灵谷 +2 / 修为 +2"),
            new LocalAction("refine_pill","danfang",0,"配制养气丹","1 行动 · 青灵叶 ×2 + 灵谷 ×2 → 丹药 ×1"),
            new LocalAction("town_job","xiaozhen",0,"替商队搬货","1 行动 · 灵谷 +2 / 灵石 +1"),
            new LocalAction("town_inn","xiaozhen",0,"客栈安歇","1 行动 + 灵石 ×2 · 心境 +10 / 伤势恢复"),
            new LocalAction("buy_pill_sect","danfang",2,"丹房购买养气丹","1 行动 + 灵石 ×5 · 养气丹 ×1"),
            new LocalAction("buy_pill_town","xiaozhen",2,"集市购买养气丹","1 行动 + 灵石 ×4 · 养气丹 ×1"),
            new LocalAction("sell_leaf","xiaozhen",2,"出售青灵叶","1 行动 · 青灵叶 ×2 → 灵石 ×2"),
            new LocalAction("sell_ore","xiaozhen",2,"出售玄铁碎片","1 行动 · 矿材 ×2 → 灵石 ×3")
        };
        public static IEnumerable<LocalAction> At(string location,int tab)
        {foreach(var a in Actions)if(a.Location==location && a.Tab==tab)yield return a;}
        public static string Purpose(string loc)
        {
            switch(loc){case "qingxuan_outer":return "宗务与传功 · 稳定修行";case "qingxuan_hou":return "药材与侦察 · 山林风险";case "duanjianya":return "历练与矿材 · 险地炼体";case "lingtian":return "灵谷与药圃 · 稳定物资";case "danfang":return "药材制丹 · 修行补给";case "xiaozhen":return "材料交易与客栈 · 灵石周转";default:return "暂无当地事务";}
        }
        public static int Item(GameState s,string id)=>s.Player.Items.TryGetValue(id,out var v)?v:0;
        public static int Resource(GameState s,string id)=>s.Player.Resources.TryGetValue(id,out var v)?v:0;
        static void AddItem(GameState s,string id,int n)=>s.Player.Items[id]=Item(s,id)+n;
        static void AddRes(GameState s,string id,int n)=>s.Player.Resources[id]=Resource(s,id)+n;
        static void Mood(GameState s,int n)=>s.Player.Mood=Math.Max(0,Math.Min(100,s.Player.Mood+n));
        public static bool Scouted(GameState s)=>s.Player.Flags.TryGetValue(Scout,out var v)&&v.IsBool&&v.AsBool();
        public static string BlockReason(GameState s,string id)
        {
            LocalAction action=null;foreach(var a in Actions)if(a.Id==id){action=a;break;}
            if(action==null)return "未知的当地事务。";
            if(s.Phase=="quiz")return "先完成初印象，再开始当地事务。";
            if(action.Location!=s.Player.Location)return "这项事务只在对应地区开放。";
            if(DailyActionService.ApLeft(s)<=0)return "今日行动不足，结束一日后再来。";
            if(id=="forest_scout"&&Scouted(s))return "已掌握情报，下一场后山战斗会生效，不必重复侦察。";
            if(id=="refine_pill"&&(Item(s,Leaf)<2||Resource(s,"lingGu")<2))return "配制需要青灵叶 ×2、灵谷 ×2；可去后山或灵田取得药材。";
            if((id=="buy_pill_sect"&&Resource(s,"spiritStone")<5)||(id=="buy_pill_town"&&Resource(s,"spiritStone")<4))return "灵石不足，不能购买养气丹。";
            if(id=="town_inn"&&Resource(s,"spiritStone")<2)return "住店需要灵石 ×2。";
            if(id=="town_inn"&&s.Player.Mood>=100&&CombatService.Injury(s)==0)return "心境已充盈且没有伤势，暂不需要花钱住店。";
            if(id=="sell_leaf"&&Item(s,Leaf)<2)return "出售需要青灵叶 ×2。";
            if(id=="sell_ore"&&Item(s,Ore)<2)return "出售需要玄铁碎片 ×2。";
            return null;
        }
        public static string Do(GameState s,string id,IRng rng)
        {
            if(BlockReason(s,id)!=null)return null;
            s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(DailyActionService.ApLeft(s)-1);
            string line;
            switch(id)
            {
                case "sect_errand":AddRes(s,"lingGu",3);PathService.AddFame(s,1);line="替执事跑完宗务，领到灵谷 ×3。同门见你办事可靠，名声 +1。";break;
                case "sect_lecture":DailyActionService.AddCultProgress(s,4);Mood(s,1);line="传功师兄点明行气关窍，修为 +4，心境 +1。";break;
                case "forest_herb":{
                    int d=rng.RollDie(20),mod=Math.Max(0,Math.Min(5,s.Player.Ability.ShenShi/5));bool ok=d+mod>=12;
                    if(ok)AddItem(s,Leaf,2);else Mood(s,-1);
                    line="辨药：d20 "+d+" + 神识修正 "+mod+" 对 DC 12 → "+(ok?"找到青灵叶 ×2，可带去丹房配药。":"认错草叶，心境 −1；灵田药圃可稳定获得药材。");break;}
                case "forest_scout":s.Player.Flags[Scout]=new FlagValue(true);line="你记下入魔修士的脚步与发力习惯。下一场后山战斗敌人命中 −2，情报用后消耗。";break;
                case "cliff_train":{
                    int d=rng.RollDie(20),mod=Math.Max(0,Math.Min(5,s.Player.Ability.GenGu/5));bool ok=d+mod>=12;
                    DailyActionService.AddCultProgress(s,ok?8:2);Mood(s,ok?-1:-3);
                    line="炼体：d20 "+d+" + 根骨修正 "+mod+" 对 DC 12 → "+(ok?"顶住山风，修为 +8、心境 −1。":"站立不稳，修为 +2、心境 −3。外门听讲更稳妥。");break;}
                case "cliff_ore":{
                    int d=rng.RollDie(20),mod=Math.Max(0,Math.Min(5,s.Player.Ability.GenGu/5));int n=d+mod>=13?2:1;AddItem(s,Ore,n);
                    line="寻矿：d20 "+d+" + 根骨修正 "+mod+" 对 DC 13 → 玄铁碎片 ×"+n+"。青溪镇的铁铺会收这些矿材。";break;}
                case "field_harvest":AddRes(s,"lingGu",6);line="稻穗沉甸甸地压弯腰，收割灵谷 ×6。这里是最稳定的粮食来源。";break;
                case "field_irrigate":AddRes(s,"lingGu",2);DailyActionService.AddCultProgress(s,2);line="引灵入渠，田垄重润。灵谷 +2，运气劳作带来修为 +2。";break;
                case "field_herb":AddItem(s,Leaf,1);line="为药圃除虫浇水，领到青灵叶 ×1。比后山慢些，却不必冒辨药失败的风险。";break;
                case "furnace_assist":AddRes(s,"lingGu",2);DailyActionService.AddCultProgress(s,2);line="照料炉火，丹师指点吐纳。酬劳灵谷 ×2，修为 +2。";break;
                case "refine_pill":AddItem(s,Leaf,-2);AddRes(s,"lingGu",-2);AddItem(s,Pill,1);line="以青灵叶 ×2、灵谷 ×2配成养气丹 ×1。可在底栏背包中服用，修为 +6。";break;
                case "town_job":AddRes(s,"lingGu",2);AddRes(s,"spiritStone",1);line="帮商队搬好货物，收下灵谷 ×2、灵石 ×1。";break;
                case "town_inn":AddRes(s,"spiritStone",-2);Mood(s,10);CombatService.Recover(s);line="花灵石 ×2换一间清静客房，热饭与一觉安眠让心境 +10，战后伤势恢复。";break;
                case "buy_pill_sect":case "buy_pill_town":int price=id=="buy_pill_town"?4:5;AddRes(s,"spiritStone",-price);AddItem(s,Pill,1);line="付灵石 ×"+price+"，买得养气丹 ×1；底栏背包中可服用。";break;
                case "sell_leaf":AddItem(s,Leaf,-2);AddRes(s,"spiritStone",2);line="药铺收下青灵叶 ×2，付给你灵石 ×2。药材用于配丹或出售，由你取舍。";break;
                case "sell_ore":AddItem(s,Ore,-2);AddRes(s,"spiritStone",3);line="铁铺称过玄铁碎片 ×2，付给你灵石 ×3。";break;
                default:throw new InvalidOperationException("Unimplemented regional action "+id);
            }
            PathService.AddExperience(s,1);return line+"（余 "+DailyActionService.ApLeft(s)+" 行动）";
        }
    }
}
