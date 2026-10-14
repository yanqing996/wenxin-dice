using UnityEngine;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private void NpcAppearance(Transform parent,string npc,bool avatar)
        {
            // 2026-10-12：NPC 统一使用专属整图立绘（av_<npcId>），不再运行时拼合 DIY 部件。
            // 总是新建子层显示，不占用 parent 自身 Image（NPC 圆形窗的父层是 Mask 遮罩图形）。
            var root=new GameObject("NpcPortrait_"+npc,typeof(RectTransform),typeof(RectMask2D));
            root.transform.SetParent(parent,false);
            Stretch((RectTransform)root.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var image=MakeImage(root.transform,"NpcPortraitImage",Color.white);
            image.sprite=ArtSprite("av_"+npc+"_dialogue")??ArtSprite("av_"+npc);
            image.enabled=true;
            image.preserveAspect=true;
            Stretch(image.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
        }
    }
}
