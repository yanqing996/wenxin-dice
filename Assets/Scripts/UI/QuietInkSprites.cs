using UnityEngine;

namespace WenxinMirror.UI
{
    public static class QuietInkSprites
    {
        private static Sprite _disc, _gear, _solid;
        public static Sprite SolidPanel => _solid ?? (_solid=CreateSolidPanel());
        private static Sprite CreateSolidPanel()
        {
            const int size=64;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=Mathf.Max(Mathf.Abs(x+.5f-size/2f)-20,0),dy=Mathf.Max(Mathf.Abs(y+.5f-size/2f)-20,0);
                pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(12-Mathf.Sqrt(dx*dx+dy*dy)));
            }
            texture.SetPixels(pixels);texture.Apply(false,true);
            return Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(14,14,14,14));
        }
        public static Sprite Disc => _disc ?? (_disc = Create(false));
        public static Sprite Gear => _gear ?? (_gear = Create(true));

        private static Sprite Create(bool gear)
        {
            const int size=128;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Bilinear;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=x+.5f-size/2f,dy=y+.5f-size/2f;
                float radius=Mathf.Sqrt(dx*dx+dy*dy);
                Color c;
                if(gear)
                {
                    float angle=Mathf.Atan2(dy,dx);
                    float outer=43+6*Mathf.Clamp01((Mathf.Cos(angle*8)-.1f)*4);
                    float alpha=Mathf.Min(Mathf.Clamp01(outer-radius),Mathf.Clamp01(radius-19));
                    c=new Color(1,1,1,alpha);
                }
                else
                {
                    float alpha=Mathf.Clamp01(63-radius);
                    float grain=((x*71+y*113+x*y*17)%97)/96f;
                    c=new Color(.96f+grain*.015f,.97f+grain*.015f,.94f+grain*.018f,alpha);
                    if(radius>59 && radius<61)c=new Color(.51f,.62f,.54f,alpha);
                }
                pixels[y*size+x]=c;
            }
            texture.SetPixels(pixels);texture.Apply(false,true);
            return Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100);
        }
    }
}
