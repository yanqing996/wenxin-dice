using System.IO;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace WenxinMirror.EditorTools
{
    /// <summary>
    /// Windows Player 打包工具（批处理专用，非游戏系统）。
    /// 打包前：① Demo 场景加入 EditorBuildSettings；② Assets/Data 全量拷入
    /// Assets/StreamingAssets/Data（Player 运行时 dataPath/Data 不存在时回退读取）。
    /// 命令行（-quit 由本脚本 Exit 完成，勿带）：
    ///   Unity.exe -batchmode -projectPath "D:\Unity6_Migration"
    ///     -executeMethod WenxinMirror.EditorTools.BuildPlayerTool.BuildWindows
    ///     -logFile &lt;日志路径&gt;
    /// 退出码：0=BUILD SUCCEEDED，1=失败。
    /// </summary>
    public static class BuildPlayerTool
    {
        private const string ScenePath = "Assets/Scenes/Demo.unity";
        private const string OutputDir = "Builds/WenxinMirror";

        public static void BuildWindows()
        {
            string manifest = PrepareWindowsBuild();

            // 3. 打包（Windows x86_64）
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputDir + "/WenxinMirror.exe",
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)StandaloneBuildSubtarget.Player
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.LogError("[打包] BUILD FAILED：" + report.summary.result
                    + " errors=" + report.summary.totalErrors);
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[打包] BUILD SUCCEEDED：size=" + report.summary.totalSize
                + " errors=" + report.summary.totalErrors
                + " warnings=" + report.summary.totalWarnings
                + " → " + Path.GetFullPath(OutputDir + "/WenxinMirror.exe"));
            File.WriteAllText(Path.Combine(OutputDir,"build-info.json"),manifest);
            File.Copy("Logs/source-manifest.tsv",Path.Combine(OutputDir,"source-manifest.tsv"),true);
            EditorApplication.Exit(0);
        }

        public static string PrepareWindowsBuild()
        {
            PlayerSettings.bundleVersion = "0.5.2-ui-focus.20261014";
            // 1. 场景进 Build 列表（幂等）
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                Debug.Log("[打包] Demo 场景已加入 EditorBuildSettings");
            }

            // 2. 数据表 → StreamingAssets（构建内含；每次重新拷贝保证最新）
            CopyDataToStreamingAssets();
            string manifest = CreateSourceManifest();
            File.WriteAllText("Assets/StreamingAssets/build-info.json", manifest);
            AssetDatabase.Refresh();

            return manifest;
        }

        [Serializable] private sealed class BuildIdentity
        {
            public string version,unity,createdUtc,sourceSha256;
        }
        private static string HashFile(string path)
        {
            using(var sha=SHA256.Create())using(var stream=File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
        }
        private static string CreateSourceManifest()
        {
            var files=new List<string>();
            foreach(string folder in new[]{"Assets/Scripts","Assets/Editor","Assets/Data","Assets/Resources","Assets/Scenes","ProjectSettings","Packages"})
                if(Directory.Exists(folder))files.AddRange(Directory.GetFiles(folder,"*",SearchOption.AllDirectories));
            var lines=files.Select(p=>p.Replace('\\','/')).OrderBy(p=>p,StringComparer.Ordinal)
                .Select(p=>HashFile(p)+"\t"+p).ToArray();
            string listing=string.Join("\n",lines)+"\n";
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/source-manifest.tsv",listing,new UTF8Encoding(false));
            string hash;
            using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(listing))).Replace("-","").ToLowerInvariant();
            return JsonUtility.ToJson(new BuildIdentity{version=PlayerSettings.bundleVersion,unity=Application.unityVersion,createdUtc=DateTime.UtcNow.ToString("o"),sourceSha256=hash},true);
        }

        private static void CopyDataToStreamingAssets()
        {
            string srcRoot = "Assets/Data";
            string dstRoot = "Assets/StreamingAssets/Data";
            // Keep existing .meta files and GUIDs when refreshing runtime JSON data.
            Directory.CreateDirectory(dstRoot);
            CopyAll(new DirectoryInfo(srcRoot), new DirectoryInfo(dstRoot));
            AssetDatabase.Refresh();
            Debug.Log("[打包] Assets/Data → Assets/StreamingAssets/Data 拷贝完成");
        }

        private static void CopyAll(DirectoryInfo src, DirectoryInfo dst)
        {
            foreach (FileInfo f in src.GetFiles())
                if (f.Extension == ".json")
                    f.CopyTo(Path.Combine(dst.FullName, f.Name), true);
            foreach (DirectoryInfo d in src.GetDirectories())
                CopyAll(d, dst.CreateSubdirectory(d.Name));
        }
    }
}
