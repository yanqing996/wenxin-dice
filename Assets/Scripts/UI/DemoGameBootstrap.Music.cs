using System;
using UnityEngine;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        [Serializable] private sealed class MusicTrack
        {
            public string resource;
            public string title;
            public float duration;
        }
        [Serializable] private sealed class MusicCatalogue { public MusicTrack[] tracks; }
        private MusicTrack[] _musicTracks;
        private AudioClip[] _musicClips;
        private int _musicIndex;
        private AudioSource _battleBgm;
        private MusicTrack[] _battleTracks;
        private AudioClip[] _battleClips;
        private bool _battleMusicActive;
        private int _battleMusicIndex=-1;
        private bool _musicPaused;
        private bool _manualMusic;
        private bool _singleMusicLoop;
        private bool _testingMusic;
        private GameObject _musicWindow;
        private Text _musicNow, _musicClock, _musicVolume, _musicPauseLabel, _musicLoopLabel, _musicAutoLabel;
        private Text[] _musicTrackLabels;
        private const string MusicPrefs = "WenxinMirror.Music.";

        private void InitializeMusic(Transform canvas)
        {
            var json = Resources.Load<TextAsset>("Audio/music_playlist");
            _musicTracks = json == null ? new MusicTrack[0] : JsonUtility.FromJson<MusicCatalogue>(json.text).tracks;
            _musicClips = new AudioClip[_musicTracks.Length];
            for (int i = 0; i < _musicTracks.Length; i++)
                _musicClips[i] = Resources.Load<AudioClip>(_musicTracks[i].resource);
            _bgm = gameObject.AddComponent<AudioSource>();
            _bgm.playOnAwake = false;
            _bgm.spatialBlend = 0f;
            _bgm.volume = Mathf.Clamp01(ReadOptionalPreference(() => PlayerPrefs.GetFloat(MusicPrefs + "Volume", .35f), .35f));
            _singleMusicLoop = ReadOptionalPreference(() => PlayerPrefs.GetInt(MusicPrefs + "SingleLoop", 0), 0) != 0;
            _manualMusic = ReadOptionalPreference(() => PlayerPrefs.GetInt(MusicPrefs + "Manual", 0), 0) != 0;
            string chosen = ReadOptionalPreference(() => PlayerPrefs.GetString(MusicPrefs + "Track", ""), "");
            int index = Array.FindIndex(_musicTracks, t => t.resource == chosen);
            var battleJson=Resources.Load<TextAsset>("Audio/battle_playlist");
            _battleTracks=JsonUtility.FromJson<MusicCatalogue>(battleJson.text).tracks;
            _battleClips=new AudioClip[_battleTracks.Length];
            for(int i=0;i<_battleTracks.Length;i++)_battleClips[i]=Resources.Load<AudioClip>(_battleTracks[i].resource);
            _battleBgm=gameObject.AddComponent<AudioSource>();_battleBgm.playOnAwake=false;_battleBgm.spatialBlend=0f;_battleBgm.loop=true;_battleBgm.volume=_bgm.volume;
            BuildMusicWindow(canvas);
            _testingMusic = true;
            try { SelectMusic(_manualMusic && index >= 0 ? index : 0, false); }
            finally { _testingMusic = false; }
        }

        private void SelectMusic(int index, bool manual)
        {
            if (_musicTracks.Length == 0) return;
            index = (index % _musicTracks.Length + _musicTracks.Length) % _musicTracks.Length;
            if (_musicClips[index] == null) return;
            _musicIndex = index;
            if (manual) _manualMusic = true;
            _curBgmName = _musicTracks[index].resource;
            _bgm.clip = _musicClips[index];
            _bgm.loop = _singleMusicLoop;
            if (!_musicPaused && !_battleMusicActive) _bgm.Play();
            else _bgm.Stop();
            SaveMusicPreferences();
            RefreshMusicLabels();
        }

        private void BeginBattleMusic()
        {
            if(_battleMusicActive)return;
            _battleMusicIndex=(_battleMusicIndex+1)%_battleClips.Length;
            _battleMusicActive=true;_bgm.Pause();
            _battleBgm.clip=_battleClips[_battleMusicIndex];_battleBgm.volume=_bgm.volume;
            if(!_musicPaused)_battleBgm.Play();
            RefreshMusicLabels();
        }
        private void EndBattleMusic()
        {
            if(!_battleMusicActive)return;
            _battleBgm.Stop();_battleMusicActive=false;
            if(!_musicPaused){if(_bgm.time>0f)_bgm.UnPause();else _bgm.Play();}
            RefreshMusicLabels();
        }

        private void SwitchMusic(int direction) { SelectMusic(_musicIndex + direction, true); }
        private void ToggleMusicPause()
        {
            _musicPaused = !_musicPaused;
            var source=_battleMusicActive?_battleBgm:_bgm;
            if (_musicPaused) source.Pause();
            else if (source.time > 0f) source.UnPause();
            else source.Play();
            RefreshMusicLabels();
        }
        private void ChangeMusicVolume(float delta)
        {
            _bgm.volume = Mathf.Clamp01(_bgm.volume + delta);
            _battleBgm.volume=_bgm.volume;
            SaveMusicPreferences();
            RefreshMusicLabels();
        }
        private void ToggleMusicLoop()
        {
            _singleMusicLoop = !_singleMusicLoop;
            _bgm.loop = _singleMusicLoop;
            SaveMusicPreferences();
            RefreshMusicLabels();
        }
        private void ToggleMusicAutomatic()
        {
            _manualMusic = !_manualMusic;
            if (!_manualMusic && !_battleMusicActive) SelectMusic(0, false);
            SaveMusicPreferences();
            RefreshMusicLabels();
        }
        private void SaveMusicPreferences()
        {
            if (_testingMusic || AutomatedRun || _musicTracks.Length == 0) return;
            WriteOptionalPreferences(() => {
                PlayerPrefs.SetFloat(MusicPrefs + "Volume", _bgm.volume);
                PlayerPrefs.SetInt(MusicPrefs + "SingleLoop", _singleMusicLoop ? 1 : 0);
                PlayerPrefs.SetInt(MusicPrefs + "Manual", _manualMusic ? 1 : 0);
                PlayerPrefs.SetString(MusicPrefs + "Track", _musicTracks[_musicIndex].resource);
                PlayerPrefs.Save();
            });
        }
        private void OnApplicationQuit() { WriteOptionalPreferences(PlayerPrefs.Save); }
        private void Update()
        {
            UpdateSceneNotice();
            TryAutomaticStory();
            UpdateDialogueInput();
            UpdateSettingsInput();
            UpdateFunctionalInput();
            if (_bgm == null || _bgm.clip == null) return;
            if (_battleMusicActive){if(_musicWindow.activeSelf)_musicClock.text=MusicTime(_battleBgm.time)+" / "+MusicTime(_battleBgm.clip.length);return;}
            if (!_musicPaused && !_singleMusicLoop && !_bgm.isPlaying)
                SelectMusic(_musicIndex + 1, false);
            if (_musicWindow.activeSelf)
                _musicClock.text = MusicTime(_bgm.time) + " / " + MusicTime(_bgm.clip.length);
        }
        private static string MusicTime(float seconds)
        {
            int n = Mathf.FloorToInt(seconds);
            return (n / 60).ToString("00") + ":" + (n % 60).ToString("00");
        }
        private void RefreshMusicLabels()
        {
            if (_musicNow == null || _musicTracks.Length == 0) return;
            _musicNow.text = "正在聆听：" + (_battleMusicActive?_battleTracks[_battleMusicIndex].title:_musicTracks[_musicIndex].title);
            _musicVolume.text = "音量 " + Mathf.RoundToInt(_bgm.volume * 100) + "%";
            _musicPauseLabel.text = _musicPaused ? "继续播放" : "暂停";
            _musicLoopLabel.text = _singleMusicLoop ? "单曲循环" : "列表循环";
            _musicAutoLabel.text = _manualMusic ? "手动选曲" : "自动配乐";
            for (int i = 0; i < _musicTrackLabels.Length; i++)
            {
                _musicTrackLabels[i].text = (i == _musicIndex ? "● " : "") + _musicTracks[i].title + "   " + MusicTime(_musicClips[i] == null ? _musicTracks[i].duration : _musicClips[i].length);
                ChooseButton(_musicTrackLabels[i],i==_musicIndex);
            }
        }
        private void OpenMusic()
        {
            _musicWindow.SetActive(true);
            _musicWindow.transform.SetAsLastSibling();
            RefreshMusicLabels();
        }
        private Text MusicText(Transform parent, string name, string label, int size, float x, float y, float width, float height)
        {
            var t = MakeText((RectTransform)parent, name, size, TextAnchor.MiddleLeft);
            t.text = label; t.color = Ivory; t.raycastTarget = false;
            Stretch(t.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y-height), new Vector2(x+width, -y));
            return t;
        }
        private Text MusicButton(Transform parent, string name, string label, float x, float y, float width, Action action)
        {
            var go = MakeButton(parent, name, label, 23, action);
            Stretch(go.GetComponent<RectTransform>(), new Vector2(0,1), new Vector2(0,1), new Vector2(x,-y-48),new Vector2(x+width,-y));
            return go.GetComponentInChildren<Text>(true);
        }
        private void BuildMusicWindow(Transform canvas)
        {
            var shade = MakePanel(canvas, "MusicWindow", new Color(0,0,0,.8f));
            Stretch(shade, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _musicWindow = shade.gameObject;
            var panel = MakePanel(shade, "MusicPanel", PanelSide);
            Stretch(panel, new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(-450,-390),new Vector2(450,390));
            WindowDecoration(panel);
            MusicText(panel, "MusicTitle", "乐坊 · 云山清音", 32,30,15,650,55).color = Gold;
            MusicButton(panel, "MusicClose", "关闭", 750,20,120,()=>_musicWindow.SetActive(false));
            _musicNow = MusicText(panel,"MusicNow","",25,30,86,830,45);
            _musicClock = MusicText(panel,"MusicClock","",23,30,130,180,40);
            _musicVolume = MusicText(panel,"MusicVolume","",23,245,130,180,40);
            MusicText(panel,"MusicHint","战斗自动换曲，结束续播原曲；音量与暂停同时生效。",21,30,175,840,40).color=GoldDim;
            _musicTrackLabels = new Text[_musicTracks.Length];
            for (int i=0;i<_musicTracks.Length;i++)
            {
                int selected=i;
                _musicTrackLabels[i]=MusicButton(panel,"MusicTrack_"+i,"",30,225+i*59,840,()=>SelectMusic(selected,true));
            }
            MusicButton(panel,"MusicPrevious","上一首",30,600,155,()=>SwitchMusic(-1));
            _musicPauseLabel=MusicButton(panel,"MusicPause","暂停",200,600,155,ToggleMusicPause);
            MusicButton(panel,"MusicNext","下一首",370,600,155,()=>SwitchMusic(1));
            _musicLoopLabel=MusicButton(panel,"MusicLoop","列表循环",540,600,155,ToggleMusicLoop);
            _musicAutoLabel=MusicButton(panel,"MusicAutomatic","自动配乐",710,600,160,ToggleMusicAutomatic);
            MusicButton(panel,"MusicQuieter","音量 −",30,670,155,()=>ChangeMusicVolume(-.1f));
            MusicButton(panel,"MusicLouder","音量 ＋",200,670,155,()=>ChangeMusicVolume(.1f));
            MusicText(panel,"MusicFooter","播放器设置独立保存，不消耗行动点。",21,385,670,480,48).color=GoldDim;
            _musicWindow.SetActive(false);
        }

        private string _musicPlaybackFailure;
        private System.Collections.IEnumerator VerifyMusicPlayback()
        {
            int oldIndex = _musicIndex;
            bool oldManual = _manualMusic, oldPaused = _musicPaused, oldLoop = _singleMusicLoop;
            _testingMusic = true;
            _musicPlaybackFailure = null;
            try
            {
                _musicPaused = false;
                _singleMusicLoop = false;
                SelectMusic(0, true);
                yield return new WaitForSecondsRealtime(.3f);
                if (!_bgm.isPlaying) { _musicPlaybackFailure = "音源未开始播放"; yield break; }
                _bgm.time = _bgm.clip.length - .15f;
                yield return new WaitForSecondsRealtime(.8f);
                if (_musicIndex != 1 || !_bgm.isPlaying) { _musicPlaybackFailure = "歌曲结束未自动切换下一首"; yield break; }
                ToggleMusicPause();
                float pausedAt = _bgm.time;
                yield return new WaitForSecondsRealtime(.4f);
                if (_bgm.isPlaying || Mathf.Abs(_bgm.time - pausedAt) > .1f || _musicIndex != 1)
                { _musicPlaybackFailure = "暂停时音源或曲目仍在推进"; yield break; }
                ToggleMusicPause();
                yield return new WaitForSecondsRealtime(.3f);
                if (!_bgm.isPlaying || _bgm.time <= pausedAt) { _musicPlaybackFailure = "暂停后无法继续播放"; yield break; }
                ToggleMusicLoop();
                _bgm.time = _bgm.clip.length - .15f;
                yield return new WaitForSecondsRealtime(.8f);
                if (_musicIndex != 1 || !_bgm.isPlaying || _bgm.time > 2f)
                { _musicPlaybackFailure = "单曲循环未从开头继续播放"; yield break; }
                _singleMusicLoop=false;SelectMusic(2,true);_bgm.time=10f;
                BeginBattleMusic();int battleIndex=_battleMusicIndex;
                yield return new WaitForSecondsRealtime(.5f);
                if(!_battleBgm.isPlaying || _battleBgm.time<=0f || _bgm.isPlaying || _musicIndex!=2 || Mathf.Abs(_bgm.time-10f)>.2f){_musicPlaybackFailure="战斗切换未播放或原曲未暂停";yield break;}
                _battleBgm.time=_battleBgm.clip.length-.15f;
                yield return new WaitForSecondsRealtime(.8f);
                if(!_battleBgm.isPlaying || _battleBgm.time>2f || _battleMusicIndex!=battleIndex){_musicPlaybackFailure="战斗曲未保持循环";yield break;}
                EndBattleMusic();yield return new WaitForSecondsRealtime(.4f);
                if(_battleBgm.isPlaying || !_bgm.isPlaying || _musicIndex!=2 || _bgm.time<=10f){_musicPlaybackFailure="战后原曲未续播";yield break;}
                ToggleMusicPause();BeginBattleMusic();yield return new WaitForSecondsRealtime(.2f);
                if(_battleBgm.isPlaying){_musicPlaybackFailure="战斗打破用户暂停设置";yield break;}
                EndBattleMusic();if(_bgm.isPlaying){_musicPlaybackFailure="战后打破暂停设置";yield break;}
                ToggleMusicPause();
                Debug.Log("[音乐验收] PASS：实际播放/曲尾切歌/暂停/单曲循环/战斗配乐循环/战后原曲续播/手动选曲与暂停恢复");
            }
            finally
            {
                EndBattleMusic();
                _musicPaused = oldPaused; _manualMusic = oldManual; _singleMusicLoop = oldLoop;
                SelectMusic(oldIndex, false); _testingMusic = false;
            }
        }
        public string RunMusicAcceptance()
        {
            int oldIndex=_musicIndex; bool oldPaused=_musicPaused, oldManual=_manualMusic, oldLoop=_singleMusicLoop;
            float oldVolume=_bgm.volume; bool oldWindow=_musicWindow.activeSelf;
            _testingMusic=true;
            try
            {
                if(_battleClips.Length!=2)return "战斗音乐目录应包含2首完整版";
                foreach(var clip in _battleClips)if(clip==null || clip.length<100 || clip.samples<=0)return "战斗音乐导入不完整";
                if (_musicClips.Length!=6) return "音乐目录应包含6首";
                foreach (var clip in _musicClips)
                    if (clip==null || clip.length<59 || clip.samples<=0) return "音乐导入不完整";
                _musicPaused=false;
                _musicWindow.SetActive(true);
                _musicWindow.transform.Find("MusicPanel/MusicTrack_2").GetComponent<Button>().onClick.Invoke();
                if (_musicIndex!=2 || !_manualMusic) return "选曲按钮未生效";
                PlayBgm("bgm_battle");
                if (_musicIndex!=2 || !_battleMusicActive) return "战斗配乐未覆盖或丢失手动原曲";
                PlayBgm("bgm_sect");
                ToggleMusicPause(); SwitchMusic(1);
                if (!_musicPaused || _musicIndex!=3) return "暂停时切歌状态错误";
                ToggleMusicPause(); SwitchMusic(-1);
                if (_musicPaused || _musicIndex!=2) return "继续/上一首错误";
                SelectMusic(5,true); SwitchMusic(1);
                if (_musicIndex!=0) return "列表末尾无法回到第一首";
                ChangeMusicVolume(-2f); if (_bgm.volume!=0) return "音量下界错误";
                ChangeMusicVolume(2f); if (_bgm.volume!=1) return "音量上界错误";
                ToggleMusicLoop(); if (_bgm.loop!=_singleMusicLoop) return "循环模式未接线";
                ToggleMusicAutomatic(); PlayBgm("bgm_battle");
                if (!_battleMusicActive || !_battleBgm.isPlaying) return "自动战斗配乐未接线";
                PlayBgm("bgm_sect"); if (_musicIndex!=0 || _battleMusicActive) return "原曲未恢复";
                return null;
            }
            finally
            {
                EndBattleMusic();
                _musicPaused=oldPaused; _manualMusic=oldManual; _singleMusicLoop=oldLoop; _bgm.volume=oldVolume;_battleBgm.volume=oldVolume;
                SelectMusic(oldIndex,false); _musicWindow.SetActive(oldWindow); _testingMusic=false;
            }
        }
    }
}
