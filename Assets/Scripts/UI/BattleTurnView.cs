using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    // 仅播放一次已结算的事件队列；禁止从表现回调调用规则或RNG。
    public sealed class BattleTurnView : MonoBehaviour
    {
        private Image _hero,_enemy;
        private RectTransform _root;
        private Func<string,Sprite> _art;
        private Action<string> _sound;
        private string _heroId,_enemyId;
        private Vector2 _heroHome,_enemyHome;
        private float _heroHeight,_enemyHeight;
        private Font _font;
        private Text _heroHp,_enemyHp;
        private Image _heroFill,_enemyFill;
        private string _heroName,_enemyName;
        private int _heroMax,_enemyMax;
        public Vector2 LastTip,LastContact;
        public Vector2 LastAdvance;
        public bool LastActorPlayer;
        public string LastImpact;
        public int AttackSounds,HitSounds,BlockSounds;
        public bool Busy {get;private set;}
        public Action<string> Probe;

        public void Initialize(RectTransform root,string heroId,string enemyId,Func<string,Sprite> art,Action<string> sound,Font font,bool heroGuard,bool enemyGuard)
        {
            _root=root;_heroId=heroId;_enemyId=enemyId;_art=art;_sound=sound;_font=font;
            float w=root.rect.width,h=root.rect.height;
            _heroHeight=h*.87f;_enemyHeight=h*.49f;
            _heroHome=new Vector2(w*.025f,-h*.075f);_enemyHome=new Vector2(w*.60f,h*.30f);
            _hero=Actor("BattleHeroPortrait");_enemy=Actor("BattleEnemyPortrait");
            Pose(true,heroGuard?"defend":"idle");Pose(false,enemyGuard?"defend":"idle");
            // 待行动剑尖落在同一条对战轴线上。非人类采用爪/拳的等待位置。
            Vector2 a=Point(_hero,new Vector2(.64f,.54f)),b=Point(_hero,new Vector2(.94f,.70f));
            Vector2 uv=(_enemyId=="erogue"||_enemyId=="edemon")?new Vector2(.075f,.32f):new Vector2(.25f,.55f);
            if(_enemyId=="erogue"||_enemyId=="edemon")
            {
                Vector2 tip=Point(_enemy,uv),hilt=Point(_enemy,new Vector2(.39f,.45f));
                float wanted=Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg+180;
                float current=Mathf.Atan2(tip.y-hilt.y,tip.x-hilt.x)*Mathf.Rad2Deg;
                _enemy.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Clamp(Mathf.DeltaAngle(current,wanted),-12,12));
            }
            Vector2 e=Point(_enemy,uv);float slope=(b.y-a.y)/Mathf.Max(1,b.x-a.x);
            float shift=a.y+slope*(e.x-a.x)-e.y;
            _enemyHome.y=Mathf.Clamp(_enemyHome.y+shift,h*.20f,h*.43f);
            _enemy.rectTransform.anchoredPosition=_enemyHome;
        }
        public void BindBars(Text hero,Image heroFill,Text enemy,Image enemyFill,string heroName,string enemyName,int heroMax,int enemyMax)
        {_heroHp=hero;_heroFill=heroFill;_enemyHp=enemy;_enemyFill=enemyFill;_heroName=heroName;_enemyName=enemyName;_heroMax=heroMax;_enemyMax=enemyMax;}
        private Image Actor(string name)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.transform.SetParent(_root,false);
            var image=go.GetComponent<Image>();image.raycastTarget=false;
            var rt=image.rectTransform;rt.anchorMin=rt.anchorMax=Vector2.zero;rt.pivot=Vector2.zero;return image;
        }
        private void Pose(bool hero,string pose)
        {
            var image=hero?_hero:_enemy;string id=hero?_heroId:_enemyId;
            image.sprite=_art(pose=="attack"?"BattleAttack01/"+id:"BattleTurn02/"+id+"_"+pose);
            if(image.sprite==null)throw new InvalidOperationException("战斗姿态资源缺失："+id+"/"+pose);
            float height=hero?_heroHeight:_enemyHeight;
            image.rectTransform.sizeDelta=new Vector2(height*image.sprite.rect.width/image.sprite.rect.height,height);
            image.rectTransform.anchoredPosition=hero?_heroHome:_enemyHome;
            image.rectTransform.localRotation=Quaternion.Euler(0,0,pose=="attack"?(hero?-10:(_enemyId=="erogue"||_enemyId=="edemon"?2:0)):0);
        }
        private Vector2 Point(Image image,Vector2 uv)
        {return (Vector2)_root.InverseTransformPoint(image.rectTransform.TransformPoint(Vector2.Scale(image.rectTransform.sizeDelta,uv)))+Vector2.Scale(_root.rect.size,_root.pivot);}
        private Vector2 Tip(bool hero)
        {
            if(hero)return new Vector2(.985f,.955f);
            switch(_enemyId){case "ewolf":return new Vector2(.035f,.19f);case "esoul":return new Vector2(.025f,.42f);case "egolem":return new Vector2(.05f,.65f);case "edemon":return new Vector2(.017f,.44f);default:return new Vector2(.015f,.40f);}
        }
        private Vector2 Contact(bool hero,bool guard)
        {
            if(hero)return Point(_hero,guard?(_heroId=="hero_0"?new Vector2(.72f,.75f):new Vector2(.79f,.80f)):new Vector2(.46f,.66f));
            Vector2 uv=new Vector2(.55f,.65f);
            if(guard)switch(_enemyId)
            {
                case "edemon":uv=new Vector2(.33f,.676f);break;
                case "ewolf":uv=new Vector2(.31f,.34f);break;
                case "esoul":uv=new Vector2(.20f,.73f);break;
                case "egolem":uv=new Vector2(.23f,.76f);break;
                default:uv=new Vector2(.40f,.76f);break;
            }
            return Point(_enemy,uv);
        }
        public void SetStaticPose(bool hero,string pose){Pose(hero,pose);}
        public void Play(IList<CombatVisualEvent> events,Action completed)
        {if(Busy)return;Busy=true;StartCoroutine(Sequence(new List<CombatVisualEvent>(events),completed));}
        public void Cancel(){StopAllCoroutines();Busy=false;}
        private IEnumerator Sequence(List<CombatVisualEvent> events,Action completed)
        {
            foreach(var e in events)
            {
                if(e.Action=="defend"){Pose(e.Player,"defend");yield return new WaitForSecondsRealtime(.16f);continue;}
                if(e.Action=="heal"){Impact(Contact(true,false),"heal",-e.Damage);UpdateBars(e);yield return new WaitForSecondsRealtime(.25f);continue;}
                if(e.Action!="attack")continue;
                Pose(!e.Player,e.Blocked?"defend":"idle");Pose(e.Player,"attack");
                var attacker=e.Player?_hero:_enemy;var defender=e.Player?_enemy:_hero;
                Vector2 contact=Contact(!e.Player,e.Blocked),tip=Tip(e.Player);
                Vector2 advance=new Vector2(_root.rect.width*.14f,_root.rect.height*.13f)*(e.Player?1:-1);
                Vector2 tipOffset=attacker.rectTransform.localRotation*Vector2.Scale(attacker.rectTransform.sizeDelta,tip);
                Vector2 end=contact-tipOffset;
                if(!e.Hit&&!e.Blocked)end-=advance.normalized*55;
                Vector2 start=end-advance;attacker.rectTransform.anchoredPosition=start;attacker.transform.SetSiblingIndex(Mathf.Max(_hero.transform.GetSiblingIndex(),_enemy.transform.GetSiblingIndex()));
                _sound("BattleTurn/swing");AttackSounds++;
                for(float t=0;t<.25f;t+=Time.unscaledDeltaTime){attacker.rectTransform.anchoredPosition=Vector2.Lerp(start,end,Mathf.SmoothStep(0,1,t/.25f));yield return null;}
                attacker.rectTransform.anchoredPosition=end;LastTip=Point(attacker,tip);LastContact=contact;
                LastImpact=e.Blocked?"block":e.Hit?"hit":"miss";
                LastAdvance=advance;LastActorPlayer=e.Player;
                if(e.Blocked){_sound("BattleTurn/clash");BlockSounds++;Impact(contact,"block",e.Damage);}
                else if(e.Hit)
                {
                    _sound("BattleTurn/impact");string hurt=e.Player?(_enemyId=="ewolf"||_enemyId=="esoul"?"hurt_beast":_enemyId=="egolem"?"hurt_metal":"hurt_human"):"hurt_human";
                    _sound("BattleTurn/"+hurt);HitSounds++;Impact(contact,"hit",e.Damage);
                }
                else Impact(contact,"miss",0);
                UpdateBars(e);Probe?.Invoke("contact");Vector2 home=defender.rectTransform.anchoredPosition;
                for(float t=0;t<.24f;t+=Time.unscaledDeltaTime){if(e.Hit&&!e.Blocked)defender.rectTransform.anchoredPosition=home+Vector2.right*Mathf.Sin(t*85)*7*(1-t/.24f);yield return null;}
                defender.rectTransform.anchoredPosition=home;
                for(float t=0;t<.16f;t+=Time.unscaledDeltaTime){attacker.rectTransform.anchoredPosition=Vector2.Lerp(end,start,t/.16f);yield return null;}
                Pose(e.Player,"idle");yield return new WaitForSecondsRealtime(.10f);
            }
            Busy=false;completed?.Invoke();
        }
        private void UpdateBars(CombatVisualEvent e)
        {
            if(_heroHp!=null)_heroHp.text=_heroName+" · 气血 "+Mathf.Max(0,e.PlayerHp)+" / "+_heroMax;
            if(_enemyHp!=null)_enemyHp.text=_enemyName+" · 气血 "+Mathf.Max(0,e.EnemyHp)+" / "+_enemyMax;
            if(_heroFill!=null)_heroFill.rectTransform.anchorMax=new Vector2(Mathf.Clamp01((float)e.PlayerHp/_heroMax),1);
            if(_enemyFill!=null)_enemyFill.rectTransform.anchorMax=new Vector2(Mathf.Clamp01((float)e.EnemyHp/_enemyMax),1);
        }
        private void Impact(Vector2 point,string kind,int damage)
        {StartCoroutine(Burst(point,kind,damage));}
        private IEnumerator Burst(Vector2 point,string kind,int damage)
        {
            var go=new GameObject("BattleImpact_"+kind,typeof(RectTransform));var rt=go.GetComponent<RectTransform>();rt.SetParent(_root,false);rt.anchorMin=rt.anchorMax=Vector2.zero;rt.anchoredPosition=point;
            Color colour=kind=="block"?new Color(1f,.85f,.32f):kind=="heal"?new Color(.35f,1f,.58f):new Color(1f,.35f,.18f);
            var sparks=new List<Image>();
            if(kind!="miss")for(int i=0;i<10;i++)
            {
                var ray=new GameObject("Spark",typeof(RectTransform),typeof(Image));ray.transform.SetParent(rt,false);var im=ray.GetComponent<Image>();im.raycastTarget=false;im.color=colour;
                var r=im.rectTransform;r.sizeDelta=new Vector2(i%2==0?70:40,4);r.localRotation=Quaternion.Euler(0,0,i*36);sparks.Add(im);
            }
            var labelGo=new GameObject("Damage",typeof(RectTransform),typeof(Text));labelGo.transform.SetParent(rt,false);var text=labelGo.GetComponent<Text>();text.font=_font;text.fontSize=29;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;text.color=kind=="miss"?Color.white:colour;
            text.text=kind=="miss"?"闪避":kind=="block"?(damage>0?"格挡 −"+damage:"格挡"):kind=="heal"?"+"+damage:"−"+damage;
            text.rectTransform.sizeDelta=new Vector2(240,60);text.rectTransform.anchoredPosition=new Vector2(0,45);
            for(float t=0;t<.38f;t+=Time.unscaledDeltaTime){float a=1-t/.38f;foreach(var s in sparks){s.color=new Color(colour.r,colour.g,colour.b,a);s.rectTransform.localScale=Vector3.one*(1+t*2);}text.color=new Color(text.color.r,text.color.g,text.color.b,a);text.rectTransform.anchoredPosition=new Vector2(0,45+t*90);yield return null;}
            Destroy(go);
        }
    }
}
