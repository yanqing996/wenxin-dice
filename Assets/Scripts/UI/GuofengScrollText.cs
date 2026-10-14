using UnityEngine;
using UnityEngine.UI;

namespace WenxinMirror.UI
{
    // A fixed viewport plus auto-sized text; never alters game state.
    public sealed class GuofengScrollText : MonoBehaviour
    {
        public Text Content;
        private string _lastText;
        private float _lastWidth;
        private float _lastHeight;
        private int _lastSize;
        private ScrollRect _scroll;
        private RectTransform _viewport;
        private void Awake() { _scroll=GetComponent<ScrollRect>();_viewport=(RectTransform)transform; }
        public void Fit()
        {
            if(Content==null)return;
            // Inactive windows can be prepared before Unity has called Awake.
            if(_viewport==null){_viewport=(RectTransform)transform;_scroll=GetComponent<ScrollRect>();}
            float width=_viewport.rect.width-24;
            float height=_viewport.rect.height;
            if(_lastText==Content.text && Mathf.Abs(_lastWidth-width)<.1f && Mathf.Abs(_lastHeight-height)<.1f && _lastSize==Content.fontSize)return;
            _lastText=Content.text;_lastWidth=width;_lastHeight=height;_lastSize=Content.fontSize;
            var rt=Content.rectTransform;
            rt.sizeDelta=new Vector2(0,Mathf.Max(_viewport.rect.height-20,Content.preferredHeight+8));
            _scroll.verticalNormalizedPosition=1;
        }
        private void LateUpdate() { Fit(); }
    }
}
