using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;
using WenxinMirror.Events;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _actionSceneBlocked;
        private void ChooseActionScene(string option)
        {
            var e=ActionSceneService.Visible(_root.State,_actionScenes);if(e==null)return;
            if(TryStoryDice(e,option,()=>ChooseActionScene(option)))return;
            var r=ActionSceneService.Choose(_root.State,e.Id,option,_cfg,_content,_actionScenes,_eventSys,_playerSvc,_root.Rng,_memory,_relationship,_storyAssist);
            _lastStoryRoll=r;
            _actionSceneBlocked=r.Status==ResultStatus.Blocked?r.Reason:null;
            if(r.Status!=ResultStatus.Blocked&&_hasActiveSlot)PersistQuestionnaire();
            RefreshAll(null);
        }
        private void RenderActionScene(GameState s)
        {
            var e=ActionSceneService.Visible(s,_actionScenes);if(e==null)return;
            _stageText.text=(e.SceneLabel??(e.Id=="as_expedition_division"?"返宗交药":"后山归途"))+" · "+s.World.Time+" · 余 "+DailyActionService.ApLeft(s)+" 行动";
            _eventTitle.text=e.Title;_eventTitle.color=Gold;
            _diceLine.text="";_feedbackLine.text="";_reactionLine.text="";
            bool choosing=ActionSceneService.Text(s,"active")!="";
            SetBody(136,300,26);
            _eventText.text="【刚才的行动】"+ActionSceneService.Text(s,"origin")+"\n\n"+
                (choosing?ActionSceneService.Body(s,e):"")+"\n"+ActionSceneService.Text(s,"result")+
                (_actionSceneBlocked==null?"":"\n受阻："+_actionSceneBlocked);
            if(choosing&&e.Id=="as_expedition_division")
                _eventText.text+="\n本次收获 "+ExpeditionService.Harvest(s)+" 株；现存护脉草 "+(s.Player.Items.TryGetValue(ExpeditionService.Herb,out var h)?h:0)+" 株。只处置本次收获。";
            float y=450;
            if(choosing)foreach(var o in e.Options)
            {string id=o.Id;MakeOptionButton(o.Text,ref y,()=>ChooseActionScene(id));}
            else MakeOptionButton("继续日常行止",ref y,()=>
            {ActionSceneService.Continue(s);_actionSceneBlocked=null;_curSceneEv=null;_mode=UiMode.Free;
                if(_hasActiveSlot)PersistQuestionnaire();RefreshAll(null);});
        }
    }
}
