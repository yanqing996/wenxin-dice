using System;
using UnityEngine;
using WenxinMirror.Core;
using WenxinMirror.State;
using WenxinMirror.Systems;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        public string RunReleaseFixAcceptance()
        {
            var store=_slots;int slot=UseSlot;bool active=_hasActiveSlot,session=_acceptanceSession;
            string[] originals={store.Get(1),store.Get(2),store.Get(3)};
            _slots=new InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;_acceptanceSession=true;
            try
            {
                StartNewGame();CompleteQuestionnaireForTest();var s=_root.State;
                s.Npcs["chenmo"].Resources.LingGu=5;int gu=s.Player.Resources["lingGu"],ap=DailyActionService.ApLeft(s);
                var paid=_npcEventSvc.RunNpcEvent(s,"chenmo","ne_chenmo_bafeng","ne_a",_cfg,_content);
                if(paid.Status!=ResultStatus.Succeeded||s.Npcs["chenmo"].Resources.LingGu!=3
                    ||s.Player.Resources["lingGu"]!=gu+2||DailyActionService.ApLeft(s)!=ap-1)return "报酬/成本不守恒";
                int mem=s.World.Memory.EventMemories.Count;
                paid=_npcEventSvc.RunNpcEvent(s,"chenmo","ne_chenmo_bafeng","ne_a",_cfg,_content);
                if(paid.Status!=ResultStatus.Blocked||s.World.Memory.EventMemories.Count!=mem||s.Player.Resources["lingGu"]!=gu+2)return "重复把风仍发钱";
                RoundTripExpedition();s=_root.State;
                _playerSvc.AdvanceTime(s,1,_cfg,_content,_root.Rng);DailyActionService.AfterTimeAdvance(s);
                if(_npcEventSvc.RunNpcEvent(s,"chenmo","ne_chenmo_bafeng","ne_a",_cfg,_content).Status!=ResultStatus.Blocked)return "读档跨日重复领取";
                foreach(var gift in new[]{new[]{"liqing","ne_liqing_huanqin","qingxin_pu"},new[]{"zhouyan","ne_zhouyan_cishu","tuna_notes"},new[]{"wushuang","ne_wushuang_zengcao","cuigu_cao"},new[]{"qinxiaoman","ne_qinxiaoman_huili","xiaoman_candy"}})
                {
                    StartNewGame();CompleteQuestionnaireForTest();s=_root.State;int before=RegionalActionService.Item(s,gift[2]);
                    var r=_npcEventSvc.RunNpcEvent(s,gift[0],gift[1],"ne_a",_cfg,_content);
                    if(r.Status!=ResultStatus.Succeeded||RegionalActionService.Item(s,gift[2])!=before+1)return "赠物未交付："+gift[1];
                    mem=s.World.Memory.EventMemories.Count;RoundTripExpedition();s=_root.State;
                    if(_npcEventSvc.RunNpcEvent(s,gift[0],gift[1],"ne_a",_cfg,_content).Status!=ResultStatus.Blocked||s.World.Memory.EventMemories.Count!=mem)return "赠物重复："+gift[1];
                }
                StartNewGame();CompleteQuestionnaireForTest();s=_root.State;s.Npcs["chenmo"].Resources.LingGu=0;
                ap=DailyActionService.ApLeft(s);mem=s.World.Memory.EventMemories.Count;
                if(_npcEventSvc.RunNpcEvent(s,"chenmo","ne_chenmo_bafeng","ne_a",_cfg,_content).Status!=ResultStatus.Blocked
                    ||DailyActionService.ApLeft(s)!=ap||s.World.Memory.EventMemories.Count!=mem)return "无本钱仍收费";
                _npcEventSvc.RunNpcEvent(s,"sun7","ne_sun7_xujiu","ne_a",_cfg,_content);mem=s.World.Memory.EventMemories.Count;
                if(_npcEventSvc.RunNpcEvent(s,"sun7","ne_sun7_xujiu","ne_b",_cfg,_content).Status!=ResultStatus.Blocked||s.World.Memory.EventMemories.Count!=mem)return "同日换选项刷关系";
                StartNewGame();CompleteQuestionnaireForTest();s=_root.State;
                // 查找真实引水选项，不依赖历史事件名。
                foreach(var e in _content.Events)foreach(var o in e.Options)if(o.Id=="e8_b")ShowStoryForPreview(e.Id);
                int day=LivingWorldService.Day(s,_cfg);ap=DailyActionService.ApLeft(s);
                var current=_playerSvc.CurrentEvent(s,_content);
                if(_playerSvc.ChooseOption(s,current.Id,"e8_b",_cfg,_content,_root.Rng).Status==ResultStatus.Blocked)return "翻田被意外阻塞";
                if(LivingWorldService.Day(s,_cfg)!=day+1||DailyActionService.ApLeft(s)!=ap)return "整夜未推进日历";
                StartNewGame();CompleteQuestionnaireForTest();s=_root.State;
                foreach(var e in _sceneQuiz)if(e.Id=="sq_luonan")_curSceneEv=e;
                s.Player.Items["humai_cao"]=0;_mode=UiMode.SceneQuiz;OnChooseSceneQuiz("sq_luonan_b");
                if(_curSceneEv==null)return "缺草药仍清场";
                s.Player.Items["humai_cao"]=1;OnChooseSceneQuiz("sq_luonan_b");
                if(RegionalActionService.Item(s,"humai_cao")!=0||!s.Player.Flags.ContainsKey("side_done_sq_luonan"))return "旧伤药未扣";
                for(int i=1;i<=3;i++)if(store.Get(i)!=originals[i-1])return "真实槽位变动";
                Debug.Log("[试玩收尾验收] PASS：报酬守恒/无本钱零成本、四赠物/读档一次、同日关系防刷、整夜真实日期、旧伤药成本、真实槽隔离");return null;
            }
            catch(Exception e){return e.ToString();}
            finally{_slots=store;UseSlot=slot;_hasActiveSlot=active;_acceptanceSession=session;StartNewGame();}
        }
    }
}
