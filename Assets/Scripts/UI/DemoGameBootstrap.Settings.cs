using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private const string SettingsPrefs="WenxinMirror.Settings.";
        private GameObject _settingsWindow,_quitWindow,_settingsToggle;
        private RectTransform _settingsContents;
        private Text _settingsNotice,_sfxValue,_musicValue,_currentDisplayValue;
        private AudioSource _uiSfx;
        private float _sfxVolume=.55f;
        private string _lastUiSound,_settingsDisplayFailure;
        private int _uiSoundCount,_settingsTab,_pendingResolution,_pendingMode;
        private readonly List<Vector2Int> _displaySizes=new List<Vector2Int>();
        private bool _displayPreview,_quitRequestedForTest;
        private float _displayDeadline;
        private int _restoreWidth,_restoreHeight;
        private FullScreenMode _restoreMode;

        private void InitializeUiAudio()
        {
            _uiSfx=gameObject.AddComponent<AudioSource>();
            _uiSfx.playOnAwake=false; _uiSfx.spatialBlend=0; _uiSfx.volume=1;
        }
        private void InitializeSettings(Transform canvas)
        {
            _sfxVolume=Mathf.Clamp01(ReadOptionalPreference(() => PlayerPrefs.GetFloat(SettingsPrefs+"SfxVolume",.55f), .55f));
            InitializeUiAudio();
            int nativeW=Screen.currentResolution.width,nativeH=Screen.currentResolution.height;
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1280,800),new Vector2Int(1600,900),new Vector2Int(1920,1080),new Vector2Int(2560,1440)})
                if(nativeW==0 || (size.x<=nativeW && size.y<=nativeH)) _displaySizes.Add(size);
            if(_displaySizes.Count==0) _displaySizes.Add(new Vector2Int(1280,720));
            var current=new Vector2Int(Screen.width,Screen.height);
            if(!_displaySizes.Contains(current)) _displaySizes.Add(current);
            var panel=Window(canvas,"SettingsWindow",1080,790,out _settingsWindow);
            WindowHeading(panel,"设置",1080,_settingsWindow);
            var contents=new GameObject("SettingsContents",typeof(RectTransform)); contents.transform.SetParent(panel,false);
            _settingsContents=(RectTransform)contents.transform;
            Stretch(_settingsContents,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _settingsNotice=MusicText(panel,"SettingsNotice","",21,35,632,1010,60);_settingsNotice.color=MirrorJade;
            MusicButton(panel,"QuitGame","退出游戏",845,706,200,OpenQuitConfirmation);
            MusicText(panel,"SettingsHint","Esc 打开 / 关闭设置",20,35,711,580,48).color=GoldDim;
            var quit=Window(canvas,"QuitWindow",850,380,out _quitWindow);
            WindowHeading(quit,"退出游戏",850,_quitWindow);
            MusicText(quit,"QuitHint","离开之前，可以保存当前档位的进度。",25,35,110,780,90);
            var saveQuit=MusicButton(quit,"SaveAndQuit","保存并退出",35,250,235,()=>ExitGame(true));
            saveQuit.GetComponentInParent<Button>(true).interactable=false;
            MusicButton(quit,"QuitWithoutSave","直接退出",300,250,235,()=>ExitGame(false));
            MusicButton(quit,"CancelQuit","继续游玩",565,250,250,()=>_quitWindow.SetActive(false));
            var toggle=MakeButton(canvas,"SettingsToggle","",23,ToggleSettings);_settingsToggle=toggle;
            Stretch(toggle.GetComponent<RectTransform>(),new Vector2(1,0),new Vector2(1,0),new Vector2(-116,28),new Vector2(-28,116));
            toggle.GetComponent<PaperButtonSkin>().SetRound();
            var gear=MakeImage(toggle.transform,"SettingsGear",ThemeJade);gear.sprite=QuietInkSprites.Gear;
            Stretch(gear.rectTransform,Vector2.zero,Vector2.one,new Vector2(18,18),new Vector2(-18,-18));
            if(ReadOptionalPreference(() => PlayerPrefs.HasKey(SettingsPrefs+"Width"), false))
                Screen.SetResolution(ReadOptionalPreference(() => PlayerPrefs.GetInt(SettingsPrefs+"Width",1280),1280),
                    ReadOptionalPreference(() => PlayerPrefs.GetInt(SettingsPrefs+"Height",720),720),
                    ReadOptionalPreference(() => PlayerPrefs.GetInt(SettingsPrefs+"Mode",0),0)==0?FullScreenMode.Windowed:FullScreenMode.FullScreenWindow);
        }
        private void ToggleSettings()
        {
            if(_settingsWindow.activeSelf) { if(_displayPreview)RevertDisplaySettings(); _settingsWindow.SetActive(false); return; }
            OpenSettings();
        }
        private void OpenSettings()
        {
            if(!_displayPreview)
            {
                var current=new Vector2Int(Screen.width,Screen.height);
                if(!_displaySizes.Contains(current)) _displaySizes.Add(current);
                _pendingResolution=_displaySizes.IndexOf(current);
                _pendingMode=Screen.fullScreenMode==FullScreenMode.Windowed?0:1;
                _settingsNotice.text="";
            }
            SelectSettingsTab(_settingsTab);ShowWindow(_settingsWindow);
        }
        private void SelectSettingsTab(int tab)
        {
            _settingsTab=Mathf.Clamp(tab,0,2);
            for(int i=_settingsContents.childCount-1;i>=0;i--) { var child=_settingsContents.GetChild(i).gameObject;child.SetActive(false);Destroy(child); }
            string[] labels={"显示","声音与乐坊","存档与旅程"};
            for(int i=0;i<3;i++)
            {
                int target=i;
                var text=MusicButton(_settingsContents,"SettingsTab_"+i,labels[i],35+i*345,94,320,()=>SelectSettingsTab(target));
                ChooseButton(text,i==_settingsTab);
            }
            if(_settingsTab==0) RenderDisplaySettings();
            else if(_settingsTab==1) RenderSoundSettings();
            else RenderSaveSettings();
        }
        private void RenderDisplaySettings()
        {
            _currentDisplayValue=MusicText(_settingsContents,"CurrentDisplay","当前画面："+Screen.width+" × "+Screen.height+" · "+(Screen.fullScreenMode==FullScreenMode.Windowed?"窗口化":"无边框全屏"),23,35,179,1010,60);_currentDisplayValue.color=GoldDim;
            var size=_displaySizes[_pendingResolution];
            MusicText(_settingsContents,"ResolutionValue","分辨率     "+size.x+" × "+size.y,28,35,268,650,60);
            var previous=MusicButton(_settingsContents,"ResolutionPrevious","上一档",705,274,155,()=>CycleResolution(-1));
            var next=MusicButton(_settingsContents,"ResolutionNext","下一档",880,274,165,()=>CycleResolution(1));
            MusicText(_settingsContents,"WindowModeValue","窗口模式     "+(_pendingMode==0?"窗口化":"无边框全屏"),28,35,362,670,60);
            var mode=MusicButton(_settingsContents,"ToggleWindowMode","切换模式",800,366,245,()=> { if(_displayPreview) return; _pendingMode=1-_pendingMode;SelectSettingsTab(0); });
            previous.GetComponentInParent<Button>(true).interactable=!_displayPreview;
            next.GetComponentInParent<Button>(true).interactable=!_displayPreview;
            mode.GetComponentInParent<Button>(true).interactable=!_displayPreview;
            MusicText(_settingsContents,"DisplayHint","更改后先预览，15 秒内未确认则恢复原设置。",22,35,462,1010,60).color=GoldDim;
            if(_displayPreview)
            {
                MusicButton(_settingsContents,"KeepDisplay","保留设置",575,552,220,KeepDisplaySettings);
                MusicButton(_settingsContents,"RevertDisplay","恢复原设置",820,552,225,()=>RevertDisplaySettings());
            }
            else MusicButton(_settingsContents,"ApplyDisplay","应用显示设置",750,552,295,ApplyDisplayPreview);
        }
        private void CycleResolution(int direction)
        {
            if(_displayPreview) RevertDisplaySettings();
            _pendingResolution=(_pendingResolution+direction+_displaySizes.Count)%_displaySizes.Count;
            SelectSettingsTab(0);
        }
        private void ApplyDisplayPreview()
        {
            if(_displayPreview) return;
            _restoreWidth=Screen.width;_restoreHeight=Screen.height;_restoreMode=Screen.fullScreenMode;
            var size=_displaySizes[_pendingResolution];
            Screen.SetResolution(size.x,size.y,_pendingMode==0?FullScreenMode.Windowed:FullScreenMode.FullScreenWindow);
            _displayPreview=true;_displayDeadline=Time.unscaledTime+15;
            SelectSettingsTab(0);
        }
        private void KeepDisplaySettings()
        {
            if(!_displayPreview) return;
            _displayPreview=false;
            if(!AutomatedRun)
            {
                var size=_displaySizes[_pendingResolution];
                WriteOptionalPreferences(() => { PlayerPrefs.SetInt(SettingsPrefs+"Width",size.x);PlayerPrefs.SetInt(SettingsPrefs+"Height",size.y);PlayerPrefs.SetInt(SettingsPrefs+"Mode",_pendingMode);PlayerPrefs.Save(); });
            }
            _settingsNotice.text=_preferenceWarning ?? "显示设置已保存。";SelectSettingsTab(_settingsTab);
        }
        private void RevertDisplaySettings()
        {
            if(!_displayPreview) return;
            Screen.SetResolution(_restoreWidth,_restoreHeight,_restoreMode);
            _displayPreview=false;
            var old=new Vector2Int(_restoreWidth,_restoreHeight);
            if(!_displaySizes.Contains(old)) _displaySizes.Add(old);
            _pendingResolution=_displaySizes.IndexOf(old);_pendingMode=_restoreMode==FullScreenMode.Windowed?0:1;
            _settingsNotice.text="已恢复原显示设置。";SelectSettingsTab(_settingsTab);
        }
        private void UpdateSettingsInput()
        {
            if(_settingsWindow==null) return;
            if(_settingsWindow.activeSelf && _settingsTab==0 && _currentDisplayValue!=null)
                _currentDisplayValue.text="当前画面："+Screen.width+" × "+Screen.height+" · "+(Screen.fullScreenMode==FullScreenMode.Windowed?"窗口化":"无边框全屏");
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                PlaySfx("ui_click");
                HandlePanelEscape();
            }
            if(_displayPreview)
            {
                if(Time.unscaledTime>=_displayDeadline) RevertDisplaySettings();
                else _settingsNotice.text="新画面预览中 · "+Mathf.CeilToInt(_displayDeadline-Time.unscaledTime)+" 秒后自动恢复，满意请点击「保留设置」。";
            }
        }
        private void RenderSoundSettings()
        {
            _sfxValue=MusicText(_settingsContents,"SfxVolume","",28,35,200,650,60);
            MusicButton(_settingsContents,"SfxQuieter","音效 −",705,205,155,()=>ChangeSfxVolume(-.1f));
            MusicButton(_settingsContents,"SfxLouder","音效 ＋",880,205,165,()=>ChangeSfxVolume(.1f));
            MusicButton(_settingsContents,"TestClick","试听点击音效",35,294,300,()=>PlaySfx("ui_click"));
            _musicValue=MusicText(_settingsContents,"BgmVolume","",28,35,384,650,60);
            MusicButton(_settingsContents,"MusicQuieter","音乐 −",705,389,155,()=> { ChangeMusicVolume(-.1f);RefreshSettingsAudio(); });
            MusicButton(_settingsContents,"MusicLouder","音乐 ＋",880,389,165,()=> { ChangeMusicVolume(.1f);RefreshSettingsAudio(); });
            MusicButton(_settingsContents,"OpenMusicPlayer","打开乐坊 · 选择 BGM",35,485,440,OpenMusic);
            MusicText(_settingsContents,"SoundHint","选项与菜单共用清脆的轻叩声，音乐和音效分别调节。",22,35,562,1010,50).color=GoldDim;
            RefreshSettingsAudio();
        }
        private void RefreshSettingsAudio()
        {
            if(_sfxValue!=null) _sfxValue.text="点击与事件音效     "+Mathf.RoundToInt(_sfxVolume*100)+"%";
            if(_musicValue!=null) _musicValue.text="背景音乐     "+Mathf.RoundToInt(_bgm.volume*100)+"%";
        }
        private void ChangeSfxVolume(float delta)
        {
            _sfxVolume=Mathf.Clamp01(_sfxVolume+delta);RefreshSettingsAudio();
            WriteOptionalPreferences(() => { PlayerPrefs.SetFloat(SettingsPrefs+"SfxVolume",_sfxVolume);PlayerPrefs.Save(); });
            if(_preferenceWarning!=null && _settingsNotice!=null) _settingsNotice.text=_preferenceWarning;
            PlaySfx("ui_click");
        }
        private void RenderSaveSettings()
        {
            MusicText(_settingsContents,"ActiveSlot","当前档位："+(_hasActiveSlot?UseSlot.ToString():"尚未选择"),27,35,193,1010,65);
            var save=MusicButton(_settingsContents,"SaveCurrent","保存当前进度",35,294,470,()=> { OnSave();_settingsNotice.text=_resultText.text; });
            save.GetComponentInParent<Button>(true).interactable=_hasActiveSlot;
            MusicButton(_settingsContents,"LoadSlots","读取存档",575,294,470,()=>OpenSaveSlots(false));
            MusicButton(_settingsContents,"NewJourney","开始新旅程",35,398,470,()=>OpenSaveSlots(true));
            MusicText(_settingsContents,"SaveHint","三个档位独立保存。重新开始已有档位会再次提示确认。\n初印象每答一题自动保存；游玩过程中可在这里保存。",23,35,512,1010,95).color=GoldDim;
        }
        private void OpenQuitConfirmation()
        {
            foreach(var button in _quitWindow.GetComponentsInChildren<Button>(true))
                if(button.name=="SaveAndQuit") button.interactable=_hasActiveSlot;
            ShowWindow(_quitWindow);
        }
        private void ExitGame(bool saveFirst)
        {
            if(saveFirst)
            {
                if(!_hasActiveSlot) return;
                if(_combat!=null) { _settingsNotice.text="战斗尚未结算，请先离开战场；也可直接退出，恢复战前进度。";_quitWindow.SetActive(false);return; }
                var result=_saveSvc.SaveToSlot(UseSlot,_root.State,_root.Log,_slots);
                if(result.Status!=WenxinMirror.Core.ResultStatus.Succeeded) { _settingsNotice.text="保存失败："+result.Reason;_quitWindow.SetActive(false);return; }
            }
            if(AutomatedRun) { _quitRequestedForTest=true;return; }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
    }
}
