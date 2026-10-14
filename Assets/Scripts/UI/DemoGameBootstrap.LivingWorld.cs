using UnityEngine;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _livingPerson, _livingNotice;
        private static string LivingNpc(string person)=>person=="sun"?"sun7":person=="li"?"liqing":"zhouyan";
        private void OpenLivingWorld(string person=null)
        {
            if(_root.State.Phase=="quiz")return;
            _livingPerson=person;
            _livingNotice=person==null?null:SceneNpcLocation(LivingNpc(person))!=_root.State.Player.Location?"请前往"+LocName(SceneNpcLocation(LivingNpc(person)))+"相见。":LivingWorldService.Act(_root.State,person+"_chat",_cfg,_content,_memory,_relationship);
            _mode=UiMode.LivingWorld;RefreshAll(null);
        }
        private void LivingAct(string action)
        {
            string npc=LivingNpc(action.Split('_')[0]);
            if(SceneNpcLocation(npc)!=_root.State.Player.Location)
            {_livingNotice="请前往"+LocName(SceneNpcLocation(npc))+"与"+_root.State.Npcs[npc].Identity.Name+"相见。";RefreshAll(null);return;}
            _livingNotice=LivingWorldService.Act(_root.State,action,_cfg,_content,_memory,_relationship);
            if(action=="sun_support" && LivingWorldService.Int(_root.State,"sun_support")==1)
                _playerSvc.ReserveChapterSupport(_root.State,_cfg);
            _root.Log.Add("【山门近事】"+_livingNotice);RefreshAll(null);
            if(_hasActiveSlot)PersistQuestionnaire();
        }
        private void RenderLivingWorld(GameState st)
        {
            _stageText.text="山门近事 · "+st.World.Time;
            _eventTitle.text=_livingPerson==null?"别人也在生活的山门":_content.LivingWorld.Text(_livingPerson+"_busy").Split('：')[0].Substring(0,2)+"的近况";
            _eventTitle.color=Gold;_reactionLine.text="";_diceLine.text="";_feedbackLine.text="";
            string npc=_livingPerson=="sun"?"sun7":_livingPerson=="li"?"liqing":"zhouyan";
            _eventText.text=_livingNotice??(_livingPerson==null?_content.LivingWorld.Text("intro"):LivingWorldService.Reply(st,npc,_content));
            SetBody(145,285,25);float y=460;
            if(_livingPerson==null)
            {
                foreach(string person in new[]{"sun","li","zhou"})
                {string id=LivingNpc(person);MakeOptionButton(_root.State.Npcs[id].Identity.Name+" · 前往"+LocName(SceneNpcLocation(id)),ref y,()=>{_mode=UiMode.Free;OnMoveTo(SceneNpcLocation(id));OpenSceneContact(_scenePresence.Person(id));});}
            }
            else if(SceneNpcLocation(npc)==st.Player.Location)
            {
                string person=_livingPerson;
                MakeOptionButton("聊聊近况 · 不耗行动",ref y,()=>LivingAct(person+"_chat"));
                if(person=="sun")
                {
                    if(LivingWorldService.Int(st,"sun_done")==0)MakeOptionButton("料理田渠 · 连续三天，宗门供伙食",ref y,()=>{
                        var ev=_playerSvc.CurrentEvent(st,_content);
                        if(ev!=null&&ev.Id=="e1_lingtian")OnChooseMainline(ev.Id,"e1_a");
                        else {_livingNotice="眼下没有这份修渠差事。你仍可以回访，也可以按自己的路线继续修行。";RefreshAll(null);}
                    });
                    MakeOptionButton("约绳索协助 · 1行动，今明两日有效",ref y,()=>LivingAct("sun_support"));
                }
                else if(person=="li")
                {
                    MakeOptionButton("一起查证材料 · 1行动",ref y,()=>LivingAct("li_help"));
                    MakeOptionButton("请教识药 · 完成练习并回访后，1行动",ref y,()=>LivingAct("li_advice"));
                }
                else MakeOptionButton("阅读公开讲义 · 1行动，准备 +4，仅一次",ref y,()=>LivingAct("zhou_class"));
                MakeOptionButton("返回山门近事",ref y,()=>OpenLivingWorld());
            }
            else MakeOptionButton("前往"+LocName(SceneNpcLocation(npc))+"相见",ref y,()=>{_mode=UiMode.Free;OnMoveTo(SceneNpcLocation(npc));OpenSceneContact(_scenePresence.Person(npc));});
            MakeOptionButton("返回日常行止",ref y,()=>{_mode=UiMode.Free;RefreshAll(null);});
        }
    }
}
