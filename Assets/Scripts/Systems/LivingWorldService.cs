using System;
using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    // Chapter facts and discovery are persisted separately. Legacy saves have no enabled key.
    public static class LivingWorldService
    {
        public const string Prefix="living_v1_";
        public static int Int(GameState s,string key) { FlagValue f; return s.Player.Flags.TryGetValue(Prefix+key,out f)&&f.IsInt?f.AsInt():0; }
        public static void Set(GameState s,string key,int value) { s.Player.Flags[Prefix+key]=new FlagValue(value); }
        public static bool Enabled(GameState s) { return Int(s,"enabled")==1; }
        public static int Day(GameState s,PrototypeConfig cfg) { return new WorldTimeSystem().ToDays(s.World.Time,cfg); }
        public static void Initialize(GameState s,PrototypeConfig cfg,LivingWorldDefinition data)
        {
            if(data==null)return;
            Set(s,"enabled",1);int day=Day(s,cfg);Set(s,"start",day);
            Set(s,"sun_end",day+data.CanalDays);Set(s,"li_end",day+data.LiQingDays);Set(s,"zhou_end",day+data.ZhouDays);
        }
        public static void AssistCanal(GameState s,PrototypeConfig cfg,LivingWorldDefinition data)
        {
            if(!Enabled(s)||Int(s,"sun_done")==1)return;
            Set(s,"sun_help",1);Set(s,"sun_end",Math.Min(Int(s,"sun_end"),Day(s,cfg)+data.AssistedDays));
        }
        // Returns a finite scheduled action. The decision and action systems own CurrentAction.
        public static string ScheduledAction(GameState s,string npc,PrototypeConfig cfg,out int duration)
        {
            duration=0;if(!Enabled(s))return null;
            string end= npc=="sun7"?"sun_end":npc=="liqing"?"li_end":npc=="zhouyan"?"zhou_end":null;
            if(end==null)return null;
            duration=Math.Max(0,Int(s,end)-Day(s,cfg));
            if(duration>0)return npc=="sun7"?"repair_canal":npc=="liqing"?"learn_herbs":"teach_class";
            // A small public availability window after finishing. No simultaneous generic work.
            if(Day(s,cfg)<=Int(s,end)+2)return "available";
            return null;
        }
        public static void Practice(GameState s,string id,int gain,LivingWorldDefinition data)
        {
            var n=s.Npcs[id];int progress=Int(s,"practice_"+id)+gain;
            if(progress>=data.PracticeNeed && n.Cultivation.Level<9)
            { n.Cultivation.Level++;n.Cultivation.Realm="炼气"+n.Cultivation.Level+"层";progress-=data.PracticeNeed; }
            Set(s,"practice_"+id,Math.Min(data.PracticeNeed,progress));
        }
        static void Remember(GameState s,string npc,string text,MemorySystem memory,RelationshipSystem relations,PrototypeConfig cfg,bool shared)
        {
            var people=new List<string>{npc};if(shared)people.Add("player");
            var eventMemory=memory.AddEventMemory(s,text,2,people,"living_world",
                shared?new RelationEffect{Trust=1,Familiarity=1}:null,null,
                shared?new RelationEffect{Trust=1,Familiarity=1}:null);
            s.Npcs[npc].Memory.EventMemoryIds.Add(eventMemory.Id);
            if(shared)
            {
                s.Player.Memory.EventMemoryIds.Add(eventMemory.Id);
                relations.Derive(s.Npcs[npc],"player","relationEffect",s,cfg);
                relations.Derive(s.Player,npc,"playerRelationEffect",s,cfg);
            }
        }
        public static void AfterDay(GameState s,PrototypeConfig cfg,ContentDatabase content,MemorySystem memory,RelationshipSystem relations)
        {
            if(!Enabled(s)||content.LivingWorld==null)return;
            foreach(string npc in new[]{"sun7","liqing","zhouyan"})
            {
                string key=npc=="sun7"?"sun":npc=="liqing"?"li":"zhou";
                if(Int(s,key+"_done")==1 || Day(s,cfg)<Int(s,key+"_end"))continue;
                Set(s,key+"_done",1);
                string variant=key=="sun"?(Int(s,"sun_help")==1?"help":"alone"):
                    key=="li"?(Int(s,"li_help")==1?"help":"alone"):"done";
                Remember(s,npc,content.LivingWorld.Text(key+"_"+variant),memory,relations,cfg,false);
            }
        }
        public static string Reply(GameState s,string npc,ContentDatabase content)
        {
            if(!Enabled(s)||content.LivingWorld==null)return "";
            string key=npc=="sun7"?"sun":npc=="liqing"?"li":npc=="zhouyan"?"zhou":null;
            if(key==null)return "";
            string variant=Int(s,key+"_done")==0?"busy":key=="zhou"?"done":Int(s,key+"_help")==1?"help":"alone";
            string reply=content.LivingWorld.Text(key+"_"+variant);
            if(npc=="sun7"&&ExpeditionService.DivisionReply(s)!="")reply+="\n\n"+ExpeditionService.DivisionReply(s);
            return reply;
        }
        public static string Act(GameState s,string action,PrototypeConfig cfg,ContentDatabase content,MemorySystem memory,RelationshipSystem relations)
        {
            if(!Enabled(s)||s.Phase=="quiz")return "请先完成初印象。";
            var data=content.LivingWorld;
            if(action=="sun_chat" || action=="li_chat" || action=="zhou_chat")
            {
                string npc=action=="sun_chat"?"sun7":action=="li_chat"?"liqing":"zhouyan";
                string key=action.Split('_')[0];Set(s,key+"_seen",Int(s,key+"_done")+1);
                return Reply(s,npc,content);
            }
            if(action=="li_help")
            {
                if(Int(s,"li_help")==1||Int(s,"li_done")==1)return "这段查证已经完成，不再重复领取收益。";
                if(DailyActionService.ApLeft(s)<1)return "查证需要一次行动，今日余力不足。";
                Set(s,"li_help",1);s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(DailyActionService.ApLeft(s)-1);
                Remember(s,"liqing",data.Text("li_investigate"),memory,relations,cfg,true);
                return data.Text("li_investigate");
            }
            if(action=="li_advice")
            {
                if(Int(s,"li_done")==0 || Int(s,"li_seen")<2)return "先在他完成练习后回访，听他说明识药经验。";
                if(Int(s,"li_advice")==1)return "这次识药经验已记在药图上。";
                if(DailyActionService.ApLeft(s)<1)return "请教需要一次行动。";
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(DailyActionService.ApLeft(s)-1);
                Set(s,"li_advice",1);Remember(s,"liqing",data.Text("li_advice"),memory,relations,cfg,true);
                return data.Text("li_advice");
            }
            if(action=="zhou_class")
            {
                if(Int(s,"zhou_done")==0)return "周砚还在备课；三日后有一次公开讲解。";
                if(Int(s,"zhou_class")==1)return "这堂课已经听过，不会再次增加准备。";
                if(DailyActionService.ApLeft(s)<1)return "听课需要一次行动。";
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(DailyActionService.ApLeft(s)-1);
                Set(s,"zhou_class",1);DailyActionService.AddCultProgress(s,4);
                Remember(s,"zhouyan",data.Text("zhou_class"),memory,relations,cfg,true);return data.Text("zhou_class");
            }
            if(action=="sun_support")
            {
                if(Int(s,"sun_done")==0||Int(s,"sun_seen")<2)return "先等修渠完成后回访，商议这趟行程。";
                if(Int(s,"sun_help")==0)return data.Text("sun_no_support");
                if(Int(s,"sun_support")==1)return "这次帮忙已经约好，不能再领一份。";
                var n=s.Npcs["sun7"];
                if(n.CurrentAction!=null&&n.CurrentAction.Status==ActionStatus.Active)return "孙七正在忙别的差事，结束后再约；今日不能隔空帮你。";
                if(DailyActionService.ApLeft(s)<1)return "安排绳索协助需要一次行动。";
                if(ExpeditionService.Stage(s)!=1 && ExpeditionService.Stage(s)!=2)return "请先接下采药历练并选定方法，再约这次协助。";
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(DailyActionService.ApLeft(s)-1);
                Set(s,"sun_support",1);Set(s,"support_until",Day(s,cfg)+1);
                Remember(s,"sun7",data.Text("sun_support"),memory,relations,cfg,true);return data.Text("sun_support");
            }
            return "当前没有这项安排。";
        }
        public static bool Advantage(GameState s,PrototypeConfig cfg)
        {return Enabled(s)&&Int(s,"sun_support")==1&&Int(s,"support_used")==0&&Day(s,cfg)<=Int(s,"support_until");}
        public static string Ending(GameState s,ContentDatabase content)
        {
            if(!Enabled(s))return "";
            var lines=new List<string>{"【山门里的日子】"};
            foreach(string key in new[]{"sun","li","zhou"})
                if(Int(s,key+"_seen")>0)
                    lines.Add(Int(s,key+"_seen")==1&&Int(s,key+"_done")==1?content.LivingWorld.Text(key+"_unvisited"):
                        Reply(s,key=="sun"?"sun7":key=="li"?"liqing":"zhouyan",content));
            if(lines.Count==1)lines.Add(content.LivingWorld.Text("early_ending"));
            return string.Join("\n",lines);
        }
    }
}
