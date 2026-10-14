using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using WenxinMirror.UI;
namespace WenxinMirror.EditorTools
{
    public sealed class PortraitInterfaceWorkbench : EditorWindow
    {
        private PortraitInterfaceCatalog _draft;private int _selected;private Vector2 _scroll;private string _result="尚未检查";
        private const string AssetPath="Assets/Resources/Art/Appearance/Portrait/portrait_interfaces.json";
        [MenuItem("Tools/问心骰/立绘接口工作台")]
        public static void Open() { GetWindow<PortraitInterfaceWorkbench>("立绘接口工作台"); }
        private void OnEnable() { Load(); }
        private void Load() { _draft=JsonUtility.FromJson<PortraitInterfaceCatalog>(File.ReadAllText(Path.Combine(Application.dataPath,"Resources/Art/Appearance/Portrait/portrait_interfaces.json"))); }
        private void Anchor(string title,PortraitAnchor p)
        {
            EditorGUILayout.LabelField(title,EditorStyles.boldLabel);
            p.x=EditorGUILayout.FloatField("X（画布向右）",p.x);p.y=EditorGUILayout.FloatField("Y（画布向下）",p.y);
            p.angle=EditorGUILayout.FloatField("接口方向角",p.angle);p.width=EditorGUILayout.FloatField("连接宽度（0不检查）",p.width);
        }
        private void OnGUI()
        {
            if(_draft==null)return;
            EditorGUILayout.HelpBox("先标定相邻部位，再绘制变体。标记预览在游戏捏脸页→查看接口。当前为二维标定母版，几何通过不等于视觉认可。",MessageType.Info);
            string[] names=new string[_draft.parts.Length];for(int i=0;i<names.Length;i++)names[i]=_draft.parts[i].id;
            _selected=EditorGUILayout.Popup("部件",_selected,names);var p=_draft.parts[_selected];
            _scroll=EditorGUILayout.BeginScrollView(_scroll);
            p.template=EditorGUILayout.TextField("模板族",p.template);EditorGUILayout.LabelField("连接到",p.parent+" / "+p.socket);
            Anchor("部件连接口",p.plug);
            foreach(var a in p.sockets)Anchor("接收槽："+a.name,a);
            foreach(var a in p.regions){EditorGUILayout.LabelField("可用区域："+a.name,EditorStyles.boldLabel);a.x=EditorGUILayout.FloatField("左 X",a.x);a.y=EditorGUILayout.FloatField("上 Y",a.y);a.w=EditorGUILayout.FloatField("宽",a.w);a.h=EditorGUILayout.FloatField("高",a.h);}
            EditorGUILayout.EndScrollView();EditorGUILayout.LabelField(_result,EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("检查128种组合（不保存）"))Check();
            if(GUILayout.Button("检查并保存接口数据"))
            {
                if(Check()) { string path=Path.Combine(Application.dataPath,"Resources/Art/Appearance/Portrait/portrait_interfaces.json");File.Copy(path,path+".previous",true);File.WriteAllText(path,JsonUtility.ToJson(_draft,true));AssetDatabase.ImportAsset(AssetPath);PortraitInterfaces.Reload();_result+=" 已保存；重新打开捏脸应用。"; }
            }
            if(GUILayout.Button("重新载入，放弃未保存改动"))Load();
        }
        private bool Check() { try{_result=PortraitInterfaces.AuditCatalog(_draft);return true;}catch(Exception e){_result=e.Message;return false;} }
    }
}
