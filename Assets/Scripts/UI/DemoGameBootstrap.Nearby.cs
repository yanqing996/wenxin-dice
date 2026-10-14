using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Data;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private bool NearbyVisible
        {
            get{foreach(var scroll in _dailySurface.Options.GetComponentsInChildren<ScrollRect>())if(scroll.name=="NearbyViewport")return true;return false;}
        }
        private List<SceneContact> NearbyContacts(ScenePlace place,GameState state)
        {
            return _scenePresence.At(place.Id,state,_playerSvc.CurrentEvent(state,_content),StoryGateOpen(state),ActionSceneService.Visible(state,_actionScenes));
        }
        private string SceneLocation(SceneContact person)=>_scenePresence.Location(_root.State,person,_playerSvc.CurrentEvent(_root.State,_content),StoryGateOpen(_root.State),ActionSceneService.Visible(_root.State,_actionScenes));
        private string SceneNpcLocation(string npc)=>SceneLocation(_scenePresence.Person(npc));
        private void RenderNearbyContacts(RectTransform host,ScenePlace place,GameState state)
        {
            var toggle=MakeButton(host,"NearbyToggle",(_nearbyCollapsed?"＋":"－")+" 附近人物",22,()=>{_nearbyCollapsed=!_nearbyCollapsed;RefreshAll(null);});
            Stretch(toggle.GetComponent<RectTransform>(),new Vector2(0,1),new Vector2(0,1),new Vector2(28,-240),new Vector2(308,-196));
            toggle.GetComponent<PaperButtonSkin>().Configure(toggle.GetComponent<Image>(),toggle.GetComponentInChildren<Text>(),toggle.GetComponent<Button>(),true,false,true);
            var viewport=MakePanel(host,"NearbyViewport",Color.clear);
            Stretch(viewport,new Vector2(0,1),new Vector2(0,1),new Vector2(28,-686),new Vector2(308,-248));
            viewport.gameObject.AddComponent<RectMask2D>();viewport.gameObject.SetActive(!_nearbyCollapsed);
            var people=NearbyContacts(place,state);
            var content=MakePanel(viewport,"NearbyContacts",Color.clear);content.GetComponent<Image>().raycastTarget=false;
            content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(0,people.Count*78);content.anchoredPosition=Vector2.zero;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=35;
            var track=MakePanel(viewport,"NearbyScrollTrack",new Color(.2f,.34f,.31f,.4f));
            Stretch(track,Vector2.right,Vector2.one,new Vector2(-5,4),new Vector2(0,-4));
            var thumb=MakeImage(track,"Thumb",Gold);Stretch(thumb.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.handleRect=thumb.rectTransform;bar.targetGraphic=thumb;bar.direction=Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            for(int i=0;i<people.Count;i++)
            {
                var person=people[i];
                var button=MakeButton(content,"SceneNpc_"+person.Id,person.Name+"\n<size=17>"+person.Role+(SceneLocation(person)!=_scenePresence.Home(person)?" · 赴约":"")+"</size>",22,()=>OpenSceneContact(person));
                Stretch(button.GetComponent<RectTransform>(),new Vector2(0,1),Vector2.one,new Vector2(0,-i*78-72),new Vector2(0,-i*78));
                var label=button.GetComponentInChildren<Text>();label.alignment=TextAnchor.MiddleLeft;
                Stretch(label.rectTransform,Vector2.zero,Vector2.one,new Vector2(82,6),new Vector2(-8,-6));
                var skin=button.GetComponent<PaperButtonSkin>();skin.Configure(button.GetComponent<Image>(),label,button.GetComponent<Button>(),true,false,true);skin.SetOpacity(.94f);
                var avatar=MakeImage(button.transform,"ContactAvatar",new Color(.17f,.30f,.29f));avatar.sprite=QuietInkSprites.Disc;avatar.gameObject.AddComponent<Mask>().showMaskGraphic=true;
                Stretch(avatar.rectTransform,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(10,-28),new Vector2(66,28));
                var face=MakeImage(avatar.transform,"Portrait",Color.white);face.preserveAspect=true;face.raycastTarget=false;
                var original=ArtSprite(person.Portrait);var texture=original.texture;
                bool full=person.Portrait.StartsWith("av_scene_")||person.Id=="elder";
                string headKey="head:"+person.Portrait;
                if(!_scenePortraits.TryGetValue(headKey,out var head))
                {
                    head=Sprite.Create(texture,full?new Rect(texture.width*.29f,texture.height*.70f,texture.width*.42f,texture.height*.30f):new Rect(texture.width*.18f,texture.height*.45f,texture.width*.64f,texture.height*.55f),new Vector2(.5f,.5f));
                    _scenePortraits.Add(headKey,head);
                }
                face.sprite=head;
                Stretch(face.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            }
        }
        private void ShowSceneGreeting()
        {
            _sceneContactWindow.SetActive(false);_mode=UiMode.Free;
            ShowNpcDialogueReply("scene:"+_sceneContact.Id,"道友，近来可好？",_sceneContact.Intro);
        }
        private void FinishSceneConversation()
        {
            string partner=_dialoguePartner;ResetDialogue();_mode=UiMode.Free;RefreshAll(null);
            if(_sceneContact!=null&&(partner==_sceneContact.Npc||partner=="scene:"+_sceneContact.Id))OpenSceneContact(_sceneContact);
        }
    }
}
