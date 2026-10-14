using UnityEngine;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private const string TitleArt = "bg_waimen";
        private GameObject _titlePage;

        private void BuildTitleScreen(Transform canvas)
        {
            var page=MakePanel(canvas,"TitlePage",Color.clear);
            Stretch(page,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _titlePage=page.gameObject;
            var art=MakeImage(page,"TitleArt",Color.white);
            art.sprite=ArtSprite(TitleArt)??ArtSprite("bg_waimen");
            Stretch(art.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var composition=new GameObject("TitleComposition",typeof(RectTransform));
            composition.transform.SetParent(page,false);
            var reading=(RectTransform)composition.transform;
            Stretch(reading,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-250,-286),new Vector2(250,286));
            var scrim=MakePanel(reading,"TitleReadingPaper",Paper);
            Stretch(scrim,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            scrim.GetComponent<GuofengPanelSkin>().SetOpacity(.34f);
            var title=MakeText(reading,"TitleName",86,TextAnchor.MiddleCenter);
            title.text="问 心 骰";title.color=ThemeInk;
            LayText(title.rectTransform,30,120,12,-12);
            TitleButton(reading,"TitleNew","新游戏",84,()=>OpenSaveSlots(true));
            TitleButton(reading,"TitleLoad","载入存档",-2,()=>OpenSaveSlots(false));
            TitleButton(reading,"TitleSettings","设置",-88,OpenSettings);
            TitleButton(reading,"TitleQuit","退出游戏",-174,OpenQuitConfirmation);
            _titlePage.SetActive(false);
        }
        private void TitleButton(Transform page,string name,string label,float y,System.Action action)
        {
            var go=MakeButton(page,name,label,30,action);
            Stretch(go.GetComponent<RectTransform>(),new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-178,y-32),new Vector2(178,y+32));
            go.GetComponent<PaperButtonSkin>().SetOpacity(name=="TitleNew"?.96f:.84f);
        }
        private void ShowTitle()
        {
            if(_titlePage==null)return;
            _titlePage.SetActive(true);_titlePage.transform.SetAsLastSibling();
        }
        private void HideTitle()
        {
            if(_titlePage!=null)_titlePage.SetActive(false);
        }
    }
}
