using System.Collections.Generic;
using WenxinMirror.Core;
using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    // 接触与结算写Flags，候选查询与渲染不推进世界或消耗随机数。
    public static class ActionSceneService
    {
        const string Prefix="action_scene_v1_";
        public static string Text(GameState s,string key)
        { FlagValue f;return s.Player.Flags.TryGetValue(Prefix+key,out f)&&f.IsString?f.AsString():""; }
        static void Set(GameState s,string key,string value){s.Player.Flags[Prefix+key]=new FlagValue(value);}
        public static bool Pending(GameState s){return Text(s,"active")!=""||Text(s,"result_event")!="";}
        public static EventDefinition Find(IReadOnlyList<EventDefinition> scenes,string id)
        {if(scenes!=null)foreach(var e in scenes)if(e.Id==id)return e;return null;}
        public static EventDefinition Visible(GameState s,IReadOnlyList<EventDefinition> scenes)
        {return Find(scenes,Text(s,"active")!=""?Text(s,"active"):Text(s,"result_event"));}
        public static EventDefinition Candidate(GameState s,string action,PrototypeConfig cfg,IReadOnlyList<EventDefinition> scenes)
        {
            if(!LivingWorldService.Enabled(s)||s.Phase=="quiz"||s.Player.Breakthrough!=null||Pending(s)||scenes==null)return null;
            foreach(var e in scenes)
            {
                var t=e.ActionTrigger;
                if(t==null||t.Location!=s.Player.Location||Text(s,"done_"+e.Id)!="")continue;
                bool matches=t.Action==action;if(t.Actions!=null)foreach(string id in t.Actions)if(id==action)matches=true;
                if(!matches)continue;
                if(t.RealmId!=s.Player.Cultivation.RealmId||s.Player.Cultivation.Level<t.MinLevel)continue;
                if(t.ExpeditionStage.HasValue&&ExpeditionService.Stage(s)!=t.ExpeditionStage.Value)continue;
                if(LivingWorldService.Day(s,cfg)-LivingWorldService.Int(s,"start")<t.MinDays)continue;
                if(!string.IsNullOrEmpty(t.ResolvedSceneId))
                {
                    string choice=Text(s,"done_"+t.ResolvedSceneId);
                    if(choice==""||(!string.IsNullOrEmpty(t.ResolvedOptionId)&&choice!=t.ResolvedOptionId))continue;
                    int day;if(!int.TryParse(Text(s,"day_"+t.ResolvedSceneId),out day)||LivingWorldService.Day(s,cfg)-day<t.MinDaysAfterResolved)continue;
                }
                if(!string.IsNullOrEmpty(t.RequiredFlag)&&!s.Player.Flags.ContainsKey(t.RequiredFlag))continue;
                if(e.Id==LostPurseService.FoundScene&&!LostPurseService.CanContact(s))continue;
                return e;
            }
            return null;
        }
        public static bool Contact(GameState s,string action,string actionResult,PrototypeConfig cfg,IReadOnlyList<EventDefinition> scenes)
        {
            var e=Candidate(s,action,cfg,scenes);if(e==null)return false;
            if(e.Id==LostPurseService.FoundScene)LostPurseService.Contact(s);
            Set(s,"active",e.Id);Set(s,"origin",actionResult);Set(s,"result","");return true;
        }
        static ActionResult Block(string reason)
        {return new ActionResult{Status=ResultStatus.Blocked,Reason=reason};}
        public static ActionResult Choose(GameState s,string eventId,string optionId,PrototypeConfig cfg,ContentDatabase db,
            IReadOnlyList<EventDefinition> scenes,EventSystem events,PlayerActionService player,IRng rng,MemorySystem memory,RelationshipSystem relations,bool storyAssist=false)
        {
            if(Text(s,"active")!=eventId)return Block("此事已经处理，或当前并未遇见。");
            var e=Find(scenes,eventId);EventOption o=null;
            if(e!=null)foreach(var option in e.Options)if(option.Id==optionId){o=option;break;}
            if(o==null)return Block("没有这个选项。");
            int ap=DailyActionService.ApLeft(s);
            if(ap<o.ActionPoints)return Block("余下行动不足，可改选其他办法。");
            if(!string.IsNullOrEmpty(o.PurseDisposition))
            {string reason=LostPurseService.BlockReason(s,o.PurseDisposition);if(reason!=null)return Block(reason);}
            if(!string.IsNullOrEmpty(o.ExpeditionDisposition))
            {
                string blocked=ExpeditionService.DispositionBlock(s,o.ExpeditionDisposition);
                if(blocked!=null)return Block(blocked);
            }
            var nextOK=Find(scenes,o.NextOnSuccess);var nextFail=Find(scenes,o.NextOnFail);
            if((!string.IsNullOrEmpty(o.NextOnSuccess)&&nextOK==null)||(!string.IsNullOrEmpty(o.NextOnFail)&&nextFail==null))
                return Block("后续内容缺失，尚未结算。");
            var r=events.RunEventOption(s,e,o,cfg,db,rng,storyAssist);if(r.Status==ResultStatus.Blocked)return r;
            if(!string.IsNullOrEmpty(o.PurseDisposition))LostPurseService.Settle(s,o.PurseDisposition,memory,relations,cfg,r);
            if(o.CultProgress!=0)DailyActionService.AddCultProgress(s,o.CultProgress);
            s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(ap-o.ActionPoints);
            if(o.Days>0)
            {
                player.AdvanceTime(s,o.Days,cfg,db,rng);
                s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(ap-o.ActionPoints);
            }
            bool ok=r.Status==ResultStatus.Succeeded;
            string result=(ok?o.ResultOnSuccess:o.ResultOnFail)??"此事已定。";
            if(!string.IsNullOrEmpty(o.ExpeditionDisposition))
                result=ExpeditionService.SettleDisposition(s,o.ExpeditionDisposition,memory,relations,cfg);
            if(r.Check!=null)result=StoryDiceRules.Summary(r.Check)+"。\n"+result;
            Set(s,"result",result);Set(s,"done_"+e.Id,optionId);Set(s,"last_option",optionId);
            Set(s,"day_"+e.Id,LivingWorldService.Day(s,cfg).ToString(System.Globalization.CultureInfo.InvariantCulture));
            string next=ok?o.NextOnSuccess:o.NextOnFail;
            Set(s,"active",next??"");Set(s,"result_event",string.IsNullOrEmpty(next)?e.Id:"");
            if(string.IsNullOrEmpty(next)){Set(s,"ending",result);Set(s,"ending_"+e.Id,result);}
            return r;
        }
        public static void Continue(GameState s){if(Text(s,"active")=="")Set(s,"result_event","");}
        public static string Body(GameState s,EventDefinition e)
        {
            FlagValue flag;string text;
            if(e.TextVariants!=null&&!string.IsNullOrEmpty(e.TextVariantFlag)&&s.Player.Flags.TryGetValue(e.TextVariantFlag,out flag)&&flag.IsString
                &&e.TextVariants.TryGetValue(flag.AsString(),out text))return text;
            return WenxinMirror.Events.EventTextResolver.Resolve(e,s);
        }
        public static string Ending(GameState s)
        {
            var keys=new List<string>();foreach(var pair in s.Player.Flags)
                if(pair.Key.StartsWith(Prefix+"ending_",System.StringComparison.Ordinal)&&pair.Value.IsString)keys.Add(pair.Key);
            keys.Sort(System.StringComparer.Ordinal);var lines=new List<string>();foreach(string key in keys)lines.Add(s.Player.Flags[key].AsString());
            return lines.Count>0?string.Join("\n",lines):Text(s,"ending");
        }
    }
}
