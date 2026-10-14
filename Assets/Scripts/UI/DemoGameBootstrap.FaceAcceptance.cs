using System;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.Save;
namespace WenxinMirror.UI
{
    public sealed partial class DemoGameBootstrap
    {
        private void FaceButton(string name)
        {foreach(var b in _faceWindow.GetComponentsInChildren<Button>())if(b.name==name){b.onClick.Invoke();return;}throw new Exception("捏脸按钮缺失："+name);}
        private bool SameAppearance(PortraitConfig a,PortraitConfig b)
        {return a.face==b.face&&a.eyes==b.eyes&&a.brows==b.brows&&a.mouth==b.mouth&&a.hair==b.hair&&a.body==b.body;}
        public string RunFaceAppearanceAcceptance()
        {
            var store=_slots;int slot=UseSlot;bool active=_hasActiveSlot;var rng=_root.Rng;
            _slots=new InMemorySlotStore();_hasActiveSlot=false;
            try
            {
                StartNewGame();OpenFaceEditor(2,true);var countRng=new FaceRng(20);_root.Rng=countRng;
                if(CanOpenGameplay)throw new Exception("捏脸页允许打开玩法面板");
                var initialDraft=new PortraitConfig{face=_faceDraft.face,eyes=_faceDraft.eyes,brows=_faceDraft.brows,mouth=_faceDraft.mouth,hair=_faceDraft.hair,body=_faceDraft.body};
                int thumbnails=0;foreach(var view in _faceContents.GetComponentsInChildren<DiyPortraitView>())
                {if(view.name=="FaceThumbnail"){thumbnails++;if(view.transform.Find("PortraitComposition")==null)throw new Exception("缩略图未使用实际组合");}}
                int expected=0;for(int group=0;group<6;group++)expected+=FaceSlotCount(group);
                if(thumbnails!=expected)throw new Exception("部件缩略图数量不完整");
                FaceButton("FaceCloseup");if(!_faceCloseup||!SameAppearance(initialDraft,_faceDraft))throw new Exception("面部放大改变外观配置");
                FaceButton("FaceHalfView");if(_faceCloseup||!SameAppearance(initialDraft,_faceDraft))throw new Exception("半身视图改变外观配置");
                if(countRng.Calls!=0||_slots.Has(2))throw new Exception("预览视图耗骰或写档");
                for(int group=0;group<6;group++)for(int index=0;index<FaceSlotCount(group);index++)FaceButton("Face_"+group+"_"+index);
                var markerBefore=_faceInterfaces;FaceButton("FaceInterfaces");
                
                if(_facePreview.InterfacesVisible==markerBefore)throw new Exception("接口按钮未切换标记预览");
                FaceButton("FaceInterfaces");if(_faceInterfaces!=markerBefore)throw new Exception("接口按钮未恢复预览");
                if(countRng.Calls!=0||_slots.Has(2)||_root.State.Player.Flags.ContainsKey("appearance.body"))throw new Exception("预览耗骰或确认前写档");
                var selected=new PortraitConfig{face=_faceDraft.face,eyes=_faceDraft.eyes,brows=_faceDraft.brows,mouth=_faceDraft.mouth,hair=_faceDraft.hair,body=_faceDraft.body};
                FaceButton("FaceConfirm");if(!_creationWindow.activeSelf||!SameAppearance(selected,_pendingAppearance))throw new Exception("确认外观未转入创建");
                _creationName.text="外观验证";CommitCreation();if(!SameAppearance(selected,PlayerAppearance())||!_slots.Has(2)||_pendingAppearance!=null)throw new Exception("新档未应用外观");
                var sig=_playerPortraitSig;StartNewGame();LoadSlot(2);if(!SameAppearance(selected,PlayerAppearance())||_playerPortraitSig!=sig)throw new Exception("读档外观或头像不同");
                CompleteQuestionnaireForTest();PersistQuestionnaire();string before=_slots.Get(2);OpenAttributes();
                // 封存路线只验调试入口；正式人物页由 RunPortraitAcceptance 验证。
                OpenFaceEditorForPlayer();
                if(!_faceWindow.activeSelf)throw new Exception("捏脸调试入口未接通");
                FaceButton("Face_5_0");FaceButton("FaceBack");if(!SameAppearance(selected,PlayerAppearance())||_slots.Get(2)!=before)throw new Exception("取消修改误写外观");
                OpenFaceEditorForPlayer();FaceButton("Face_5_0");FaceButton("FaceConfirm");if(PlayerAppearance().body!=0||_slots.Get(2)==before)throw new Exception("确认修改未保存");
                LoadSlot(2);if(PlayerAppearance().body!=0)throw new Exception("修改后读档衣装丢失");
                before=_slots.Get(2);OpenFaceEditor(3,true);FaceButton("Face_5_1");HandlePanelEscape();if(_faceWindow.activeSelf||_slots.Has(3)||_slots.Get(2)!=before||_pendingAppearance!=null)throw new Exception("取消新建改变档位");
                // Old saves contain no appearance.* keys: default must be renderable without migration.
                StartNewGame();var old=PlayerAppearance();if(old.body!=0||old.face!=0)throw new Exception("旧档默认外观错误");
                for(int body=0;body<4;body++)foreach(var registered in _playerPortraits){registered.View.ConfigureParts(0,0,0,0,0,body,registered.Avatar);if(registered.View.transform.Find("PortraitComposition/body"+body)==null)throw new Exception("实际头像衣装未绘制");}
                Debug.Log("[捏脸外观验收] PASS：六类真实部件按钮、预览零骰/零写档、确认转创建、外观应用与读档一致、人物页入口、修改确认自动保存、两种取消、旧档默认、四衣装头像接线");return null;
            }
            catch(Exception e){return e.ToString();}
            finally{_pendingAppearance=null;_faceOnConfirm=null;_creation=null;CloseDetails();StartNewGame();_slots=store;UseSlot=slot;_hasActiveSlot=active;_root.Rng=rng;}
        }
    }
}

