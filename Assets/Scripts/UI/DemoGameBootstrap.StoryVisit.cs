using System;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Core;
using WenxinMirror.Events;
using WenxinMirror.State;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private void VisitNpcForTest(string id)
        {
            _root.State.Player.Location=SceneNpcLocation(id);OnClickNpc(id);
        }
        private void ClickVisibleStoryButton(string label)
        {
            if(SceneContactActive)foreach(var button in _sceneContactChoices.GetComponentsInChildren<Button>())
                if(button.GetComponentInChildren<Text>().text==label){button.onClick.Invoke();return;}
            foreach (var button in _optionHost.GetComponentsInChildren<Button>())
            {
                var text = button.GetComponentInChildren<Text>();
                if (button.name == "Opt_"+label || (text != null && text.text == label)) { button.onClick.Invoke(); return; }
            }
            throw new InvalidOperationException("没有找到可见按钮：" + label);
        }

        private void ShowStoryForPreview(string id)
        {
            var sequence = _eventSys.ActiveSeq(_root.State, _content);
            for (int i = 0; i < sequence.Count; i++)
                if (sequence[i].Id == id)
                {
                    _root.State.Step = i; _mode = UiMode.Mainline; RefreshAll(null); return;
                }
            throw new InvalidOperationException("没有找到剧情：" + id);
        }

        private void PrepareStoryVisitPreview(string page)
        {
            StartNewGame(); CompleteQuestionnaireForTest();
            if (page == "zhujidan" || page == "cuigucao")
            {
                _root.State.Player.Flags["helped_sun7"] = new FlagValue(true);
                _root.State.Player.Flags["refused"] = new FlagValue(true);
                ShowStoryForPreview(page == "zhujidan" ? "e5_zhujidan" : "e2_cuigucao");
                return;
            }
            _root.State.Player.Location=SceneNpcLocation("sun7");_mode = UiMode.Free; RefreshAll(null);
            ClickBottomNavigation("同门");
            if (page == "npc-visit-detail")
                _dailySurface.Options.Find("NearbyViewport/NearbyContacts/SceneNpc_field_herbs").GetComponent<Button>().onClick.Invoke();
        }

        public string RunStoryAndVisitAcceptance()
        {
            var oldStore = _slots; int oldSlot = UseSlot; bool oldActive = _hasActiveSlot;
            _slots = new InMemorySlotStore(); UseSlot = 3; _hasActiveSlot = true;
            try
            {
                StartNewGame(); CompleteQuestionnaireForTest();
                var st = _root.State;
                var sequence = _eventSys.ActiveSeq(st, _content);
                for (int i = 0; i < sequence.Count; i++)
                {
                    var ev = sequence[i];
                    if (!EventTextResolver.Supports(ev.TextProviderId)) return "动态正文未注册：" + ev.Id;
                    st.Step = i; _mode = UiMode.Mainline; RefreshAll(null);
                    Canvas.ForceUpdateCanvases();
                    if (string.IsNullOrWhiteSpace(_eventText.text) || !_eventText.gameObject.activeInHierarchy)
                        return "主线正文空白或隐藏：" + ev.Id;
                    if (_eventText.preferredHeight > _eventText.rectTransform.rect.height + 1)
                        return "主线正文超过正文区域：" + ev.Id;
                    if (string.IsNullOrEmpty(ev.TextProviderId) && _eventText.text != ev.Text)
                        return "静态剧情正文被改变：" + ev.Id;
                    string optionsError = CheckOptionsVisible();
                    if (optionsError != null) return ev.Id + "：" + optionsError;
                }
                // Dynamic story text must follow the player's previous choices, including false flags.
                for (int mask = 0; mask < 16; mask++)
                {
                    st.Player.Flags["helped_sun7"] = new FlagValue((mask & 1) != 0);
                    st.Player.Flags["refused"] = new FlagValue((mask & 2) != 0);
                    st.Player.Flags["silent"] = new FlagValue((mask & 4) != 0);
                    st.Player.Flags["twoface"] = new FlagValue((mask & 8) != 0);
                    ShowStoryForPreview("e2_cuigucao");
                    if (_eventText.text.Contains("旧相识") != ((mask & 1) != 0)) return "淬骨草未随助人经历变化";
                    ShowStoryForPreview("e5_zhujidan");
                    bool helped = (mask & 1) != 0, roomSecrets = (mask & 14) != 0;
                    if (!_eventText.text.Contains("蒙面人") || !_eventText.text.Contains("没人会知道")
                        || _eventText.text.Contains("孙七的病历") != helped
                        || _eventText.text.Contains("你同屋贩药的细节") != roomSecrets
                        || _eventText.text.Contains("你这一路知道的所有秘密") != (!helped && !roomSecrets))
                        return "筑基丹动态正文与之前的选择不匹配";
                }
                string savedBody = _eventText.text;
                OnSave(); StartNewGame(); LoadSlot(3);
                _mode = UiMode.Mainline; RefreshAll(null);
                if (_eventText.text != savedBody) return "读档后动态正文未恢复";

                PrepareStoryVisitPreview("visit-npc");
                if (_nearbyCollapsed || _mode != UiMode.Free || string.IsNullOrWhiteSpace(_eventText.text))
                    return "日常拜访 NPC 未打开人物选择";
                _dailySurface.Options.Find("NearbyViewport/NearbyContacts/SceneNpc_field_herbs").GetComponent<Button>().onClick.Invoke();
                if (!SceneContactActive || _sceneContact.Npc!="sun7")
                    return "从日常拜访选择人物后未进入人物页面";
                SceneContactButton("SceneTalk").onClick.Invoke();
                var npcEvents = _npcEventSvc.AvailableEvents(_root.State, "sun7", _content);
                if (npcEvents.Count == 0) return "拜访后没有人物互动";
                ClickVisibleStoryButton(npcEvents[0].Title);
                if (_mode != UiMode.NpcEvent || string.IsNullOrWhiteSpace(_eventText.text)) return "拜访后的互动正文空白";
                foreach (string invalidId in new string[] { null, "removed_npc" })
                {
                    _curNpcId = invalidId; _mode = UiMode.NpcList; RefreshEventArea();
                    if (!NearbyVisible || _mode != UiMode.Free || string.IsNullOrWhiteSpace(_eventText.text))
                        return "未选择或无效人物时仍出现空白页";
                    _peersWindow.SetActive(false);
                }
                Debug.Log("[正文与拜访验收] PASS：13 段剧情正文、16 组动态分支、读档恢复、外门同门→选人→互动、无效人物回退");
                return null;
            }
            catch (Exception e) { return "正文与拜访验收异常：" + e; }
            finally
            {
                _slots = oldStore; UseSlot = oldSlot; _hasActiveSlot = oldActive; StartNewGame();
            }
        }
    }
}
