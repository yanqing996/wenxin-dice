using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    [Serializable] public sealed class PortraitQuad
    { public float x,y,w,h,u,v,uw,vh; }
    [Serializable] public sealed class PortraitPart
    { public string id,texture,neckOverlayTexture,templateAlpha,neckOverlayAlpha; public PortraitQuad[] quads; public PortraitHairAdjustment adjustment; }
    [Serializable] public sealed class PortraitHairAdjustment { public float sideStart,sideEnd,rootStart,rootEnd,tipStart,tipEnd,offsetX,shortenStart,shortenEnd,shortenY; }
    [Serializable] public sealed class PortraitLibrary
    { public float width,height; public PortraitPart[] parts; }
    [Serializable] public sealed class NpcPortraitPreset
    { public string npc; public int face,eyes,brows,mouth,hair,body; }
    [Serializable] public sealed class NpcPortraitPresets
    { public NpcPortraitPreset[] presets; }
    // 主角外观配置：与 NPC 预设同构，但由玩家在创建/捏脸页选择，存进 player.Flags。
    [Serializable] public sealed class PortraitConfig
    { public int face,eyes,brows,mouth,hair,body; }

    // Geometry is stored in common template coordinates. Every child uses identity scale.
    // Clipping selects source pixels without baking another flat character image.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PortraitPartGraphic : MaskableGraphic
    {
        private Texture2D _texture;
        private PortraitPart _part;
        public override Texture mainTexture { get { return _texture; } }
        // Adjust the far-side fringe on a subdivided mesh, preserving its roots and flowing contour.
        // Texture pixels and the face/eye anchors remain unchanged.
        private Vector3 Position(float x,float y)
        {
            var adjustment=_part.adjustment;
            if(adjustment!=null)
            {
                float side=Mathf.SmoothStep(0,1,Mathf.InverseLerp(adjustment.sideStart,adjustment.sideEnd,x));
                float root=Mathf.SmoothStep(0,1,Mathf.InverseLerp(adjustment.rootStart,adjustment.rootEnd,y));
                float tip=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(adjustment.tipStart,adjustment.tipEnd,y));
                x+=adjustment.offsetX*side*root*tip;
                y-=adjustment.shortenY*side*Mathf.SmoothStep(0,1,Mathf.InverseLerp(adjustment.shortenStart,adjustment.shortenEnd,y));
            }
            return new Vector3(x-512,768-y,0);
        }
        public void Configure(PortraitPart part,Texture2D texture,Material templateMaterial=null)
        { _part=part;_texture=texture;material=templateMaterial;raycastTarget=false;SetAllDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(_part==null)return;
            foreach(var q in _part.quads)
            {
                int i=vh.currentVertCount;
                vh.AddVert(Position(q.x,q.y+q.h),color,new Vector2(q.u,q.v));
                vh.AddVert(Position(q.x,q.y),color,new Vector2(q.u,q.v+q.vh));
                vh.AddVert(Position(q.x+q.w,q.y),color,new Vector2(q.u+q.uw,q.v+q.vh));
                vh.AddVert(Position(q.x+q.w,q.y+q.h),color,new Vector2(q.u+q.uw,q.v));
                vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
            }
        }
    }

    public sealed class DiyPortraitView : MonoBehaviour
    {
        private static Dictionary<string,PortraitPart> _parts;
        private static Dictionary<string,NpcPortraitPreset> _presets;
        private static readonly Dictionary<string,Texture2D> Textures=new Dictionary<string,Texture2D>();
        private static readonly Dictionary<string,Material> TemplateMaterials=new Dictionary<string,Material>();
        private RectTransform _composition;
        private bool _avatar;
        private bool _customCrop;
        private Vector2 _cropCenter;
        private float _cropExtent;
        private bool _showInterfaces;
        private Dictionary<string,PortraitPose> _poses;
        public bool InterfacesVisible { get { var layer=_composition==null?null:_composition.Find("InterfaceOverlay");return layer!=null && layer.gameObject.activeSelf; } }
        public void ShowInterfaces(bool show) { _showInterfaces=show; if(_composition!=null){ var overlay=_composition.Find("InterfaceOverlay");if(overlay!=null)overlay.gameObject.SetActive(show); } }
        // Crops only change the view; all parts retain the same composition and scale.
        public void SetPreviewCrop(Vector2 center,float extent)
        { _customCrop=true;_cropCenter=center;_cropExtent=extent;if(_composition!=null)Fit(); }
        public void ClearPreviewCrop() { _customCrop=false;if(_composition!=null)Fit(); }
        private const string ResourceRoot="Art/Appearance/Portrait/";
        private static Material TemplateMaterial(string alpha)
        {
            if(string.IsNullOrEmpty(alpha))return null;
            Material cached;if(TemplateMaterials.TryGetValue(alpha,out cached))return cached;
            var shader=Resources.Load<Shader>(ResourceRoot+"PortraitTemplate");
            var result=new Material(shader){name="PortraitTemplate_"+alpha};
            result.SetTexture("_TemplateAlpha",Resources.Load<Texture2D>(ResourceRoot+alpha));
            TemplateMaterials.Add(alpha,result);return result;
        }
        private static void LoadLibrary()
        {
            if(_parts!=null)return;
            var library=JsonUtility.FromJson<PortraitLibrary>(Resources.Load<TextAsset>(ResourceRoot+"portrait_geometry").text);
            _parts=new Dictionary<string,PortraitPart>();foreach(var p in library.parts)_parts.Add(p.id,p);
            var presets=JsonUtility.FromJson<NpcPortraitPresets>(Resources.Load<TextAsset>(ResourceRoot+"npc_presets").text);
            _presets=new Dictionary<string,NpcPortraitPreset>();foreach(var p in presets.presets)_presets.Add(p.npc,p);
        }
        public static bool HasPreset(string npc)
        { LoadLibrary();return _presets.ContainsKey(npc); }
        // 某类部件的款式数量（如 "face" → 2）。捏脸页据此生成选项，素材增加后自动跟随。
        public static int VariantCount(string prefix)
        {
            LoadLibrary();int n=0;while(_parts.ContainsKey(prefix+n))n++;return n;
        }
        public void Configure(string npc,bool avatar)
        {
            LoadLibrary();
            var preset=_presets[npc];
            ConfigureParts(preset.face,preset.eyes,preset.brows,preset.mouth,preset.hair,preset.body,avatar);
        }
        // 按部件索引组合（主角捏脸用）。可重复调用：先清掉旧组合再重建，外观修改即时生效。
        public void ConfigureParts(int face,int eyes,int brows,int mouth,int hair,int body,bool avatar)
        {
            LoadLibrary();_avatar=avatar;
            _poses=PortraitInterfaces.Solve(face,eyes,brows,mouth,hair,body);
            for(int i=transform.childCount-1;i>=0;i--)
            { var old=transform.GetChild(i).gameObject;old.SetActive(false);old.transform.SetParent(null,false);Destroy(old); }
            var go=new GameObject("PortraitComposition",typeof(RectTransform));go.transform.SetParent(transform,false);
            _composition=(RectTransform)go.transform;_composition.anchorMin=_composition.anchorMax=new Vector2(.5f,.5f);
            _composition.sizeDelta=new Vector2(1024,1536);
            // Neck remains behind clothing, but the face/jaw must stay in front of high collars.
            // Face-specific jaw masks preserve the anatomical edge. Open clothing uses the source neck-shadow overlay.
            foreach(string id in new[]{"hairBack"+hair,"neckBase","face"+face,"body"+body,
                "faceHead"+face,"brows"+brows,"eyes"+eyes,"nose","mouth"+mouth,"hairFront"+hair})
            {
                if(id=="neckBase")continue; // Neck05: lower skin infill belongs to the collar source, never a free rectangle.
                var part=_parts[id];Texture2D texture;
                string textureName=part.texture;
                string templateAlpha=part.templateAlpha;
                if(id=="faceHead"+face && PortraitInterfaces.Part("body"+body).skinOwner=="sharedBlend")
                { textureName=part.neckOverlayTexture;templateAlpha=part.neckOverlayAlpha; }
                if(!Textures.TryGetValue(textureName,out texture))
                { texture=Resources.Load<Texture2D>(ResourceRoot+textureName);Textures.Add(textureName,texture); }
                var layer=new GameObject(id,typeof(RectTransform),typeof(CanvasRenderer),typeof(PortraitPartGraphic));layer.transform.SetParent(_composition,false);
                var rt=(RectTransform)layer.transform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
                var pose=_poses[id];
                // Solve the source plug against its parent's socket; no per-part scale compensation.
                Vector2 center=pose.Map(new Vector2(512,768));
                rt.anchoredPosition=new Vector2(center.x-512,768-center.y);
                rt.localRotation=Quaternion.Euler(0,0,-pose.angle);
                layer.GetComponent<PortraitPartGraphic>().Configure(part,texture,TemplateMaterial(templateAlpha));
            }
            var debug=new GameObject("InterfaceOverlay",typeof(RectTransform),typeof(CanvasRenderer),typeof(PortraitInterfaceOverlay));debug.transform.SetParent(_composition,false);
            var dr=(RectTransform)debug.transform;dr.anchorMin=Vector2.zero;dr.anchorMax=Vector2.one;dr.offsetMin=dr.offsetMax=Vector2.zero;
            var overlay=debug.GetComponent<PortraitInterfaceOverlay>();overlay.raycastTarget=false;overlay.Ids=new[]{"body"+body,"face"+face};overlay.Poses=_poses;debug.SetActive(_showInterfaces);
            Fit();
        }
        private void OnRectTransformDimensionsChange() { if(_composition!=null)Fit(); }
        private void Fit()
        {
            var rect=((RectTransform)transform).rect;
            // Avatar and standing portrait are crops of exactly the same assembled character.
            float extent=_customCrop?_cropExtent:(_avatar?360:820),scale=Mathf.Min(rect.width,rect.height)/extent;
            var center=_customCrop?_cropCenter:(_avatar?new Vector2(530,325):new Vector2(530,430));
            _composition.localScale=Vector3.one*scale;
            _composition.anchoredPosition=new Vector2(512-center.x,center.y-768)*scale;
        }
    }
}





