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
        public string RunCostAuditAcceptance()
        {
            var store=_slots;int slot=UseSlot;bool active=_hasActiveSlot,session=_acceptanceSession;
            string[] originals={store.Get(1),store.Get(2),store.Get(3)};
            _slots=new InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;_acceptanceSession=true;
            try
            {
                StartNewGame();CompleteQuestionnaireForTest();var s=_root.State;
                var rng=new LivingSequenceRng(20);_root.Rng=rng;
                foreach(var e in _randomEvents)if(e.Id=="r2_kuji")_curRandomEv=e;
                if(_curRandomEv==null)return "缺少分粮事件";
                var pending=_curRandomEv;_mode=UiMode.RandomEvent;
                s.Player.Resources["lingGu"]=0;int memories=s.World.Memory.EventMemories.Count;
                int ap=DailyActionService.ApLeft(s);var day=s.World.Time;double mood=s.Player.Mood;
                OnChooseRandom("r2_a");
                if(_mode!=UiMode.RandomEvent||_curRandomEv!=pending)return "受阻事件关闭";
                if(rng.Calls!=0||s.World.Memory.EventMemories.Count!=memories||s.Player.Mood!=mood
                    ||DailyActionService.ApLeft(s)!=ap||!s.World.Time.Equals(day)||s.Player.Resources["lingGu"]!=0)return "资源受阻仍结算";
                OnChooseRandom("r2_b");
                if(_curRandomEv!=null||_mode!=UiMode.Free)return "无法改选免费出口";

                StartNewGame();CompleteQuestionnaireForTest();s=_root.State;
                s.Player.Items[RegionalActionService.Pill]=2;
                DailyActionService.AddCultProgress(s,40);ap=DailyActionService.ApLeft(s);day=s.World.Time;
                OnUsePill(RegionalActionService.Pill);
                if(s.Player.Items[RegionalActionService.Pill]!=2||DailyActionService.CultProgress(s)!=40
                    ||DailyActionService.ApLeft(s)!=ap||!s.World.Time.Equals(day))return "满准备服药仍扣物";
                s.Player.Flags[DailyActionService.FlagCult]=new FlagValue(35);OnUsePill(RegionalActionService.Pill);
                if(s.Player.Items[RegionalActionService.Pill]!=1||DailyActionService.CultProgress(s)!=40)return "有效服药没有按上限结算";
                OnUsePill(RegionalActionService.Pill);
                if(s.Player.Items[RegionalActionService.Pill]!=1)return "满准备再次扣药";
                string failure=RunLivingCostAcceptance();if(failure!=null)return "既有时间/物资: "+failure;
                failure=RunAcceptanceV095();if(failure!=null)return "战斗资源回归: "+failure;
                for(int i=1;i<=3;i++)if(store.Get(i)!=originals[i-1])return "真实存档改变";
                Debug.Log("[成本盘点验收] PASS：随机受阻保留/改选、满准备不耗药/有效服药、三日/七日真实时间、资源结算、战斗资源回归、三个真实槽位隔离");
                return null;
            }
            catch(Exception e){return e.ToString();}
            finally{_slots=store;UseSlot=slot;_hasActiveSlot=active;_acceptanceSession=session;StartNewGame();}
        }
    }
}
