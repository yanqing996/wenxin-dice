using System;
using UnityEngine;
using WenxinMirror.Save;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        public string RunCreationAcceptance()
        {
            var oldStore=_slots;int oldSlot=UseSlot;bool oldActive=_hasActiveSlot,oldAcceptance=_acceptanceSession;
            _slots=new InMemorySlotStore();_hasActiveSlot=false;_acceptanceSession=true;
            try
            {
                StartNewGame();OpenCreation(2);SelectCreationDifficulty(2);
                foreach(string id in new[]{"origin_declined","job_forge","past_famine","past_caravan"})ToggleCreationPick(FindCreationOption(id),!id.StartsWith("past_"));
                if(CreationLeft()!=0)return "前置点数计算错误";
                ToggleCreationPick(FindCreationOption("past_famine"),false);
                if(CreationLeft()!=0 || !_creationPicked.Contains("past_famine"))return "取消返还项允许负余点";
                ToggleCreationPick(FindCreationOption("past_caravan"),false);ToggleCreationPick(FindCreationOption("past_famine"),false);
                if(CreationLeft()!=0 || _creationPicked.Contains("past_famine"))return "取消耗点后仍无法取消返还项";
                SelectCreationDifficulty(0);ToggleCreationPick(FindCreationOption("past_caravan"),false);ToggleCreationPick(FindCreationOption("past_gather"),false);
                SelectCreationDifficulty(2);if(_creationDifficulty!=0)return "降难度基数允许透支";
                // Commit must also reject invalid selections injected outside the button path.
                _creationDifficulty=2;CommitCreation();if(!_creationWindow.activeSelf || _slots.Has(2))return "提交负余点仍写入档位";
                _creationDifficulty=0;_creationName.text="<b>甲";CommitCreation();if(!_creationWindow.activeSelf || _slots.Has(2))return "姓名标记注入未拦截";
                _creationName.text="测试修士";CommitCreation();var st=_root.State;
                if(st.Player.Identity.Name!="测试修士" || st.Player.Identity.Occupation!="铸剑学徒")return "角色身份未应用";
                if(!st.Player.Flags.ContainsKey("creation.leftover") || st.Player.Flags["creation.leftover"].AsInt()!=2)return "创建记录点数错误";
                int genGu=st.Player.Ability.GenGu,stone=st.Player.Resources["spiritStone"];LoadSlot(2);
                if(_root.State.Player.Identity.Name!="测试修士" || _root.State.Player.Ability.GenGu!=genGu || _root.State.Player.Resources["spiritStone"]!=stone)return "创建结果读档变化或重复加成";
                CompleteQuestionnaireForTest();ShowTitle();if(CanOpenGameplay)return "标题页允许打开游戏面板";HideTitle();
                OpenCreation(3);_saveWindow.SetActive(false);if(CanOpenGameplay)return "创建页允许打开游戏面板";
                string saved=_slots.Get(2);HandlePanelEscape();if(_creationWindow.activeSelf || saved!=_slots.Get(2))return "取消创建改变既有存档";
                StartNewGame();OpenCreation(3);SelectCreationDifficulty(0);
                ToggleCreationPick(FindCreationOption("past_study"),false);ToggleCreationPick(FindCreationOption("past_ill"),false);
                if(_creationPicked.Contains("past_study") || !_creationPicked.Contains("past_ill") || CreationLeft()!=14)return "互斥经历替换或点数错误";
                ToggleCreationPick(FindCreationOption("past_study"),false);
                if(_creationPicked.Contains("past_ill") || CreationLeft()!=10)return "互斥经历反向替换错误";
                _creationPicked.Clear();
                foreach(string id in new[]{"origin_rogue","job_herb","past_famine","past_ill","past_loss","past_furnace"})ToggleCreationPick(FindCreationOption(id),!id.StartsWith("past_"));
                int baseGen=_root.State.Player.Ability.GenGu,baseWu=_root.State.Player.Ability.WuXing,baseShen=_root.State.Player.Ability.ShenShi;double baseMood=_root.State.Player.Mood;
                int baseLeaf,basePill;_root.State.Player.Items.TryGetValue(RegionalActionService.Leaf,out baseLeaf);_root.State.Player.Items.TryGetValue(RegionalActionService.Pill,out basePill);
                CommitCreation();var created=_root.State.Player;
                if(created.Ability.GenGu!=baseGen-3 || created.Ability.WuXing!=baseWu-1 || created.Ability.ShenShi!=baseShen || created.Mood!=Math.Max(0,baseMood-20))return "返点代价或属性效果未落地";
                if(created.Items[RegionalActionService.Leaf]!=baseLeaf+3 || created.Items[RegionalActionService.Pill]!=basePill+2)return "开局材料未落地";
                LoadSlot(3);if(_root.State.Player.Items[RegionalActionService.Leaf]!=baseLeaf+3 || _root.State.Player.Mood!=created.Mood)return "材料或心境读档重复应用";
                Debug.Log("[角色创建验收] PASS：互斥替换、真实代价、材料与读档、返点取消、难度透支、提交闸门、姓名、身份落地、读档零重复、标题/创建窗口隔离与取消零副作用");return null;
            }
            catch(Exception e){return e.ToString();}
            finally
            {
                _creation=null;CloseDetails();_hasActiveSlot=false;StartNewGame();
                _slots=oldStore;UseSlot=oldSlot;_hasActiveSlot=oldActive;_acceptanceSession=oldAcceptance;
            }
        }
    }
}