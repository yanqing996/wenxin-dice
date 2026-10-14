using WenxinMirror.Data;
using WenxinMirror.State;

namespace WenxinMirror.Systems
{
    public static class AutomaticStoryService
    {
        public const string CompletedDay="story.auto.completed_day";
        public static int Day(GameState state)
        {
            var time=state.World.Time;
            return time.Year*360+(time.Month-1)*30+time.Day;
        }
        public static bool Ready(GameState state,EventDefinition story,bool gate)
        {
            if(!Eligible(state,story,gate))return false;
            if(story.Guide?.Location!=null && story.Guide.Location!=state.Player.Location)return false;
            return true;
        }
        public static bool Eligible(GameState state,EventDefinition story,bool gate)
        {
            if(state.Phase!="event" || state.Player.Breakthrough!=null || state.Player.AcceptAns!=null || story==null || !gate)return false;
            return !state.Player.Flags.TryGetValue(CompletedDay,out var day) || Day(state)>day.AsInt();
        }
        public static void Completed(GameState state)
        {
            state.Player.Flags[CompletedDay]=new FlagValue(Day(state));
        }
    }
}
