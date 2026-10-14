using System;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Core;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _displayedPageKey, _blockedFeedbackEventId;
        private GameObject _settlementWindow;
        private Text _settlementTitle, _settlementChoice, _settlementBody, _settlementFeedback, _settlementContinue;

        private void ResetResultForPage()
        {
            var st = _root.State;
            string key = _mode.ToString();
            if (_mode == UiMode.Mainline)
                key += ":" + st.Phase + ":" + st.Step + ":" + (st.Player.Breakthrough != null) + ":" + st.Player.AcceptAns;
            else if (_mode == UiMode.NpcList || _mode == UiMode.NpcEvent)
                key += ":" + _curNpcId + ":" + (_mode == UiMode.NpcEvent ? _curNpcEv?.Id : "");
            else if (_mode == UiMode.RandomEvent) key += ":" + _curRandomEv?.Id;
            else if (_mode == UiMode.SceneQuiz) key += ":" + _curSceneEv?.Id;
            else if (_mode == UiMode.Free || _mode == UiMode.Map)
                key += ":" + st.Player.Location + ":" + st.World.Time.Year + ":" + st.World.Time.Month + ":" + st.World.Time.Day;
            if (_mode == UiMode.Expedition) key += ":" + WenxinMirror.Systems.ExpeditionService.Stage(st);
            if (key == _displayedPageKey) return;
            _displayedPageKey = key;
            _resultText.text = "";
            _reactionLine.text = "";
        }

        private void EnsureSettlementWindow()
        {
            if (_settlementWindow != null) return;
            var panel = Window(_introPage.transform.parent, "SettlementWindow", 1040, 640, out _settlementWindow);
            WindowHeading(panel, "行动结算", 1040, _settlementWindow);
            _settlementTitle = MusicText(panel, "ResolvedEvent", "", 31, 35, 104, 970, 74);
            _settlementTitle.color = Gold;
            _settlementChoice = MusicText(panel, "ResolvedChoice", "", 24, 35, 194, 970, 65);
            _settlementBody = MusicText(panel, "ResolvedDice", "", 27, 35, 284, 970, 154);
            _settlementBody.color = DiceGold;
            var diceFrame=MakePanel(panel,"SettlementDicePanel",Paper);diceFrame.SetAsFirstSibling();
            Stretch(diceFrame,new Vector2(0,1),new Vector2(1,1),new Vector2(26,-438),new Vector2(-26,-276));diceFrame.GetComponent<Image>().raycastTarget=false;
            ScrollText(_settlementBody,panel,"SettlementDiceViewport",35,284,970,144);
            _settlementFeedback = MusicText(panel, "ResolvedFeedback", "", 24, 35, 454, 970, 95);
            ScrollText(_settlementFeedback,panel,"SettlementFeedbackViewport",35,448,970,95);
            _settlementContinue = MusicButton(panel, "ContinueStory", "返回场景", 790, 560, 215, ContinueSettlement);
        }

        private void ShowMainlineSettlement(string title, string choice)
        {
            var st = _root.State;
            if (string.IsNullOrEmpty(st.DiceResult) && st.Feedback == null) return;
            EnsureSettlementWindow();
            _settlementTitle.text = title;
            _settlementChoice.text = "你的选择：" + choice;
            _settlementBody.text = string.IsNullOrEmpty(st.DiceResult) ? "此事已定。" : "【骰】" + st.DiceResult;
            _settlementFeedback.text = st.Feedback == null ? "" : "【" + st.Feedback.Type + "】" + st.Feedback.Text;
            _settlementFeedback.text += "\n"+CurrentQuestHint();
            _settlementFeedback.color = st.Feedback?.Type == "心魔" ? WhisperRed : MirrorJade;
            ShowWindow(_settlementWindow);
            if (!string.IsNullOrEmpty(st.DiceResult))
            {
                _root.Log.Add("【行动结算】" + title + " · " + choice + " · " + st.DiceResult.Replace("<b>", "").Replace("</b>", ""));
                RefreshLog();
            }
        }

        private void ContinueSettlement()
        {
            _settlementWindow.SetActive(false);
            _displayedPageKey=null;_sceneNotice=null;_mode=UiMode.Free;RefreshAll(null);
        }

        private void PrepareRescue(long seed)
        {
            StartNewGame(); CompleteQuestionnaireForTest();
            var sequence = _eventSys.ActiveSeq(_root.State, _content);
            int step = -1;
            for (int i = 0; i < sequence.Count; i++) if (sequence[i].Id == "e3_duanjianya") { step = i; break; }
            if (step < 0) throw new InvalidOperationException("缺少断剑崖事件");
            _root.State.Step = step;
            _mode = UiMode.Mainline; RefreshAll(null);
            _root.Rng = new LcgRng(seed);
            OnChooseMainline("e3_duanjianya", "e3_a");
        }

        private void PrepareRescuePreview(bool showResult)
        {
            var rng = _root.Rng;
            try
            {
                PrepareRescue(0);
                if (!showResult) ContinueSettlement();
            }
            finally { _root.Rng = rng; }
        }

        public string RunOutcomeContextAcceptance()
        {
            var oldRng = _root.Rng; var oldStore = _slots;
            int oldSlot = UseSlot; bool oldActive = _hasActiveSlot;
            _slots = new WenxinMirror.Save.InMemorySlotStore(); UseSlot = 3; _hasActiveSlot = true;
            try
            {
                foreach (long seed in new long[] { 0, 12345 })
                {
                    PrepareRescue(seed);
                    string expected = seed == 0 ? "失败" : "成功";
                    if (_settlementWindow == null || !_settlementWindow.activeSelf
                        || !_settlementTitle.text.Contains("断剑崖")
                        || !_settlementChoice.text.Contains("冲下去救人")
                        || !_settlementBody.text.Contains(expected)) return "救人" + expected + "未显示在所属行动结算中";
                    string result = _root.State.DiceResult;
                    string location=_root.State.Player.Location;
                    _settlementContinue.GetComponentInParent<Button>().onClick.Invoke();
                    if (_mode!=UiMode.Free || _settlementWindow.activeSelf || _root.State.Player.Location!=location || !_playerSvc.CurrentEvent(_root.State,_content).Title.Contains("执法堂")) return "结算返回未保留下一剧情进度或擅自移动地点";
                    if (!string.IsNullOrEmpty(_diceLine.text) || !string.IsNullOrEmpty(_feedbackLine.text)
                        || !string.IsNullOrEmpty(_resultText.text)) return "执法堂仍显示上一行动的判定或提示";
                    RefreshAll(null);
                    if (!string.IsNullOrEmpty(_diceLine.text)) return "重复刷新后旧判定再次出现";
                    _root.State.Feedback = new WenxinMirror.State.FeedbackNote { Type = "旁白", Text = "上一选择的旁白" };
                    OnSave(); LoadSlot(3);
                    _mode = UiMode.Mainline; RefreshAll(null);
                    if (_root.State.DiceResult != result || !_eventTitle.text.Contains("执法堂")) return "读档破坏了原有进度或判定记录";
                    if (!string.IsNullOrEmpty(_diceLine.text) || !string.IsNullOrEmpty(_feedbackLine.text)) return "旧存档的判定或旁白串入新对话";
                    SetResult("NPC 反应：上一互动");
                    VisitNpcForTest("sun7"); OnPickNpcEvent("ne_sun7_xujiu");
                    if (!string.IsNullOrEmpty(_diceLine.text) || !string.IsNullOrEmpty(_feedbackLine.text)
                        || !string.IsNullOrEmpty(_resultText.text)) return "旧结算串入 NPC 对话";
                }
                Debug.Log("[剧情结算验收] PASS：救人成功/失败结算归属、返回场景不传送、保留执法堂进度、重复刷新、旧存档、NPC 对话");
                return null;
            }
            catch (Exception e) { return "剧情结算验收异常：" + e; }
            finally
            {
                _root.Rng = oldRng; _slots = oldStore; UseSlot = oldSlot; _hasActiveSlot = oldActive;
                StartNewGame();
            }
        }
    }
}
