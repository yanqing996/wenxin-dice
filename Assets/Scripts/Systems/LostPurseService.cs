using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    // 单件遗失物的资金账；hold表示钱袋内尚未处置的灵石，不属于玩家钱包。
    public static class LostPurseService
    {
        public const string FoundScene="as_relic_found";
        const string Owner="chenmo",Prefix="lost_purse_v1_";
        public static int Hold(GameState s){FlagValue f;return s.Player.Flags.TryGetValue(Prefix+"hold",out f)&&f.IsInt?f.AsInt():0;}
        public static bool CanContact(GameState s)
        {return s.Player.Flags.ContainsKey(Prefix+"initialized")||s.Npcs.ContainsKey(Owner)&&s.Npcs[Owner].Resources.SpiritStone>=2;}
        public static void Contact(GameState s)
        {
            if(s.Player.Flags.ContainsKey(Prefix+"initialized"))return;
            s.Npcs[Owner].Resources.SpiritStone-=2;
            s.Player.Flags[Prefix+"hold"]=new FlagValue(2);s.Player.Flags[Prefix+"initialized"]=new FlagValue(true);
        }
        public static string BlockReason(GameState s,string action)
        {
            if(action!="keep"&&action!="return"&&action!="leave")return "没有这个失物处置办法。";
            if(Hold(s)!=2)return "钱袋已经处置，不能重复领取或交还。";
            if(action=="return"&&!s.Npcs.ContainsKey(Owner))return "失主信息缺失，尚未交还。";
            return null;
        }
        public static void Settle(GameState s,string action,MemorySystem memory,RelationshipSystem relations,PrototypeConfig cfg,ActionResult result)
        {
            int amount=Hold(s);s.Player.Flags[Prefix+"disposition"]=new FlagValue(action);
            if(action=="leave")return; // 原处的钱仍在世界钱袋里，不加到任一钱包。
            s.Player.Flags[Prefix+"hold"]=new FlagValue(0);
            if(action=="keep")
            {int balance;s.Player.Resources.TryGetValue("spiritStone",out balance);s.Player.Resources["spiritStone"]=balance+amount;}
            else
            {
                s.Npcs[Owner].Resources.SpiritStone+=amount;
                var m=memory.AddEventMemory(s,"我将陈墨遗失的钱袋和两枚灵石交到外门值守棚，值守弟子给了回执并通知陈墨。",2,
                    new List<string>{"player",Owner},"lost_purse",new RelationEffect{Trust=2,Familiarity=1},null,new RelationEffect{Trust=1,Familiarity=1});
                s.Player.Memory.EventMemoryIds.Add(m.Id);s.Npcs[Owner].Memory.EventMemoryIds.Add(m.Id);result.MemoryIds.Add(m.Id);
                relations.Derive(s.Npcs[Owner],"player","relationEffect",s,cfg);relations.Derive(s.Player,Owner,"playerRelationEffect",s,cfg);
            }
        }
    }
}
