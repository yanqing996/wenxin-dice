using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    // Presentation only: the original Button retains its listeners and availability rules.
    public sealed class PaperButtonSkin : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private static Sprite _paper, _ink;
        private Image _image;
        private Text _label;
        private Button _button;
        private bool _hover, _pressed, _focus, _available, _chosen, _primary, _dark;
        private float _depression;
        private float _opacity=1;
        public void SetOpacity(float opacity) { _opacity=opacity; }

        public void Configure(Image image, Text label, Button button, bool available, bool primary, bool dark=false)
        {
            _image = image; _label = label; _button = button;
            _available = available; _primary = primary; _dark=dark;
            image.sprite = PaperSprite(dark); image.type = Image.Type.Sliced;
            button.transition = Selectable.Transition.None;
            label.color = new Color(.18f, .22f, .20f);
            Apply(true);
        }

        public void SetChosen(bool chosen)
        {
            if(_chosen==chosen)return;
            _chosen=chosen;Apply(true);
        }
        public void SetRound()
        {
            _image.sprite=QuietInkSprites.Disc;
            _image.type=Image.Type.Simple;
            _image.preserveAspect=true;
        }
        public void OnPointerEnter(PointerEventData e) { _hover = true; }
        public void OnPointerExit(PointerEventData e) { _hover = false; _pressed = false; }
        public void OnPointerDown(PointerEventData e) { if(e.button == PointerEventData.InputButton.Left) _pressed = true; }
        public void OnPointerUp(PointerEventData e) { _pressed = false; }
        public void OnSelect(BaseEventData e) { _focus = true; }
        public void OnDeselect(BaseEventData e) { _focus = false; _pressed = false; }
        private void OnDisable() { _hover = _pressed = _focus = false; }
        private void LateUpdate() { Apply(false); }

        private void Apply(bool instant)
        {
            if (_image == null) return;
            bool active = _button.IsInteractable(), down = active && _pressed;
            bool highlight = active && (_hover || _focus);
            Color paper = new Color(.98f, .98f, .96f);
            if (_primary || _chosen) paper = new Color(.22f, .39f, .34f);
            if (highlight) paper = _primary || _chosen ? new Color(.28f,.46f,.40f) : new Color(.91f,.95f,.89f);
            if (down) paper = _primary || _chosen ? new Color(.16f,.30f,.26f) : new Color(.85f,.89f,.82f);
            if (!active || (!_available && !_chosen)) paper = new Color(.78f, .77f, .71f);
            if(_dark)
            {
                paper=highlight?new Color(1.25f,1.22f,1.10f):Color.white;
                if(down)paper=new Color(.75f,.79f,.76f);
                if(!active||!_available)paper=new Color(.6f,.65f,.63f);
            }
            float blend = instant ? 1 : 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime);
            paper.a=_opacity;
            _image.color = Color.Lerp(_image.color, paper, blend);
            _label.color = !active || (!_available && !_chosen) ? new Color(.39f,.40f,.36f) :
                _primary || _chosen ? new Color(.98f,.97f,.91f) : new Color(.16f,.21f,.19f);
            if(_dark)_label.color=active&&_available?new Color(.94f,.90f,.76f):new Color(.59f,.62f,.56f);
            // Move only the lettering, leaving the hit area and layout untouched.
            float next = Mathf.Lerp(_depression, down ? 2f : 0f, blend);
            _label.rectTransform.anchoredPosition += Vector2.down * (next - _depression);
            _depression = next;
        }

        private static Sprite PaperSprite(bool dark)
        {
            if (dark && _ink != null) return _ink;
            if (!dark && _paper != null) return _paper;
            const int w = 128, h = 64;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.name = "ButtonXuanPaper"; texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[w*h];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                int edge = Mathf.Min(Mathf.Min(x,w-1-x),Mathf.Min(y,h-1-y));
                float grain = ((x*73+y*157+x*y*13)%101)/100f;
                float fiber = Mathf.Sin(x*.71f+y*.13f)*.008f;
                Color color = new Color(.965f+grain*.015f+fiber,.965f+grain*.015f+fiber,.935f+grain*.018f+fiber);
                if(dark)color=new Color(.075f+grain*.014f,.19f+grain*.018f,.18f+grain*.016f);
                if(edge==1) color = dark?new Color(.66f,.54f,.32f,.95f):new Color(.64f,.68f,.60f,.7f);
                if(edge==0) color = new Color(.40f,.35f,.24f,.20f);
                // Small traditional corner brackets, preserved by the nine-slice border.
                bool corner = (x<12 || x>=w-12) && (y<12 || y>=h-12);
                if(corner && edge==4) color = dark?new Color(.57f,.43f,.22f):new Color(.50f,.59f,.51f);
                float qx=Mathf.Max(Mathf.Abs(x+.5f-w/2f)-(w/2f-9),0);
                float qy=Mathf.Max(Mathf.Abs(y+.5f-h/2f)-(h/2f-9),0);
                if(qx>0 && qy>0)color.a*=Mathf.Clamp01(9-Mathf.Sqrt(qx*qx+qy*qy));
                pixels[y*w+x] = color;
            }
            texture.SetPixels(pixels); texture.Apply(false,true);
            var sprite = Sprite.Create(texture,new Rect(0,0,w,h),new Vector2(.5f,.5f),100,0,
                SpriteMeshType.FullRect,new Vector4(14,14,14,14));
            sprite.name = dark?"ButtonInkNineSlice":"ButtonXuanPaperNineSlice";
            if(dark)_ink=sprite;else _paper=sprite;
            return sprite;
        }
    }
}

