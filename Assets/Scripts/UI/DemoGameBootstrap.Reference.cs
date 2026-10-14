using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.State;
using WenxinMirror.Systems;

namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private Text _hudName, _hudLife, _hudCult, _hudResources;
        private readonly Button[] _navigationButtons=new Button[3];
        private void RefreshNavigationSelection()
        {
            if(_root==null || _navigationButtons[0]==null)return;
            bool[] selected={_mode==UiMode.Bag && _functionalWindow.activeSelf,_tasksWindow.activeSelf,
                _mode==UiMode.Map && _functionalWindow.activeSelf};
            for(int i=0;i<_navigationButtons.Length;i++)
                _navigationButtons[i].GetComponent<PaperButtonSkin>().SetChosen(selected[i]);
        }
        private Image _hudLifeFill, _hudCultFill;
        private GameObject _presentationStage;
        private Camera _presentationCamera;
        private RenderTexture _presentationTexture;
        private Transform _heroModel, _enemyModel;
        private Material _heroMaterial, _enemyMaterial, _skinMaterial, _darkMaterial;
        private static readonly Color Jade = new Color(.10f,.27f,.27f,1);
        private BattleTurnView _battleTurnView;
        private bool _battleVisualBusy;
        private bool _battleProbeAnimation;
        private void BuildReferenceHud(RectTransform top)
        {
            top.GetComponent<Image>().color=Color.clear;
            Stretch(top, new Vector2(0,1),new Vector2(1,1),new Vector2(0,-130),Vector2.zero);
            top.Find("Brand").gameObject.SetActive(false);top.Find("Motto").gameObject.SetActive(false);
            var card=MakePanel(top,"HeroStatusCard",new Color(.045f,.12f,.13f,.96f));
            Stretch(card,new Vector2(0,1),new Vector2(0,1),new Vector2(28,-156),new Vector2(450,-28));
            card.GetComponent<GuofengPanelSkin>().SetSolid(new Color(.93f,.95f,.90f,1));
            var portrait=MakePanel(card,"HeroPortrait",new Color(.02f,.03f,.035f,1f));
            Stretch(portrait,new Vector2(0,1),new Vector2(0,1),new Vector2(16,-112),new Vector2(112,-16));
            portrait.GetComponent<Image>().sprite=QuietInkSprites.Disc;
            portrait.GetComponent<Image>().color=Color.white;
            var avatarButton=portrait.gameObject.AddComponent<Button>();
            avatarButton.targetGraphic=portrait.GetComponent<Image>();
            avatarButton.onClick.AddListener(()=> { PlaySfx("ui_click");ToggleAttributes(); });
            portrait.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            var heroPortraitImage=MakeImage(portrait.transform,"HeroPortraitImage",Color.white);
            heroPortraitImage.preserveAspect=true;
            Stretch(heroPortraitImage.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            RegisterPlayerPortraitImage(heroPortraitImage,true);
            _hudName=MusicText(card,"HeroName","",22,124,8,280,32);
            _hudLifeFill=StatusBar(card,"HeroLife",124,44,270,26,new Color(.72f,.40f,.35f),out _hudLife);
            _hudCultFill=StatusBar(card,"HeroCult",124,80,270,26,new Color(.38f,.58f,.59f),out _hudCult);
            var world=MakePanel(top,"WorldStatusCard",new Color(.045f,.12f,.13f,.94f));
            Stretch(world,new Vector2(1,1),new Vector2(1,1),new Vector2(-508,-128),new Vector2(-28,-28));
            world.GetComponent<GuofengPanelSkin>().SetOpacity(.86f);
            _topText.rectTransform.SetParent(world,false);_topText.fontSize=23;_topText.alignment=TextAnchor.UpperLeft;
            Stretch(_topText.rectTransform,Vector2.zero,Vector2.one,new Vector2(22,36),new Vector2(-20,-10));
            _hudResources=MusicText(world,"WorldResources","",22,22,67,420,28);
            Stretch(_dailySurface.Panel,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            _dailySurface.Panel.GetComponent<Image>().enabled=false;
            foreach(var text in new[]{_dailySurface.Stage,_dailySurface.Title,_dailySurface.Reaction,_dailySurface.Body,_dailySurface.Dice,_dailySurface.Feedback,_dailySurface.Result})text.gameObject.SetActive(false);
            var bottom=(RectTransform)_mainPage[2].transform;
            bottom.GetComponent<Image>().color=Color.clear;
        }
        private Image StatusBar(Transform parent,string name,float x,float y,float width,float height,Color color,out Text label)
        {
            var bar=MakePanel(parent,name,new Color(.84f,.86f,.80f));
            Stretch(bar,new Vector2(0,1),new Vector2(0,1),new Vector2(x,-y-height),new Vector2(x+width,-y));
            var fill=MakeImage(bar,"Fill",color);fill.raycastTarget=false;
            Stretch(fill.rectTransform,Vector2.zero,Vector2.one,new Vector2(2,2),new Vector2(-2,-2));
            label=MakeText(bar,"Label",18,TextAnchor.MiddleCenter);label.color=Ivory;label.raycastTarget=false;
            Stretch(label.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);return fill;
        }
        private static void FillStatus(Image fill,float fraction)
        {var rt=fill.rectTransform;rt.anchorMax=new Vector2(Mathf.Clamp01(fraction),1);rt.offsetMax=new Vector2(-2,-2);}
        private void RefreshReferenceHud(GameState st)
        {
            if(_hudName==null)return;
            int maximum=CombatService.PlayerHpMax(st),hp=maximum-CombatService.Injury(st);
            if(_combat!=null){maximum=_combat.PlayerHpMax;hp=_combat.PlayerHp;}
            _hudName.text=st.Player.Identity.Name+" · "+_cultivation.CultDisplay(st.Player.Cultivation,_content);
            _hudLife.text="气血 "+Math.Max(0,hp)+" / "+maximum;FillStatus(_hudLifeFill,(float)hp/maximum);
            int progress=DailyActionService.CultProgress(st);_hudCult.text="修为 "+progress+" / "+DailyActionService.CultNeed;FillStatus(_hudCultFill,(float)progress/DailyActionService.CultNeed);
            var time=st.World.Time;_topText.text=time.Year+"年"+time.Month+"月"+time.Day+"日  ·  "+LocName(st.Player.Location);
            int stone;st.Player.Resources.TryGetValue("spiritStone",out stone);
            _hudResources.text="行动 "+DailyActionService.ApLeft(st)+" / "+DailyActionService.ApPerDay+"   灵石 "+stone;
        }
        private void ConfigureReferenceSurface()
        {
            if(_activitySurface==null)return;
            bool battle=_mode==UiMode.Combat,npc=_mode==UiMode.NpcList;
            var frame=(RectTransform)_functionalWindow.transform.GetChild(0);
            float width=battle?1780:npc?1420:1180,height=battle?940:npc?880:930;
            Stretch(frame,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-width/2,-height/2-22),new Vector2(width/2,height/2-22));
            frame.GetComponent<Image>().color=battle?new Color(.025f,.055f,.068f,1):Paper;
            frame.GetComponent<GuofengPanelSkin>().SetDark(battle);
            frame.GetComponent<GuofengPanelSkin>().SetOpacity(npc?.76f:1);
            _activitySurface.Panel.GetComponent<GuofengPanelSkin>().SetDark(battle);
            LayText(_activitySurface.Title.rectTransform,48,54,30,-30);
            var headerRule=frame.Find("WindowTitleRule");
            if(headerRule!=null){headerRule.gameObject.SetActive(!battle);Stretch((RectTransform)headerRule,new Vector2(0,1),new Vector2(1,1),new Vector2(26,-126),new Vector2(-26,-124));}
            var close=frame.Find("CloseFunctional");if(close!=null)close.gameObject.SetActive(!battle);
            foreach(var text in new[]{_activitySurface.Stage,_activitySurface.Title,_activitySurface.Reaction,_activitySurface.Body,_activitySurface.Dice,_activitySurface.Feedback,_activitySurface.Result})text.gameObject.SetActive(!battle&&!npc);
            var reading=_activitySurface.Body.GetComponentInParent<GuofengScrollText>(true);
            if(reading!=null)reading.gameObject.SetActive(!battle&&!npc);
            if(_presentationStage!=null)_presentationStage.SetActive(battle);
            Canvas.ForceUpdateCanvases();
        }
        private void RenderReferenceCombat(GameState st)
        {
            var c=_combat;if(c==null){_mode=UiMode.Free;RefreshEventArea();return;}
            var host=_optionHost;
            var scene=MakeImage(host,"BattleLandscape",Color.white);scene.sprite=ArtSprite("BattleTurn02/bg_"+st.Player.Location);scene.raycastTarget=false;
            Stretch(scene.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var tint=MakeImage(host,"BattleShade",new Color(.025f,.05f,.07f,.10f));tint.raycastTarget=false;Stretch(tint.rectTransform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var controller=new GameObject("BattleTurnController");controller.transform.SetParent(host,false);
            _battleTurnView=controller.AddComponent<BattleTurnView>();
            _battleTurnView.Initialize((RectTransform)host,"hero_"+PlayerPortraitIndex(),c.EnemyId,ArtSprite,PlaySfx,_font,c.DefendingThisRound,CombatService.EnemyIntent(c,true)=="防御");
            var round=MusicText(host,"BattleRound",c.Over?(c.Outcome=="win"?"获胜":c.Outcome=="flee"?"脱战":"落败"):"第 "+(c.Round+1)+" 回合",32,700,22,360,52);round.alignment=TextAnchor.MiddleCenter;round.color=Gold;
            Text enemyHp;var enemyFill=StatusBar(host,"EnemyLife",1180,35,510,30,new Color(.72f,.22f,.16f),out enemyHp);enemyHp.text=c.EnemyName+" · 气血 "+Math.Max(0,c.EnemyHp)+" / "+c.EnemyHpMax;FillStatus(enemyFill,(float)c.EnemyHp/c.EnemyHpMax);
            Text heroHp;var heroFill=StatusBar(host,"BattleHeroLife",45,858,510,32,new Color(.72f,.22f,.16f),out heroHp);heroHp.text=st.Player.Identity.Name+" · 气血 "+Math.Max(0,c.PlayerHp)+" / "+c.PlayerHpMax;FillStatus(heroFill,(float)c.PlayerHp/c.PlayerHpMax);
            _battleTurnView.BindBars(heroHp,heroFill,enemyHp,enemyFill,st.Player.Identity.Name,c.EnemyName,c.PlayerHpMax,c.EnemyHpMax);
            MusicText(host,"EnemyIntent",c.Over?"战斗已结束": "敌人意图 · "+CombatService.EnemyIntent(c,true),23,1410,83,280,36).color=Ivory;
            if(c.AtkDown>0 || c.DefUpTurns>0 || c.BleedTurns>0 || c.FierceReady)
                MusicText(host,"BattleEffects","负伤 "+c.AtkDown+"  · 凝罡 "+c.DefUpTurns+"  · 敌流血 "+c.BleedTurns+(c.FierceReady?"  · 蓄势":""),20,45,26,640,40).color=Ivory;
            var log=MakePanel(host,"BattleLog",new Color(.025f,.07f,.08f,.82f));Stretch(log,new Vector2(0,1),new Vector2(0,1),new Vector2(26,-190),new Vector2(626,-85));
            var report=new StringBuilder();var lines=string.Join("\n",c.Log).Split('\n');for(int i=Math.Max(0,lines.Length-3);i<lines.Length;i++)report.AppendLine(lines[i]);
            log.gameObject.AddComponent<RectMask2D>();
            MusicText(log,"RecentBattleReport",report.ToString(),18,16,10,595,88).color=Ivory;
            if(c.Over){CombatCommand("离开战场","结算并返回",0,OnCombatFinish,true);return;}
            if(_combatSkillOpen)
            {
                int index=0;string[] ids={CombatService.SkillSword,CombatService.SkillQi,CombatService.SkillFierce,CombatService.SkillGuard};string[] labels={"剑气斩","导引术","罡牛劲","凝罡守御"};
                for(int i=0;i<ids.Length;i++){if(!CombatService.CanUseSkill(c,ids[i]))continue;string id=ids[i];CombatCommand(labels[i],c.SkillsUsed.Contains(id)?"本场已用":"本场一次",index++,()=>{_combatSkillOpen=false;OnCombatAct(id);},!c.SkillsUsed.Contains(id));}
                CombatCommand("返回","基础招式",index,()=>{_combatSkillOpen=false;RefreshEventArea();},true);
            }
            else
            {
                CombatCommand("攻击","断剑 · 普攻",0,()=>OnCombatAct("attack"),true);CombatCommand("防御","守势 · 本回合",1,()=>OnCombatAct("defend"),true);
                CombatCommand("技能","查看流派招式",2,()=>{_combatSkillOpen=true;RefreshEventArea();},true);CombatCommand("撤退","d20 + 神识 ≥ 12",3,()=>OnCombatAct("flee"),true);
            }
        }
        private void CombatCommand(string title,string hint,int index,Action action,bool enabled)
        {
            var button=MakeButton(_optionHost,"Opt_"+title,title+"\n<size=18>"+hint+"</size>",29,action,enabled);
            Stretch(button.GetComponent<RectTransform>(),new Vector2(0,0),new Vector2(0,0),new Vector2(765+index*225,30),new Vector2(975+index*225,198));
            button.GetComponent<Image>().color=enabled?Jade:new Color(.23f,.25f,.24f);
            button.GetComponent<Button>().interactable=enabled&&!_battleVisualBusy;
        }
        private void RenderReferenceNpc(GameState st)
        {
            NpcState npc;if(string.IsNullOrEmpty(_curNpcId)||!st.Npcs.TryGetValue(_curNpcId,out npc)){CloseFunctional();OpenPeers();return;}
            var host=_optionHost;
            MusicText(host,"NpcHeading","同门 · "+npc.Identity.Name,31,35,20,900,50);
            var portrait=MakeImage(host,"NpcPortrait",Color.white);
            portrait.sprite=ArtSprite("av_"+_curNpcId+"_dialogue");portrait.preserveAspect=true;
            Stretch(portrait.rectTransform,new Vector2(1,0),new Vector2(1,1),new Vector2(-415,74),new Vector2(-35,-102));
            MusicText(host,"NpcPortraitName",npc.Identity.Name,29,1005,95,270,45).alignment=TextAnchor.MiddleCenter;
            var events=_npcEventSvc.AvailableEvents(st,_curNpcId,_content);int index=0;
            foreach(var ev in events)
            {
                string id=ev.Id;int col=index%2,row=index/2;
                var button=MakeButton(host,"Opt_"+ev.Title,ev.Title,24,()=>OnPickNpcEvent(id));
                Stretch(button.GetComponent<RectTransform>(),new Vector2(0,1),new Vector2(0,1),new Vector2(40+col*438,-160-row*90-68),new Vector2(450+col*438,-160-row*90));index++;
            }
            if(events.Count==0)MusicText(host,"NpcEmpty","此刻暂无新的交谈。",23,40,180,820,70);
            var dossier=BuildNpcDossier(npc,_curNpcId);if(_curNpcId=="sun7")dossier+="\n"+ExpeditionNpcReply(st);
            dossier+="\n"+LivingWorldService.Reply(st,_curNpcId,_content);
            if(LivingWorldService.Enabled(st)&&(_curNpcId=="sun7"||_curNpcId=="liqing"||_curNpcId=="zhouyan"))
            {
                string person=_curNpcId=="sun7"?"sun":_curNpcId=="liqing"?"li":"zhou";
                MusicButton(host,"LivingNpcStory","近况与安排",40,458,330,()=>OpenLivingWorld(person));
            }
            var dossierText=MusicText(host,"NpcDossier",dossier,23,40,548,850,214);
            ScrollText(dossierText,(RectTransform)host,"NpcDossierViewport",40,548,850,214);
            var back=MakeButton(host,"Opt_返回同门","返回场景",23,CloseFunctional);
            Stretch(back.GetComponent<RectTransform>(),Vector2.zero,Vector2.zero,new Vector2(40,24),new Vector2(350,80));
        }
        // 单帧攻击立绘：主角左前右后侧，敌人右后左前侧；不镜像、不随行动换帧。
        private void BattleAttackView(Transform parent,CombatState combat)
        {
            if(_presentationStage!=null)_presentationStage.SetActive(false);
            BattleAttackImage(parent,"BattleEnemyPortrait","BattleAttack01/"+combat.EnemyId,690,480,460,420);
            BattleAttackImage(parent,"BattleHeroPortrait","BattleAttack01/hero_"+PlayerPortraitIndex(),80,670,920,620);
        }
        private void BattleAttackImage(Transform parent,string name,string resource,float x,float bottom,float maxWidth,float height)
        {
            var sprite=ArtSprite(resource);
            if(sprite==null){Debug.LogError("战斗攻击立绘缺失："+resource);return;}
            float width=height*sprite.rect.width/sprite.rect.height;
            if(width>maxWidth){height*=maxWidth/width;width=maxWidth;}
            var image=MakeImage(parent,name,Color.white);image.sprite=sprite;
            image.preserveAspect=true;image.raycastTarget=false;
            Stretch(image.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(x,-bottom),new Vector2(x+width,-bottom+height));
        }
        private void ModelView(Transform parent,bool portrait)
        {
            EnsurePresentationModels();_presentationStage.SetActive(true);
            _heroModel.gameObject.SetActive(!portrait);_enemyModel.gameObject.SetActive(true);
            if(portrait)
            {
                _enemyModel.localPosition=Vector3.zero;_enemyModel.localRotation=Quaternion.Euler(0,180,0);_enemyModel.localScale=Vector3.one;
                _presentationCamera.transform.localPosition=new Vector3(0,1.5f,-5.3f);
                _presentationCamera.transform.LookAt(_presentationStage.transform.position+new Vector3(0,1.12f,0));
                _presentationCamera.fieldOfView=34;_presentationCamera.aspect=1f;
            }
            else
            {
                // 参考图：主角右后侧、敌人左前侧；主角在左前（更大更低），敌人在右后（更小更高）。
                _heroModel.localPosition=new Vector3(-2.0f,0,-1.5f);_heroModel.localRotation=Quaternion.Euler(0,55,0);_heroModel.localScale=Vector3.one;
                _enemyModel.localPosition=new Vector3(2.3f,0,1.6f);_enemyModel.localRotation=Quaternion.Euler(0,235,0);_enemyModel.localScale=Vector3.one;
                _presentationCamera.transform.localPosition=new Vector3(0,2.15f,-7.6f);
                _presentationCamera.transform.LookAt(_presentationStage.transform.position+new Vector3(0,1.85f,0));
                _presentationCamera.fieldOfView=38;_presentationCamera.aspect=1700f/640f;
            }
            _presentationCamera.Render();
            var go=new GameObject("CharacterModelView",typeof(RectTransform),typeof(RawImage));go.transform.SetParent(parent,false);var raw=go.GetComponent<RawImage>();raw.texture=_presentationTexture;raw.raycastTarget=false;
            if(portrait)Stretch((RectTransform)go.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            else Stretch((RectTransform)go.transform,new Vector2(0,1),new Vector2(1,1),new Vector2(20,-720),new Vector2(-20,-90));
        }
        private void EnsurePresentationModels()
        {
            if(_presentationStage!=null)return;
            _presentationStage=new GameObject("ReferenceCharacterStage");_presentationStage.transform.position=new Vector3(1000,1000,1000);
            _heroMaterial=ModelMaterial(new Color(.16f,.43f,.47f));_enemyMaterial=ModelMaterial(new Color(.78f,.73f,.60f));_skinMaterial=ModelMaterial(new Color(.83f,.66f,.51f));_darkMaterial=ModelMaterial(new Color(.10f,.13f,.15f));
            _heroModel=BuildSimpleFighter("HeroModel",_heroMaterial);_enemyModel=BuildSimpleFighter("OpponentModel",_enemyMaterial);
            var cameraGo=new GameObject("CharacterRenderCamera",typeof(Camera));cameraGo.transform.SetParent(_presentationStage.transform,false);_presentationCamera=cameraGo.GetComponent<Camera>();_presentationCamera.enabled=false;_presentationCamera.clearFlags=CameraClearFlags.SolidColor;_presentationCamera.backgroundColor=Color.clear;_presentationCamera.cullingMask=1<<30;_presentationCamera.nearClipPlane=.1f;_presentationCamera.farClipPlane=40;
            _presentationTexture=new RenderTexture(1200,800,24,RenderTextureFormat.ARGB32);_presentationTexture.Create();_presentationCamera.targetTexture=_presentationTexture;
        }
        private Material ModelMaterial(Color color){var template=Resources.Load<Material>("ReferenceModelMaterial");var shader=template!=null?template.shader:Shader.Find("Unlit/Color");if(shader==null)shader=Shader.Find("Sprites/Default");var material=new Material(shader);material.color=color;return material;}
        private static Sprite _circleSprite;
        // 运行时生成圆形贴图，用于 NPC 立绘的圆形遮罩与外环（不依赖外部美术资源）。
        private static Sprite CircleSprite()
        {
            if(_circleSprite!=null)return _circleSprite;
            const int size=128;var texture=new Texture2D(size,size,TextureFormat.ARGB32,false);
            var pixels=new Color[size*size];float radius=size*.5f;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=x+.5f-radius,dy=y+.5f-radius;
                float alpha=Mathf.Clamp01(radius-Mathf.Sqrt(dx*dx+dy*dy));
                pixels[y*size+x]=new Color(1f,1f,1f,alpha);
            }
            texture.SetPixels(pixels);texture.Apply();texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
            _circleSprite=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100f);
            return _circleSprite;
        }
        private Transform BuildSimpleFighter(string name,Material robe)
        {
            var root=new GameObject(name).transform;root.SetParent(_presentationStage.transform,false);
            ModelPart(root,"Robe",PrimitiveType.Capsule,new Vector3(0,1.10f,0),new Vector3(.68f,.70f,.48f),robe);
            ModelPart(root,"Head",PrimitiveType.Sphere,new Vector3(0,2.02f,0),new Vector3(.43f,.48f,.43f),_skinMaterial);
            ModelPart(root,"Hair",PrimitiveType.Sphere,new Vector3(0,2.22f,.04f),new Vector3(.45f,.24f,.46f),_darkMaterial);
            ModelPart(root,"Topknot",PrimitiveType.Sphere,new Vector3(0,2.39f,.10f),new Vector3(.19f,.20f,.19f),_darkMaterial);
            ModelPart(root,"Face",PrimitiveType.Cube,new Vector3(0,2.02f,.215f),new Vector3(.24f,.055f,.02f),_darkMaterial);
            ModelPart(root,"LeftLeg",PrimitiveType.Capsule,new Vector3(-.23f,.40f,.08f),new Vector3(.24f,.43f,.24f),robe).localRotation=Quaternion.Euler(0,0,-12);
            ModelPart(root,"RightLeg",PrimitiveType.Capsule,new Vector3(.23f,.40f,-.08f),new Vector3(.24f,.43f,.24f),robe).localRotation=Quaternion.Euler(0,0,12);
            ModelPart(root,"LeftSleeve",PrimitiveType.Capsule,new Vector3(-.52f,1.35f,.10f),new Vector3(.25f,.43f,.25f),robe).localRotation=Quaternion.Euler(-30,0,-65);
            ModelPart(root,"RightSleeve",PrimitiveType.Capsule,new Vector3(.49f,1.32f,.22f),new Vector3(.25f,.43f,.25f),robe).localRotation=Quaternion.Euler(35,0,65);
            ModelPart(root,"Sword",PrimitiveType.Cube,new Vector3(.57f,1.42f,.62f),new Vector3(.07f,.07f,1.25f),_darkMaterial).localRotation=Quaternion.Euler(0,-25,-15);
            ModelPart(root,"Belt",PrimitiveType.Cube,new Vector3(0,1.02f,0),new Vector3(.66f,.10f,.50f),_darkMaterial);
            return root;
        }
        private Transform ModelPart(Transform root,string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
        {var part=GameObject.CreatePrimitive(type);part.name=name;part.layer=30;part.transform.SetParent(root,false);part.transform.localPosition=position;part.transform.localScale=scale;part.GetComponent<Renderer>().sharedMaterial=material;var collider=part.GetComponent<Collider>();if(collider!=null)Destroy(collider);return part.transform;}
        private void OnDestroy()
        {
            if(_presentationStage!=null)Destroy(_presentationStage);
            if(_presentationTexture!=null){_presentationTexture.Release();Destroy(_presentationTexture);}
            foreach(var material in new[]{_heroMaterial,_enemyMaterial,_skinMaterial,_darkMaterial})if(material!=null)Destroy(material);
        }
    }
}

