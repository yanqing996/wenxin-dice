using System;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private Button SettingsButton(string name)
        {
            foreach(var button in _settingsWindow.GetComponentsInChildren<Button>()) if(button.name==name) return button;
            throw new InvalidOperationException("设置按钮缺失："+name);
        }
        public string RunSettingsLayoutAcceptance()
        {
            var store=_slots;int slot=UseSlot;bool active=_hasActiveSlot;float sfx=_sfxVolume;
            _slots=new InMemorySlotStore();UseSlot=2;_hasActiveSlot=true;
            try
            {
                StartNewGame();CompleteQuestionnaireForTest();_mode=UiMode.Free;RefreshAll(null);
                var bottom=_mainPage[2].GetComponentsInChildren<Button>();
                if(bottom.Length!=3) return "应保留背包、任务与地图三个导航入口";
                foreach(var button in bottom)
                    if(button.name.Contains("封存") || button.name.Contains("乐坊") || button.name.Contains("取回") || button.name.Contains("人物") || button.name.Contains("剧情") || button.name.Contains("日常")) return "导航仍留有旧入口";
                var avatar=_mainPage[0].transform.Find("HeroStatusCard/HeroPortrait").GetComponent<Button>();
                avatar.onClick.Invoke();
                if(!_attributesWindow.activeSelf)return "头像点击没有打开人物";
                HandlePanelEscape();
                foreach(var place in _scenePlaces)
                {
                    _root.State.Player.Location=place.Id;_mode=UiMode.Free;RefreshAll(null);
                    string layout=CheckOptionsVisible();if(layout!=null)return place.Id+"："+layout;
                }
                _root.State.Player.Location="qingxuan_outer";_nearbyCollapsed=true;RefreshAll(null);int sounds=_uiSoundCount;
                ClickBottomNavigation("同门");
                if(!NearbyVisible || _uiSoundCount<=sounds || _lastUiSound!="ui_click") return "外门同门点击没有二维音效或拜访失效";
                if(_uiSfx==null || _uiSfx.spatialBlend!=0) return "UI 音效仍受空间距离影响";
                var clip=Resources.Load<AudioClip>("Audio/ui_click");
                if(clip==null || clip.length<=0 || clip.length>.3f) return "短点击音效缺失";
                clip.LoadAudioData();var samples=new float[clip.samples*clip.channels];
                if(!clip.GetData(samples,0)) return "点击音效无法读取";
                float peak=0;foreach(float sample in samples) peak=Mathf.Max(peak,Mathf.Abs(sample));
                if(peak<.02f) return "点击音效静音或过弱";
                _peersWindow.SetActive(false);
                _mainPage[0].transform.parent.Find("SettingsToggle").GetComponent<Button>().onClick.Invoke();
                SelectSettingsTab(0);
                if(!_settingsWindow.activeSelf || SettingsButton("ApplyDisplay")==null) return "设置显示页打不开";
                SettingsButton("SettingsTab_1").onClick.Invoke();SettingsButton("SfxQuieter").onClick.Invoke();
                if(_sfxVolume>=sfx && sfx>0) return "音效音量无法调节";
                SettingsButton("SettingsTab_2").onClick.Invoke();SettingsButton("SaveCurrent").onClick.Invoke();
                if(!_slots.Has(2)) return "设置页保存入口失效";
                SettingsButton("LoadSlots").onClick.Invoke();if(!_saveWindow.activeSelf) return "设置页读档入口失效";
                _saveWindow.SetActive(false);OpenQuitConfirmation();
                foreach(var button in _quitWindow.GetComponentsInChildren<Button>())
                    if(button.name=="SaveAndQuit") { button.onClick.Invoke();break; }
                if(!_quitRequestedForTest || !_slots.Has(2)) return "保存退出接线失效";
                Debug.Log("[设置与布局验收] PASS：六地区人物、头像人物入口、右下齿轮地图、背包任务入口、二维点击音效、音量、存档与退出接线");
                return null;
            }
            catch(Exception e) { return "设置与布局验收异常："+e; }
            finally { _sfxVolume=sfx;_slots=store;UseSlot=slot;_hasActiveSlot=active;_quitRequestedForTest=false;StartNewGame(); }
        }
        private System.Collections.IEnumerator VerifySettingsDisplay()
        {
            int width=Screen.width,height=Screen.height;var mode=Screen.fullScreenMode;
            int selection=_pendingResolution,pendingMode=_pendingMode;
            _settingsDisplayFailure=null;
            var target=new Vector2Int(width==1280?1600:1280,width==1280?900:720);
            if(!_displaySizes.Contains(target)) _displaySizes.Add(target);
            _pendingResolution=_displaySizes.IndexOf(target);_pendingMode=0;
            ApplyDisplayPreview();
            yield return new WaitForSecondsRealtime(.8f);
            if(Screen.width!=target.x || Screen.height!=target.y || Screen.fullScreenMode!=FullScreenMode.Windowed)
                _settingsDisplayFailure="[显示设置验收] FAIL：分辨率或窗口化未应用";
            // Exercise the same timeout path used when a player does not confirm the preview.
            _displayDeadline=Time.unscaledTime-1;UpdateSettingsInput();
            yield return new WaitForSecondsRealtime(.8f);
            if(Screen.width!=width || Screen.height!=height || Screen.fullScreenMode!=mode || _displayPreview)
                _settingsDisplayFailure="[显示设置验收] FAIL：自动恢复失效";
            _pendingResolution=selection;_pendingMode=pendingMode;_settingsWindow.SetActive(false);
            if(_settingsDisplayFailure==null) Debug.Log("[显示设置验收] PASS：实际分辨率切换、窗口化、超时恢复；未修改用户显示偏好");
        }
    }
}
