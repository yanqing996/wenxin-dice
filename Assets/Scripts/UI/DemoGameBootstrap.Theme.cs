using UnityEngine;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private Font _bodyFont;
        private static readonly Color ThemeInk=new Color(.16f,.21f,.19f);
        private static readonly Color ThemeMuted=new Color(.34f,.39f,.34f);
        private static readonly Color ThemeJade=new Color(.15f,.36f,.32f);
        private static readonly Color ThemeRed=new Color(.62f,.22f,.17f);

        private static bool FramedPanel(string name)
        {
            return name.EndsWith("WindowPanel") || name=="MusicPanel" || name=="ImpressionCard" ||
                name=="CenterPanel" || name=="HeroStatusCard" || name=="WorldStatusCard" ||
                name=="FacePreview" || name=="BattleLog" || name.StartsWith("PeerCard_") ||
                name=="EnemyRoster" || name=="TitleScrim" || name=="TaskDetailViewport" ||
                name=="TitleReadingPaper" || name=="BagListPanel" || name=="BagDetailPanel" || name=="MapDetailPanel" || name=="CharacterProfilePanel" ||
                name=="CharacterDetailPanel" || name.StartsWith("SlotCard_") || name=="SettlementDicePanel";
        }
        private static bool DarkPanel(string name)
        {
            return name=="FacePreview" || name=="NpcPortraitFrame" || name=="BattleLog" ||
                name=="EnemyRoster" || name=="TitleScrim";
        }
        private void WindowDecoration(RectTransform panel)
        {
            var line=MakeImage(panel,"WindowTitleRule",new Color(.55f,.44f,.27f,.65f));line.raycastTarget=false;
            Stretch(line.rectTransform,new Vector2(0,1),new Vector2(1,1),new Vector2(26,-82),new Vector2(-26,-80));
            var foot=MakeImage(panel,"WindowFooterRule",new Color(.55f,.44f,.27f,.30f));foot.raycastTarget=false;
            Stretch(foot.rectTransform,Vector2.zero,new Vector2(1,0),new Vector2(26,18),new Vector2(-26,19));
        }
        private static void ChooseButton(Text label,bool selected)
        {
            label.GetComponentInParent<PaperButtonSkin>(true).SetChosen(selected);
        }
        private void MapPath(RectTransform parent,Vector2 start,Vector2 end)
        {
            var line=MakeImage(parent,"MapPath",new Color(.29f,.33f,.26f,.62f));line.raycastTarget=false;
            var rt=line.rectTransform;rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(.5f,.5f);
            rt.anchoredPosition=new Vector2((start.x+end.x)/2,-(start.y+end.y)/2);
            rt.sizeDelta=new Vector2(Vector2.Distance(start,end),2);
            rt.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(start.y-end.y,end.x-start.x)*Mathf.Rad2Deg);
        }
        private RectTransform ScrollText(Text text,RectTransform parent,string name,float x,float top,float width,float height)
        {
            var view=MakePanel(parent,name,Color.clear);view.GetComponent<Image>().raycastTarget=true;
            Stretch(view,new Vector2(0,1),new Vector2(0,1),new Vector2(x,-top-height),new Vector2(x+width,-top));
            view.gameObject.AddComponent<RectMask2D>();
            var scroll=view.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=view;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=35;
            text.rectTransform.SetParent(view,false);text.raycastTarget=false;
            var rt=text.rectTransform;rt.anchorMin=new Vector2(0,1);rt.anchorMax=new Vector2(1,1);rt.pivot=new Vector2(.5f,1);
            rt.offsetMin=new Vector2(12,-height);rt.offsetMax=new Vector2(-12,-10);
            scroll.content=rt;
            var fit=view.gameObject.AddComponent<GuofengScrollText>();fit.Content=text;
            // Explicit thumb makes long content discoverable, including keyboard/drag access.
            var track=MakePanel(view,"ScrollTrack",new Color(.46f,.43f,.34f,.18f));
            Stretch(track,new Vector2(1,0),Vector2.one,new Vector2(-5,6),new Vector2(0,-6));
            var thumb=MakeImage(track,"Thumb",new Color(.48f,.42f,.28f,.8f));
            Stretch(thumb.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.handleRect=thumb.rectTransform;bar.targetGraphic=thumb;bar.direction=Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            return view;
        }
        private static void ThemePanelText(GameObject root)
        {
            if(root==null || !root.activeInHierarchy)return;
            foreach(var text in root.GetComponentsInChildren<Text>())
            {
                if(text.name=="Label" && text.GetComponentInParent<Button>()!=null)continue;
                var panel=text.GetComponentInParent<GuofengPanelSkin>();
                if(panel==null || panel.Dark)continue;
                string name=text.name;
                bool red=text.color.r>text.color.g*1.7f && text.color.r>text.color.b*1.7f;
                if(red)text.color=ThemeRed;
                else if(name.Contains("Hint")||name.Contains("Note")||name.Contains("Notice")||name=="Desc"||name.Contains("Footer")||name.Contains("Caption")||name=="Placeholder")text.color=ThemeMuted;
                else if(name.Contains("Heading")||name.Contains("Title")||name=="Points"||name=="ResolvedDice")text.color=ThemeJade;
                else text.color=ThemeInk;
            }
        }
        private void ThemeVisibleWindows()
        {
            if(_dailySurface!=null)ThemePanelText(_dailySurface.Panel.gameObject);
            if(_mainPage!=null)ThemePanelText(_mainPage[0]);
            foreach(var root in new[]{_functionalWindow,_tasksWindow,_attributesWindow,_journalWindow,_peersWindow,_sceneContactWindow,
                _saveWindow,_settingsWindow,_quitWindow,_settlementWindow,_creationWindow,_faceWindow,_musicWindow,_introPage})ThemePanelText(root);
        }
    }
}
