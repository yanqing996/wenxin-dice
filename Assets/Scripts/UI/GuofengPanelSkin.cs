using UnityEngine;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    // Shared, native uGUI frame; procedural assets keep the existing asset pipeline intact.
    [RequireComponent(typeof(Image))]
    public sealed class GuofengPanelSkin : MonoBehaviour
    {
        private static Sprite _paper, _ink;
        private Image _image;
        private float _opacity=1;
        private Color _solidColor=Color.clear;
        public bool Dark { get; private set; }
        public void SetOpacity(float opacity) { _opacity=opacity; }
        public void SetSolid(Color color)
        {
            _solidColor=color;_image=GetComponent<Image>();
            _image.sprite=QuietInkSprites.SolidPanel;_image.type=Image.Type.Sliced;_image.color=color;
        }
        public void SetDark(bool dark)
        {
            Dark = dark;
            _image = GetComponent<Image>();
            _image.sprite = Frame(dark); _image.type = Image.Type.Sliced;
            _image.color = new Color(1,1,1,_opacity);
        }
        private void LateUpdate()
        {
            // Existing presenters still set background colors; palette belongs to this view.
            if (_image != null) _image.color = _solidColor.a>0?_solidColor:new Color(1,1,1,_opacity);
        }
        private static Sprite Frame(bool dark)
        {
            if (dark && _ink != null) return _ink;
            if (!dark && _paper != null) return _paper;
            const int size = 128;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.name = dark ? "GuofengInkFrame" : "GuofengPaperFrame";
            texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                int edge=Mathf.Min(Mathf.Min(x,size-1-x),Mathf.Min(y,size-1-y));
                float grain=((x*71+y*113+x*y*17)%97)/96f;
                var c=dark ? new Color(.055f+grain*.012f,.105f+grain*.014f,.108f+grain*.012f,.96f) :
                    new Color(.955f+grain*.009f,.942f+grain*.009f,.902f+grain*.012f,1f);
                if(edge==1)c=dark?new Color(.57f,.47f,.29f):new Color(.63f,.66f,.59f);
                if(edge==7 && dark)c=new Color(.29f,.35f,.31f);
                if(edge==0)c=new Color(.18f,.19f,.16f,.25f);
                bool corner=(x<19||x>=size-19)&&(y<19||y>=size-19);
                if(corner && edge==5)c=dark?new Color(.68f,.55f,.31f):new Color(.48f,.57f,.50f);
                float qx=Mathf.Max(Mathf.Abs(x+.5f-size/2f)-(size/2f-14),0);
                float qy=Mathf.Max(Mathf.Abs(y+.5f-size/2f)-(size/2f-14),0);
                if(qx>0 && qy>0)c.a*=Mathf.Clamp01(14-Mathf.Sqrt(qx*qx+qy*qy));
                pixels[y*size+x]=c;
            }
            texture.SetPixels(pixels);texture.Apply(false,true);
            var sprite=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,
                SpriteMeshType.FullRect,new Vector4(22,22,22,22));
            if(dark)_ink=sprite;else _paper=sprite;
            return sprite;
        }
    }
}
