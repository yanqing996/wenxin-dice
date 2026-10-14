using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using WenxinMirror.UI;

namespace WenxinMirror.EditorTools
{
    /// <summary>
    /// Demo 场景一键搭建器（编辑器工具，非游戏系统）。
    /// 菜单「人格引擎 Demo/搭建 Demo 场景」：新建场景（含主相机）
    /// → 创建 GameBootstrap 物体并挂载 DemoGameBootstrap（运行时自建全部 UI）→ 保存场景。
    /// 兜底路径：即使不使用本工具，手动建空物体挂 DemoGameBootstrap 同样可玩。
    /// </summary>
    public static class DemoSceneBuilder
    {
        private const string SceneDir = "Assets/Scenes";
        private const string ScenePath = SceneDir + "/Demo.unity";

        [MenuItem("人格引擎 Demo/搭建 Demo 场景")]
        public static void BuildDemoScene()
        {
            if (!Directory.Exists(SceneDir)) Directory.CreateDirectory(SceneDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var go = new GameObject("GameBootstrap");
            go.AddComponent<DemoGameBootstrap>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log("[人格引擎 Demo] 场景已搭建并保存：" + ScenePath
                + "。点击 Play 即可进入游戏。");
            EditorUtility.DisplayDialog("人格引擎 Demo",
                "Demo 场景已搭建完成：\n" + ScenePath + "\n\n点击 Play 即可开始游戏。", "好");
        }

        [MenuItem("人格引擎 Demo/打开 Demo 场景")]
        public static void OpenDemoScene()
        {
            if (File.Exists(ScenePath))
                EditorSceneManager.OpenScene(ScenePath);
            else
            {
                EditorUtility.DisplayDialog("人格引擎 Demo",
                    "尚未找到 Demo 场景，请先执行「搭建 Demo 场景」。", "好");
            }
        }
    }
}
