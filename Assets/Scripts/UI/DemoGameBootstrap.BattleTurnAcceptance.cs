using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Systems;
using WenxinMirror.Save;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private string _battleProbeFailure;
        private IEnumerator RunBattleTurnProbe()
        {
            var store=_slots;var active=_hasActiveSlot;var session=_acceptanceSession;
            _slots=new InMemorySlotStore();_acceptanceSession=true;_hasActiveSlot=false;_battleProbeAnimation=true;
            var args=Environment.GetCommandLineArgs();int pos=Array.IndexOf(args,"--battle-animation-probe");
            string dir=pos>=0&&pos+1<args.Length?Path.GetFullPath(args[pos+1]):Path.GetFullPath("Docs/00-项目管理/战斗回合表现_2026-10-13/EditorProbe");
            Directory.CreateDirectory(dir);var records=new List<string>();
            int heroArg=Array.IndexOf(args,"--probe-hero"),enemyArg=Array.IndexOf(args,"--probe-enemy");
            string hero=heroArg>=0?args[heroArg+1]:"0",enemy=enemyArg>=0?args[enemyArg+1]:"erogue";
            records.Add("profile hero="+hero+" enemy="+enemy);
            try
            {
                foreach(string test in new[]{"hit","hero_guard","enemy_guard","miss"})
                {
                    PrepareInterfacePreview("battle-art-"+hero+"-"+enemy);
                    if(_combat==null||_combat.EnemyId!=enemy||PlayerPortraitIndex().ToString()!=hero){_battleProbeFailure="实际参战角色与参数不符";yield break;}
                    _combat.PlayerHp=_combat.PlayerHpMax=200;_combat.EnemyHp=_combat.EnemyHpMax=200;
                    _combat.PlayerFirst=true;_combat.Round=test=="enemy_guard"?2:0;RefreshEventArea();
                    var rng=new FaceRng(test=="miss"||test=="enemy_guard"?1:20);_root.Rng=rng;
                    var view=_battleTurnView;bool snapshot=false;string pending=null,error=null;int expectedCalls=0,round=0,hp=0,enemyHp=0,contacts=0;
                    view.Probe=stage=>
                    {
                        contacts++;
                        if(rng.Calls!=expectedCalls||_combat.Round!=round||_combat.PlayerHp!=hp||_combat.EnemyHp!=enemyHp)error="动画重结算/RNG变化";
                        if(view.LastImpact!="miss"&&Vector2.Distance(view.LastTip,view.LastContact)>.5f)error="武器接触点误差";
                        if(view.LastActorPlayer&&(view.LastAdvance.x<=0||view.LastAdvance.y<=0))error="主角未向右上推进";
                        if(!view.LastActorPlayer&&(view.LastAdvance.x>=0||view.LastAdvance.y>=0))error="敌人未向左下推进";
                        if(!snapshot){pending=Path.Combine(dir,test+".png");snapshot=true;}
                    };
                    string buttonName=test=="hero_guard"?"Opt_防御":"Opt_攻击";Button command=null;
                    foreach(var b in _optionHost.GetComponentsInChildren<Button>())if(b.name==buttonName)command=b;
                    if(command==null){_battleProbeFailure="缺少真实战斗按钮";yield break;}
                    command.onClick.Invoke();expectedCalls=rng.Calls;round=_combat.Round;hp=_combat.PlayerHp;enemyHp=_combat.EnemyHp;
                    command.onClick.Invoke();if(rng.Calls!=expectedCalls||_combat.Round!=round){_battleProbeFailure="连点重复结算";yield break;}
                    float deadline=Time.realtimeSinceStartup+10;
                    while(_battleVisualBusy&&Time.realtimeSinceStartup<deadline)
                    {
                        if(pending!=null)
                        {
                            if(_uiSfx==null||!_uiSfx.isPlaying)error="接触时短音效未实际播放";
                            CaptureBattleProbe(pending);pending=null;
                        }
                        yield return null;
                    }
                    if(error!=null||_battleVisualBusy||contacts==0){_battleProbeFailure=test+": "+(error??"动画超时/无接触");yield break;}
                    if(test=="hit"&&view.HitSounds<1){_battleProbeFailure="命中缺少受伤音效";yield break;}
                    if((test=="hero_guard"||test=="enemy_guard")&&(view.BlockSounds<1||view.HitSounds!=0)){_battleProbeFailure="格挡碰撞/受伤音效错误";yield break;}
                    if(test=="miss"&&(view.HitSounds!=0||view.BlockSounds!=0)){_battleProbeFailure="落空错误触发命中音效";yield break;}
                    records.Add(test+" PASS contacts="+contacts+" rng="+rng.Calls+" attackSfx="+view.AttackSounds+" hitSfx="+view.HitSounds+" blockSfx="+view.BlockSounds);
                }
                PrepareInterfacePreview("battle-art-"+hero+"-"+enemy);_combat.PlayerHp=_combat.PlayerHpMax=200;_combat.EnemyHp=_combat.EnemyHpMax=200;
                OnCombatAct("attack");BeginNewSlot(3);yield return null;
                if(_battleVisualBusy||_combat!=null){_battleProbeFailure="新档未取消播放队列";yield break;}
                records.Add("cancel PASS");File.WriteAllLines(Path.Combine(dir,"动画与音效验收.txt"),records.ToArray());
                Debug.Log("[战斗回合动画验收] PASS：真实按钮、待机/攻击/防御切换、接触点、推进方向、音效实际播放、命中/双方格挡/落空、零重复结算与取消");
            }
            finally{_battleProbeAnimation=false;_battleVisualBusy=false;if(_battleTurnView!=null)_battleTurnView.Cancel();_slots=store;_hasActiveSlot=active;_acceptanceSession=session;}
        }
        private void CaptureBattleProbe(string path)
        {
            var cam=Camera.main;var target=new RenderTexture(Screen.width,Screen.height,24);var previous=cam.targetTexture;var active=RenderTexture.active;
            var canvases=FindObjectsByType<Canvas>();var modes=new RenderMode[canvases.Length];var cameras=new Camera[canvases.Length];var distances=new float[canvases.Length];
            var pixels=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            try
            {
                target.Create();cam.targetTexture=target;
                for(int i=0;i<canvases.Length;i++){modes[i]=canvases[i].renderMode;cameras[i]=canvases[i].worldCamera;distances[i]=canvases[i].planeDistance;if(modes[i]==RenderMode.ScreenSpaceOverlay){canvases[i].renderMode=RenderMode.ScreenSpaceCamera;canvases[i].worldCamera=cam;canvases[i].planeDistance=cam.nearClipPlane+1;}}
                Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally{cam.targetTexture=previous;RenderTexture.active=active;for(int i=0;i<canvases.Length;i++){canvases[i].renderMode=modes[i];canvases[i].worldCamera=cameras[i];canvases[i].planeDistance=distances[i];}target.Release();Destroy(target);Destroy(pixels);}
        }
    }
}
