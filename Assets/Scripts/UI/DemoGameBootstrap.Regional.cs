using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.State;
using WenxinMirror.Systems;
using WenxinMirror.Save;
namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        int _bagPage;
        string _selectedBagItem;
        void RenderRegionalBag(GameState st)
        {
            _stageText.text="行囊";_eventTitle.text="随身之物";_eventTitle.color=Gold;
            _diceLine.text="";_feedbackLine.text="";_reactionLine.text="";
            SetBody(140,70,26);_eventText.text="灵谷 "+ResOf(st,"lingGu")+"　｜　灵石 "+ResOf(st,"spiritStone")+"\n选择物品查看用途；可服用的药物在下方使用。";
            var entries=new List<KeyValuePair<string,int>>();foreach(var kv in st.Player.Items)if(kv.Value>0)entries.Add(kv);
            int pages=Math.Max(1,(entries.Count+5)/6);_bagPage=Math.Max(0,Math.Min(pages-1,_bagPage));
            var caption=MakeText((RectTransform)_optionHost,"BagPage",20,TextAnchor.UpperLeft);caption.text=entries.Count==0?"囊中空空，一物无有":"物品 "+(_bagPage+1)+" / "+pages+" 页";caption.color=GoldDim;LayText(caption.rectTransform,230,34,60,-60);
            if(entries.Count>0 && !entries.Exists(e=>e.Key==_selectedBagItem))_selectedBagItem=entries[_bagPage*6].Key;
            var listPanel=MakePanel(_optionHost,"BagListPanel",Paper);
            Stretch(listPanel,new Vector2(0,1),new Vector2(0,1),new Vector2(48,-750),new Vector2(460,-263));listPanel.GetComponent<Image>().raycastTarget=false;
            var detailPanel=MakePanel(_optionHost,"BagDetailPanel",Paper);
            Stretch(detailPanel,new Vector2(0,1),new Vector2(1,1),new Vector2(478,-750),new Vector2(-48,-263));detailPanel.GetComponent<Image>().raycastTarget=false;
            for(int i=_bagPage*6;i<Math.Min(entries.Count,(_bagPage+1)*6);i++)
            {
                int index=i%6;var kv=entries[i];string id=kv.Key;
                var item=MakeButton(_optionHost,"BagItem_"+id,_content.ItemName(id)+" ×"+kv.Value,24,()=>{_selectedBagItem=id;RefreshEventArea();});
                Stretch(item.GetComponent<RectTransform>(),new Vector2(0,1),new Vector2(0,1),new Vector2(64,-286-index*72-56),new Vector2(444,-286-index*72));
                item.GetComponent<PaperButtonSkin>().SetChosen(id==_selectedBagItem);
            }
            if(entries.Count>0)
            {
                MusicText(_optionHost,"BagItemTitle",_content.ItemName(_selectedBagItem),31,500,287,530,52);
                var details=MusicText(_optionHost,"BagDetails",BagPurpose(_selectedBagItem),24,500,355,530,158);details.alignment=TextAnchor.UpperLeft;
                ScrollText(details,(RectTransform)_optionHost,"BagReadingViewport",500,355,530,158);
            }
            int useIndex=0;
            foreach(var kv in st.Player.Items)
            {
                int gain=PillGain(kv.Key);if(kv.Value<=0||gain<=0)continue;string id=kv.Key;
                var use=MakeButton(_optionHost,"Opt_服用"+id,"服用 "+_content.ItemName(id)+"（修为 +"+gain+"）",23,()=>OnUsePill(id));
                Stretch(use.GetComponent<RectTransform>(),new Vector2(0,1),new Vector2(0,1),new Vector2(500,-560-useIndex*66-52),new Vector2(1044,-560-useIndex*66));useIndex++;
            }
            if(pages>1){var previous=MakeButton(_optionHost,"BagPrev","上一页",22,()=>{_bagPage--;_selectedBagItem=null;RefreshEventArea();},_bagPage>0);LayText(previous.GetComponent<RectTransform>(),825,42,60,-580);var next=MakeButton(_optionHost,"BagNext","下一页",22,()=>{_bagPage++;_selectedBagItem=null;RefreshEventArea();},_bagPage<pages-1);LayText(next.GetComponent<RectTransform>(),825,42,580,-60);}
        }
        private static string BagPurpose(string id)
        {
            int gain=PillGain(id);if(gain>0)return "服用可增加修为 "+gain+"，使用后消耗一份。";
            switch(id)
            {
                case RegionalActionService.Leaf:return "配制养气丹的药材。丹房配丹需药材 ×2 与灵谷 ×2；也可在镇上出售。";
                case RegionalActionService.Ore:return "在青溪镇出售：矿材 ×2 可换灵石 ×3，消耗 1 行动。";
                case ExpeditionService.Herb:return "断剑崖历练所得；返宗时可留作自用或分给同门。";
                default:return "旅途中获得的物品。相关用途以任务或当地事务的说明为准。";
            }
        }
        public string RunRegionalAcceptance()
        {
            var store=_slots;var oldRng=_root.Rng;bool active=_hasActiveSlot;int slot=UseSlot;_slots=new InMemorySlotStore();_hasActiveSlot=true;UseSlot=3;
            try
            {
                foreach(var a in RegionalActionService.Actions)foreach(int face in new[]{1,20})
                {
                    StartNewGame();CompleteQuestionnaireForTest();var st=_root.State;st.Player.Location=a.Location;st.Player.Mood=60;st.Player.Resources["lingGu"]=20;st.Player.Resources["spiritStone"]=20;st.Player.Items[RegionalActionService.Leaf]=4;st.Player.Items[RegionalActionService.Ore]=4;
                    var rng=new FaceRng(face);int ap=DailyActionService.ApLeft(st);if(RegionalActionService.Do(st,a.Id,rng)==null || DailyActionService.ApLeft(st)!=ap-1)throw new Exception("地区行动/扣行动错误："+a.Id);
                    int expected=(a.Id=="forest_herb"||a.Id=="cliff_train"||a.Id=="cliff_ore")?1:0;if(rng.Calls!=expected)throw new Exception("骰子消耗错误："+a.Id);
                    st.Player.Location="invalid";int n=rng.Calls;_saveSvc.SaveToSlot(3,st,_root.Log,_slots);string before=_slots.Get(3);if(RegionalActionService.Do(st,a.Id,rng)!=null||rng.Calls!=n)throw new Exception("错地区仍执行："+a.Id);_saveSvc.SaveToSlot(3,st,_root.Log,_slots);if(_slots.Get(3)!=before)throw new Exception("错地区仍改变状态："+a.Id);
                    st.Player.Location=a.Location;st.Player.Flags[DailyActionService.FlagAp]=new FlagValue(0);if(RegionalActionService.Do(st,a.Id,rng)!=null||rng.Calls!=n)throw new Exception("零行动仍执行："+a.Id);
                }
                StartNewGame();CompleteQuestionnaireForTest();var state=_root.State;state.Player.Location="danfang";state.Player.Items[RegionalActionService.Leaf]=0;int ap0=DailyActionService.ApLeft(state);var testRng=new FaceRng(20);if(RegionalActionService.Do(state,"refine_pill",testRng)!=null||DailyActionService.ApLeft(state)!=ap0||testRng.Calls!=0)throw new Exception("缺药材消耗行动");
                foreach(string id in new[]{"refine_pill","buy_pill_sect","buy_pill_town","town_inn","sell_leaf","sell_ore"}) { StartNewGame();CompleteQuestionnaireForTest();var blocked=_root.State;foreach(var a in RegionalActionService.Actions)if(a.Id==id)blocked.Player.Location=a.Location;blocked.Player.Mood=60;blocked.Player.Resources["lingGu"]=0;blocked.Player.Resources["spiritStone"]=0;blocked.Player.Items[RegionalActionService.Leaf]=0;blocked.Player.Items[RegionalActionService.Ore]=0;_saveSvc.SaveToSlot(3,blocked,_root.Log,_slots);string snapshot=_slots.Get(3);int calls=testRng.Calls;if(RegionalActionService.Do(blocked,id,testRng)!=null||testRng.Calls!=calls)throw new Exception("缺资源仍执行："+id);_saveSvc.SaveToSlot(3,blocked,_root.Log,_slots);if(_slots.Get(3)!=snapshot)throw new Exception("缺资源改变存档："+id); }
                StartNewGame();CompleteQuestionnaireForTest();state=_root.State;
                state.Player.Location="qingxuan_hou";RegionalActionService.Do(state,"forest_scout",testRng);RoundTripExpedition();state=_root.State;if(!RegionalActionService.Scouted(state))throw new Exception("侦察读档丢失");
                CombatService.Start(state,"duanjianya",testRng);if(!RegionalActionService.Scouted(state))throw new Exception("其他战斗吃掉侦察");var fight=CombatService.Start(state,"qingxuan_hou",testRng);if(fight.EnemyAtk!=4||RegionalActionService.Scouted(state))throw new Exception("后山侦察未生效");DailyActionService.AfterTimeAdvance(state);if(CombatService.Start(state,"qingxuan_hou",testRng).EnemyAtk!=6)throw new Exception("侦察重复生效");
                StartNewGame();CompleteQuestionnaireForTest();state=_root.State;state.Player.Location="lingtian";RegionalActionService.Do(state,"field_herb",testRng);RegionalActionService.Do(state,"field_herb",testRng);state.Player.Location="danfang";RegionalActionService.Do(state,"refine_pill",testRng);RoundTripExpedition();state=_root.State;if(RegionalActionService.Item(state,RegionalActionService.Pill)!=1||RegionalActionService.Item(state,RegionalActionService.Leaf)!=0)throw new Exception("药圃配丹读档链失败");
                _mode=UiMode.Bag;RefreshAll(null);int cult=DailyActionService.CultProgress(state);ClickVisibleStoryButton("服用 养气丹（修为 +6）");if(DailyActionService.CultProgress(state)!=cult+6||RegionalActionService.Item(state,RegionalActionService.Pill)!=0)throw new Exception("背包服丹按钮失效");
                foreach(string loc in new[]{"qingxuan_outer","qingxuan_hou","duanjianya","lingtian","danfang","xiaozhen"})for(int tab=0;tab<3;tab++)
                {
                    if(LocName(loc)==loc)throw new Exception("地区名暴露内部编号："+loc);state.Player.Location=loc;_dailyTab=tab;_mode=UiMode.Free;RefreshAll(null);string layout=CheckOptionsVisible();if(layout!=null)throw new Exception(loc+"/"+tab+":"+layout);
                    foreach(var button in _optionHost.GetComponentsInChildren<Button>())if(button.name.Contains("行走剧情")||button.name.Contains("拜访 NPC")||button.name.Contains("前往别处"))throw new Exception("中心仍有重复导航");
                    foreach(var a in RegionalActionService.At(loc,tab)){bool found=false;foreach(var person in CurrentScenePlace.Contacts)if(Array.IndexOf(person.Actions,a.Id)>=0)found=true;if(!found)throw new Exception("当地委托人缺失："+a.Id);}
                }
                ClickBottomNavigation("地图");OnMoveTo("lingtian");if(_mode!=UiMode.Free||_dailyTab!=0||!_eventTitle.text.Contains("药圃"))throw new Exception("地图选择没有打开当地事务");
                ClickBottomNavigation("剧情");if(_mode!=UiMode.Mainline)throw new Exception("剧情导航失效");state.Player.Location="qingxuan_outer";PauseDialogue();_mode=UiMode.Free;RefreshAll(null);ClickBottomNavigation("同门");if(!NearbyVisible)throw new Exception("同门导航失效");_peersWindow.SetActive(false);
                foreach(string id in new[]{"cuigu_cao","zhuji_dan","humai_cao",RegionalActionService.Leaf,RegionalActionService.Ore,RegionalActionService.Pill})state.Player.Items[id]=3;
                _mode=UiMode.Bag;RefreshAll(null);string bag=CheckOptionsVisible();if(bag!=null)throw new Exception("完整背包："+bag);
                Debug.Log("[地区差异化验收] PASS：17行动双骰面、地区/AP闸门、材料配丹读档与真实服丹按钮、侦察跨战斗一次生效、18地区分类页、唯一导航与完整背包");return null;
            }
            catch(Exception ex){return "地区差异化："+ex;}
            finally{_slots=store;_hasActiveSlot=active;UseSlot=slot;_root.Rng=oldRng;StartNewGame();}
        }
    }
}

