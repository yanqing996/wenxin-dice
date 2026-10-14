using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    // Demo-only progression, using explicitly named optional flags. Missing keys preserve old saves.
    // Stages: 0 offer, 1 preparation, 2 cliff, 3 encounter, 4 return, 5 settled.
    public static class ExpeditionService
    {
        public const string Prefix = "demo_expedition_";
        public const string Herb = "humai_cao";
        public static int Int(GameState s, string key) => s.Player.Flags.TryGetValue(Prefix+key,out var f) && f.IsInt ? f.AsInt() : 0;
        public static string Text(GameState s, string key) => s.Player.Flags.TryGetValue(Prefix+key,out var f) && f.IsString ? f.AsString() : "";
        static void Set(GameState s,string key,int value) => s.Player.Flags[Prefix+key]=new FlagValue(value);
        static void Set(GameState s,string key,string value) => s.Player.Flags[Prefix+key]=new FlagValue(value);
        public static int Stage(GameState s) => Int(s,"stage");
        public static int Modifier(GameState s) => Math.Max(0,Math.Min(5,s.Player.Ability.GenGu/5))+(LivingWorldService.Int(s,"li_advice")==1?1:0);
        public static int Dc(GameState s) => Int(s,"prep")==1 ? 10 : 13;
        public static int Chance(GameState s) => Math.Max(0,Math.Min(20,21-Dc(s)+Modifier(s)))*5;
        public static double Chance(GameState s,PrototypeConfig cfg)
        {double p=Chance(s)/100.0;return 100*(LivingWorldService.Advantage(s,cfg)?1-(1-p)*(1-p):p);}
        public static string Goal(GameState s)
        {
            if(s.Player.Breakthrough!=null) return "筑基已判定 · 回到剧情完成筑基之问";
            switch(Stage(s))
            {
                case 0:return "近期目标：断剑崖寻护脉草，为闭关做好准备";
                case 1:return "历练准备：选一套功法，可问路或备药";
                case 2:return "前往断剑崖：采药检定，失败可以绕路补救";
                case 3:return "带药返程：迎战饿狼，或花行动绕行";
                case 4:return "返宗复命：留下护脉草，或分给负伤同门";
                default:return "闭关准备：修为 "+DailyActionService.CultProgress(s)+" / 40 · 日常修炼或服丹";
            }
        }
        static bool Spend(GameState s)
        {
            int ap=DailyActionService.ApLeft(s); if(ap<=0)return false;
            s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(ap-1);return true;
        }
        public static int Harvest(GameState s)
        {return Int(s,"harvest")>0?Int(s,"harvest"):(Int(s,"detour")==1?1:Int(s,"success")==1?2:0);}
        public static string DivisionReply(GameState s)
        {
            if(Stage(s)!=5||Text(s,"disposition")=="")return "";
            if(Text(s,"disposition")=="store")return "孙七：‘药还在你那里，我去药圃再问问。以后取用前，先记清去向。’";
            if(Int(s,"shared")==1)return Int(s,"support_used")==1
                ?"孙七：‘你交来的一株已送去值守棚，方才也替你理过气息了。’"
                :"孙七：‘你交来的一株我已经记好，送去值守棚敷用。闭关前来找我，我腾出手时陪你调息。’";
            return "孙七：‘你担了采药的险，留作自用并不欠谁。我会另外筹药，你也把气息养稳。’";
        }
        public static string DispositionBlock(GameState s,string act)
        {
            if(Stage(s)!=4)return "这次药材已经处置，或尚未返程。";
            if(act!="share"&&act!="keep"&&act!="store")return "没有这种药材安排。";
            if(!s.Npcs.ContainsKey("sun7"))return "孙七不在当前世界，尚未交药。";
            if(act=="store")return null;
            int herbs=s.Player.Items.TryGetValue(Herb,out var h)?h:0;
            if(Harvest(s)<=0||herbs<Harvest(s))return "本次收获已不足。可保留现存材料并如实复命，不会凭空补药。";
            if(!s.Npcs.ContainsKey("sun7"))return "孙七不在当前世界，尚未交药。";
            return null;
        }
        public static string SettleDisposition(GameState s,string act,MemorySystem memory,RelationshipSystem relations,PrototypeConfig cfg)
        {
            string blocked=DispositionBlock(s,act);if(blocked!=null)return blocked;
            int harvest=Harvest(s),delivered=act=="share"?1:0,used=act=="store"?0:harvest-delivered;
            if(act!="store")
            {
                int left=s.Player.Items[Herb]-harvest;
                if(left==0)s.Player.Items.Remove(Herb);else s.Player.Items[Herb]=left;
            }
            Set(s,"delivered",delivered);Set(s,"self_used",used);Set(s,"disposition",act);
            int gain=used*8;DailyActionService.AddCultProgress(s,gain);
            int mood=act=="share"?6:act=="keep"?2:0;s.Player.Mood=Math.Min(100,s.Player.Mood+mood);
            Set(s,"shared",act=="share"?1:0);Set(s,"stage",5);s.Player.Location="qingxuan_outer";
            string line;
            if(act=="share")
                line="你将一株护脉草交给孙七，为负伤师弟留用。孙七在药单上记下你的名字，把草药封好送往值守棚。"+
                    (used>0?"余下"+used+"株由你炼化调息。":"这次仅有一株，已全部交出，没有药力留给自己。")+
                    "他答应在你闭关前陪你调息。";
            else if(act=="keep")line="你将本次"+used+"株护脉草留作自身调息。孙七收起药单：‘采药的险是你担的，我另想办法。’";
            else line="你说明药材暂不交付，也未在这里炼化。孙七把这笔差事划到待办一栏，准备另找药源；你保留现存材料，没有领取药力或人情回报。";
            var mem=memory.AddEventMemory(s,line,2,new List<string>{"player","sun7"},"expedition",
                new RelationEffect{Trust=act=="share"?2:0,Familiarity=1},null,new RelationEffect{Trust=act=="share"?1:0,Familiarity=1});
            s.Player.Memory.EventMemoryIds.Add(mem.Id);s.Npcs["sun7"].Memory.EventMemoryIds.Add(mem.Id);
            relations.Derive(s.Npcs["sun7"],"player","relationEffect",s,cfg);relations.Derive(s.Player,"sun7","playerRelationEffect",s,cfg);
            string result=line+"\n本次交付 "+delivered+" 株，自用 "+used+" 株；筑基准备 +"+gain+"，心境 +"+mood+"。原有库存保留。";
            Set(s,"last",result);return result;
        }
        public static string Act(GameState s,string act,IRng rng,MemorySystem memory,RelationshipSystem relations,PrototypeConfig cfg)
        {
            if(s.Phase=="quiz" || s.Player.Breakthrough!=null)return "先完成初印象；突破后不再开启这次历练。";
            int stage=Stage(s);
            string result=null;
            if(act=="accept" && stage==0)
            { Set(s,"stage",1); result="孙七递来一张旧药图：断剑崖的护脉草温和，适合修行时调息。他的师弟腿伤未愈，也在等这味草药。先选功法，再决定如何准备。"; }
            else if((act=="sword" || act=="qi") && stage==1)
            { Set(s,"style",act);result=act=="sword"?"选择剑修：剑气斩与罡牛劲，擅长迅速结束战斗。":"选择御气：导引术与凝罡守御，擅长承受危险、稳住阵脚。"; }
            else if((act=="info" || act=="medicine") && stage==1 && Int(s,"prep")==0)
            {
                if(!Spend(s))return "今日行动不足。返回日常结束一日再来准备。";
                Set(s,"prep",act=="info"?1:2);
                result=act=="info"?"花费 1 行动向孙七问路。认准背风岩隙：采药 DC 13 → 10。":"花费 1 行动备好止血药包。采药失手时心境损失 5 → 1；返程战斗多 4 点气血。";
            }
            else if(act=="depart" && stage==1)
            {
                if(Text(s,"style")=="")return "先选择剑修或御气。准备可以不做，风险会提前显示。";
                s.Player.Location="duanjianya";Set(s,"stage",2);result="薄雾沿崖壁上涌。你找到旧药图所示的岩隙，护脉草就在几步之外。";
            }
            else if(act=="gather" && stage==2 && Int(s,"rolled")==0)
            {
                if(!Spend(s))return "采药需要 1 行动。可先回日常结束一日。";
                bool advantage=LivingWorldService.Advantage(s,cfg);
                var dice=DiceSystem.RollD20(rng,advantage,false);
                int first=dice.Faces[0],second=dice.Faces.Length>1?dice.Faces[1]:first;
                int roll=dice.Selected,mod=Modifier(s),dc=Dc(s);bool ok=roll+mod>=dc;
                Set(s,"roll_first",first);Set(s,"roll_second",second);Set(s,"advantage",advantage?1:0);
                if(advantage)LivingWorldService.Set(s,"support_used",1);
                Set(s,"rolled",1);Set(s,"roll",roll);Set(s,"dc",dc);Set(s,"modifier",mod);Set(s,"success",ok?1:0);
                result="采药："+(advantage?"优势 d20 ["+first+", "+second+"] 取高 "+roll:"d20 "+roll)
                    +" + 能力/识药修正 "+mod+" 对 DC "+dc+" → "+(ok?"成功":"失手");
                if(ok){Set(s,"stage",3);s.Player.Items[Herb]=(s.Player.Items.TryGetValue(Herb,out var existing)?existing:0)+2;Set(s,"harvest",2);result+="。采得护脉草 ×2。";}
                else {int loss=Int(s,"prep")==2?1:5;s.Player.Mood=Math.Max(0,s.Player.Mood-loss);result+="。心境 −"+loss+"。悬崖下方仍有缓坡，可花 1 行动绕行，保证采到一株。";}
            }
            else if(act=="detour" && stage==2 && Int(s,"rolled")==1)
            {
                if(!Spend(s))return "绕行需要 1 行动，明日仍可继续。";
                s.Player.Items[Herb]=(s.Player.Items.TryGetValue(Herb,out var existing)?existing:0)+1;Set(s,"harvest",1);Set(s,"stage",3);Set(s,"detour",1);result="沿缓坡慢慢下探，采得护脉草 ×1。多费了些时日，但没有空手而归。";
            }
            else if(act=="avoid" && stage==3)
            {
                if(!Spend(s))return "绕过狼群需要 1 行动。明日可继续，或直接迎战。";
                Set(s,"encounter","avoid");Set(s,"stage",4);result="你避开狼群，穿过林间返宗。多费 1 行动，草药保全。";
            }
            else if(act=="support" && stage==5 && Int(s,"shared")==1 && Int(s,"support_used")==0)
            {
                if(Text(s,"disposition")!=""&&LivingWorldService.Int(s,"sun_done")!=1)
                    return "孙七还需料理田渠，暂不能同时护关。田渠完成后再来约他。";
                if(Text(s,"disposition")!=""&&s.Npcs.TryGetValue("sun7",out var helper)&&helper.CurrentAction.Status==ActionStatus.Active&&helper.CurrentAction.Type!="available")
                    return "孙七仍在忙自己的差事，暂不能同时护关。可先修炼，几日后再来。";
                if(!Spend(s))return "请孙七陪你调息需要 1 行动，今日不足可明日再来。";
                Set(s,"support_used",1);DailyActionService.AddCultProgress(s,4);
                s.Player.Mood=Math.Min(100,s.Player.Mood+4);CombatService.Recover(s);
                result="孙七守住静室，陪你理顺气息。先前分药的情谊化为闭关前的支持：修为 +4、心境 +4，战后伤势恢复（消耗 1 行动，仅此一次）。";
            }
            else if((act=="share" || act=="keep") && stage==4)
            {
                if(LivingWorldService.Enabled(s))return SettleDisposition(s,act,memory,relations,cfg);
                bool share=act=="share";int herbs=s.Player.Items.TryGetValue(Herb,out var h)?h:0;
                if(herbs<1)return "护脉草不足，暂不能复命。";
                s.Player.Items.Remove(Herb);DailyActionService.AddCultProgress(s,share?12:16);
                s.Player.Mood=Math.Min(100,s.Player.Mood+(share?6:2));
                Set(s,"shared",share?1:0);Set(s,"stage",5);s.Player.Location="qingxuan_outer";
                string line=share?"你把护脉草分给孙七的负伤师弟；孙七记下这份情，回赠灵谷 ×2。":"你留下护脉草，炼化药力稳固自身。孙七没有责怪，只提醒你闭关前养足心境。";
                if(share)s.Player.Resources["lingGu"]=(s.Player.Resources.TryGetValue("lingGu",out var g)?g:0)+2;
                var mem=memory.AddEventMemory(s,line,2,new List<string>{"player","sun7"},"expedition",
                    new RelationEffect{Trust=share?2:0,Familiarity=1},null,new RelationEffect{Trust=share?1:0,Familiarity=1});
                s.Player.Memory.EventMemoryIds.Add(mem.Id);
                if(s.Npcs.TryGetValue("sun7",out var npc)) {npc.Memory.EventMemoryIds.Add(mem.Id);relations.Derive(npc,"player","relationEffect",s,cfg);}
                relations.Derive(s.Player,"sun7","playerRelationEffect",s,cfg);
                result=line+"\n修为 +"+(share?12:16)+"，心境 +"+(share?6:2)+"。接下来积累至 40 修为，即可闭关。";
            }
            if(result==null)return "这一步已经完成，或当前阶段不能进行此行动。";
            Set(s,"last",result);return result;
        }
        public static void FinishCombat(GameState s,CombatState combat)
        {
            if(Stage(s)!=3 || combat==null || !combat.Over || combat.EnemyId!="ewolf")return;
            Set(s,"encounter",combat.Outcome);Set(s,"stage",4);
            Set(s,"last",combat.Outcome=="win"?"你守住了草药，击退饿狼。现在回宗，决定护脉草的去处。":"虽然未能击退饿狼，你护住了药篓，被巡山同门接应。草药没有丢失，仍可返宗复命。");
        }
    }
}
