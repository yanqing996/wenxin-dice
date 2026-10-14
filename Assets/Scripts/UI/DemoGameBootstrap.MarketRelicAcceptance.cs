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
        private void PreparePublicScene(bool market,int face=20)
        {
            StartNewGame();CompleteQuestionnaireForTest();
            _playerSvc.AdvanceTime(_root.State,3,_cfg,_content,_root.Rng);DailyActionService.AfterTimeAdvance(_root.State);
            _root.State.Player.Location=market?"xiaozhen":"duanjianya";
            _root.State.Player.Resources["lingGu"]=20;_root.State.Player.Resources["spiritStone"]=10;
            _root.State.Npcs["chenmo"].Resources.SpiritStone=20;
            _root.Rng=new LivingSequenceRng(face);
            OnDaily(market?"trade_sell":"explore");
        }
        private void FinishPublicResult()
        {ActionSceneService.Continue(_root.State);_curSceneEv=null;_mode=UiMode.Free;RefreshAll(null);}
        private void PreparePublicScenePreview(string page)
        {
            bool market=page.StartsWith("market-",StringComparison.Ordinal);
            PreparePublicScene(market,page.EndsWith("failed",StringComparison.Ordinal)?1:20);HideTitle();
            if(page=="market-failed")ChooseActionScene("as_market_proof");
            if(page=="market-result")ChooseActionScene("as_market_pay");
            if(page=="market-revisit")
            {ChooseActionScene("as_market_pay");FinishPublicResult();OnAdvanceTime(3);OnDaily("trade_sell");}
            if(page=="relic-failed")ChooseActionScene("as_relic_read");
            if(page=="relic-handover"||page=="relic-revisit")ChooseActionScene("as_relic_register");
            if(page=="relic-revisit")
            {ChooseActionScene("as_relic_return");FinishPublicResult();OnAdvanceTime(3);OnDaily("explore");}
            RefreshAll(null);
        }
        public string RunMarketRelicAcceptance()
        {
            var store=_slots;int slot=UseSlot;bool active=_hasActiveSlot;var rng=_root.Rng;
            string[] original={store.Get(1),store.Get(2),store.Get(3)};
            _slots=new InMemorySlotStore();UseSlot=3;_hasActiveSlot=true;
            try
            {
                StartNewGame();CompleteQuestionnaireForTest();var s=_root.State;s.Player.Location="xiaozhen";
                if(ActionSceneService.Candidate(s,"trade_sell",_cfg,_actionScenes)!=null)return "坊市日期前置失效";
                foreach(int face in new[]{1,20})
                {
                    PreparePublicScene(true,face);s=_root.State;var fixedRng=(LivingSequenceRng)_root.Rng;
                    if(_curSceneEv.Id!="as_market_dispute"||s.Player.Resources["lingGu"]!=16||s.Player.Resources["spiritStone"]!=11||DailyActionService.ApLeft(s)!=2)return "实际交易未先结算";
                    if(!ActionSceneService.Text(s,"origin").Contains("换灵石"))return "原交易结果丢失";
                    int date=LivingWorldService.Day(s,_cfg),calls=fixedRng.Calls,mem=s.World.Memory.EventMemories.Count;
                    s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);ChooseActionScene("as_market_proof");
                    if(fixedRng.Calls!=calls||s.World.Memory.EventMemories.Count!=mem||ActionSceneService.Text(s,"active")!="as_market_dispute")return "受阻查验有副作用";
                    s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(2);
                    RoundTripExpedition();OnLoad();s=_root.State;ChooseActionScene("as_market_proof");
                    if(fixedRng.Calls!=calls+1||DailyActionService.ApLeft(s)!=1||LivingWorldService.Day(s,_cfg)!=date)return "查验费用或骰数错误";
                    if(face==1)
                    {
                        if(_curSceneEv.Id!="as_market_unclear")return "查验失败无后续";
                        RoundTripExpedition();OnLoad();s=_root.State;
                        s.Player.Resources["spiritStone"]=0;mem=s.World.Memory.EventMemories.Count;ChooseActionScene("as_market_pay_later");
                        if(s.World.Memory.EventMemories.Count!=mem||_curSceneEv.Id!="as_market_unclear")return "垫款不足清场";
                        ChooseActionScene("as_market_refer");
                    }
                    else if(!s.Player.Flags["market_resolution"].IsString||s.Player.Flags["market_resolution"].AsString()!="proof")return "成功查证无结果旗标";
                    FinishPublicResult();
                    if(ActionSceneService.Candidate(s,"trade_sell",_cfg,_actionScenes)!=null)return "三日回访提前开放";
                    OnAdvanceTime(3);OnDaily("trade_sell");
                    // 失败样例已耗尽可卖灵谷时应有其他真实交易方式。
                    if(_curSceneEv==null||_curSceneEv.Id!="as_market_revisit")return "坊市后续没有接通";
                    if(face==1&&!_eventText.text.Contains("按你指的方向"))return "转介回访正文不符";
                    int progress=DailyActionService.CultProgress(_root.State);ChooseActionScene("as_market_learn");
                    if(DailyActionService.CultProgress(_root.State)!=progress+4)return "实际练习未计收益";
                    mem=_root.State.World.Memory.EventMemories.Count;ChooseActionScene("as_market_learn");
                    if(_root.State.World.Memory.EventMemories.Count!=mem)return "坊市后续重复收益";
                }
                foreach(string choice in new[]{"as_market_pay","as_market_leave"})
                {
                    PreparePublicScene(true);s=_root.State;int stone=s.Player.Resources["spiritStone"],ap=DailyActionService.ApLeft(s);
                    ChooseActionScene(choice);
                    if(s.Player.Resources["spiritStone"]!=stone-(choice=="as_market_pay"?1:0)||DailyActionService.ApLeft(s)!=ap)return "垫款费用不真实";
                    if(choice=="as_market_pay"&&s.Player.Flags["market_fee_paid"].AsInt()!=1)return "摊位付款账缺失";
                    RoundTripExpedition();OnLoad();FinishPublicResult();OnAdvanceTime(3);OnDaily("trade_buy");
                    if(_curSceneEv==null||_curSceneEv.Id!="as_market_revisit")return "双向交易未接回访";
                    if(choice=="as_market_leave"&&!_eventText.text.Contains("你没有参加"))return "未参与却虚构帮助";
                    ChooseActionScene("as_market_greet");
                }
                foreach(string choice in new[]{"as_relic_take","as_relic_leave","as_relic_register","as_relic_read"})
                {
                    PreparePublicScene(false);s=_root.State;var fixedRng=(LivingSequenceRng)_root.Rng;
                    int owner=s.Npcs["chenmo"].Resources.SpiritStone,player=s.Player.Resources["spiritStone"],calls=fixedRng.Calls;
                    int ownerMem=s.Npcs["chenmo"].Memory.EventMemoryIds.Count;
                    if(owner!=18||LostPurseService.Hold(s)!=2||player!=10||_curSceneEv.Id!="as_relic_found")return "失物账未隔离钱包";
                    RefreshAll(null);RefreshAll(null);RoundTripExpedition();OnLoad();s=_root.State;
                    if(s.Npcs["chenmo"].Resources.SpiritStone!=owner||LostPurseService.Hold(s)!=2||fixedRng.Calls!=calls)return "刷新读档重复扣失物资金";
                    ChooseActionScene(choice);
                    if(choice=="as_relic_take"||choice=="as_relic_leave")
                    {
                        if(s.Player.Resources["spiritStone"]!=player+(choice=="as_relic_take"?2:0)||s.Npcs["chenmo"].Memory.EventMemoryIds.Count!=ownerMem)return "私下取物NPC凭空知情或金额错";
                        int amount=s.Player.Resources["spiritStone"];ChooseActionScene(choice);
                        if(s.Player.Resources["spiritStone"]!=amount)return "取物重复得钱";
                        FinishPublicResult();if(ActionSceneService.Candidate(s,"explore",_cfg,_actionScenes)!=null)return "原物重复接触";
                    }
                    else
                    {
                        if(_curSceneEv.Id!="as_relic_handover")return "辨认后没有交还选择";
                        RoundTripExpedition();OnLoad();s=_root.State;ChooseActionScene("as_relic_return");
                        if(s.Npcs["chenmo"].Resources.SpiritStone!=20||s.Player.Resources["spiritStone"]!=10||LostPurseService.Hold(s)!=0
                            ||s.Npcs["chenmo"].Memory.EventMemoryIds.Count!=ownerMem+1||s.Player.Location!="qingxuan_outer")return "交还没有守恒或记忆";
                        int mem=s.World.Memory.EventMemories.Count;ChooseActionScene("as_relic_return");
                        if(s.World.Memory.EventMemories.Count!=mem||s.Npcs["chenmo"].Resources.SpiritStone!=20)return "交还重复结算";
                        RoundTripExpedition();OnLoad();FinishPublicResult();s=_root.State;
                        if(ActionSceneService.Candidate(s,"explore",_cfg,_actionScenes)!=null)return "失物回信提前出现";
                        OnAdvanceTime(3);OnDaily("explore");
                        if(_curSceneEv==null||_curSceneEv.Id!="as_relic_revisit")return "陈墨回信未接通";
                        int progress=DailyActionService.CultProgress(_root.State);ChooseActionScene("as_relic_practice");
                        if(DailyActionService.CultProgress(_root.State)!=progress+4)return "回信练习未计收益";
                    }
                }
                PreparePublicScene(false,1);s=_root.State;ChooseActionScene("as_relic_read");
                if(_curSceneEv.Id!="as_relic_unclear")return "失物辨认失败无出口";
                RoundTripExpedition();OnLoad();s=_root.State;s.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);
                int count=s.World.Memory.EventMemories.Count;ChooseActionScene("as_relic_register_later");
                if(s.World.Memory.EventMemories.Count!=count||_curSceneEv.Id!="as_relic_unclear")return "无余力查认仍收费";
                ChooseActionScene("as_relic_leave_later");
                if(ActionSceneService.Text(s,"active")!=""||LostPurseService.Hold(s)!=2)return "无余力无法放回失物";
                // 新查询须保持只读；旧模式与不同地点不加入这两条故事。
                StartNewGame();CompleteQuestionnaireForTest();s=_root.State;s.Player.Flags.Remove(LivingWorldService.Prefix+"enabled");
                s.Player.Location="xiaozhen";if(ActionSceneService.Contact(s,"trade_sell","",_cfg,_actionScenes))return "旧模式强制触发";
                for(int i=1;i<=3;i++)if(store.Get(i)!=original[i-1])return "验收触及调用者存档";
                Debug.Log("[坊市与遗物验收] PASS：实际交易/探索接触、日期/回访、查验成败/受阻、真实垫款、失物资金守恒/归属、隐私/通知、活动/结果读档、防重复、练习成本、旧模式、真实槽位隔离");return null;
            }
            catch(Exception ex){return ex.ToString();}
            finally{_slots=store;UseSlot=slot;_hasActiveSlot=active;_root.Rng=rng;StartNewGame();}
        }
    }
}
