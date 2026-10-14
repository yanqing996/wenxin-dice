using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WenxinMirror.EditorTools
{
    public static class NarrativeBuild
    {
        public static void Build()
        {
            const string dir="Builds/Narrative01_20261013";
            File.WriteAllText("Logs/narrative-build.txt","BUILDING");
            string manifest=BuildPlayerTool.PrepareWindowsBuild();
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/Demo.unity"},locationPathName=dir+"/WenxinMirror.exe",target=BuildTarget.StandaloneWindows64});
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Narrative build: "+report.summary.result);
            File.WriteAllText(Path.Combine(dir,"build-info.json"),manifest);
            File.Copy("Logs/source-manifest.tsv",Path.Combine(dir,"source-manifest.tsv"),true);
            File.WriteAllText("Logs/narrative-build.txt","PASS errors="+report.summary.totalErrors+" warnings="+report.summary.totalWarnings);
            Debug.Log("[任务对话构建] PASS "+dir);
        }
    }
}
