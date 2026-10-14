using System;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.State;
using WenxinMirror.Systems;
namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private int _dailyTab;
        private void OnRegionalAction(string action)
        {
            if(_combat!=null){_mode=UiMode.Combat;RefreshEventArea();return;}
            string blocked=RegionalActionService.BlockReason(_root.State,action);
            string message=blocked??RegionalActionService.Do(_root.State,action,_root.Rng);
            if(blocked==null){_root.Log.Add("【当地事务】"+message);PlaySfx("ui_page");QueueAutomaticStory();}
            RefreshAll(message);
            if(blocked==null&&_hasActiveSlot)PersistQuestionnaire();
        }
        private void RenderCategorizedDaily(GameState state){RenderSceneWorld(state);}
        private void ClickBottomNavigation(string label)
        {
            if(label=="剧情"){OnAdvanceStory();return;}
            if(label=="同门")
            {
                if(_nearbyCollapsed)_dailySurface.Options.Find("NearbyToggle").GetComponent<Button>().onClick.Invoke();
                return;
            }
            foreach(var button in _mainPage[2].GetComponentsInChildren<Button>())
                if(button.name.StartsWith("Btn_"+label,StringComparison.Ordinal)){button.onClick.Invoke();return;}
            throw new InvalidOperationException("导航入口缺失："+label);
        }
    }
}
