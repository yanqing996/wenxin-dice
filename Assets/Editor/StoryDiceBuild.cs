using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace WenxinMirror.EditorTools
{
    public static class StoryDiceBuild
    {
        public static void Build()
        {
            const string dir="Builds/StoryDice02_20261013";
            const string status="Logs/story-dice-build.txt";
            try
            {
                File.WriteAllText(status,"BUILDING");
                string manifest=BuildPlayerTool.PrepareWindowsBuild();
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/Demo.unity"},
                    locationPathName=dir+"/WenxinMirror.exe",target=BuildTarget.StandaloneWindows64});
                if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new Exception(report.summary.result+" errors="+report.summary.totalErrors);
                File.WriteAllText(Path.Combine(dir,"build-info.json"),manifest);
                File.Copy("Logs/source-manifest.tsv",Path.Combine(dir,"source-manifest.tsv"),true);
                File.WriteAllText(status,"PASS errors="+report.summary.totalErrors+" warnings="+report.summary.totalWarnings);
                Debug.Log("[剧情骰子构建] PASS "+Path.GetFullPath(dir));
            }
            catch(Exception e){File.WriteAllText(status,"FAIL "+e);Debug.LogException(e);}
        }
    }
}
