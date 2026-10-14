using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using WenxinMirror.UI;

namespace WenxinMirror.EditorTools
{
    // Review captures use the actual Canvas and portrait renderer, without real save writes.
    public static class PortraitPolishReview
    {
        public static void Show(string page)
        {
            var boot=UnityEngine.Object.FindFirstObjectByType<DemoGameBootstrap>();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(DemoGameBootstrap).GetField("_acceptanceSession",flags).SetValue(boot,true);
            typeof(DemoGameBootstrap).GetMethod("PrepareInterfacePreview",flags).Invoke(boot,new object[]{page});
            Canvas.ForceUpdateCanvases();
        }
        public static void Capture(string path)
        {
            var camera=Camera.main;
            var target=new RenderTexture(1280,800,24);
            var active=RenderTexture.active;var previous=camera.targetTexture;
            var canvases=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes=new RenderMode[canvases.Length];var cameras=new Camera[canvases.Length];var distances=new float[canvases.Length];
            var pixels=new Texture2D(1280,800,TextureFormat.RGB24,false);
            try
            {
                target.Create();camera.targetTexture=target;
                for(int i=0;i<canvases.Length;i++)
                {
                    modes[i]=canvases[i].renderMode;cameras[i]=canvases[i].worldCamera;distances[i]=canvases[i].planeDistance;
                    if(modes[i]==RenderMode.ScreenSpaceOverlay)
                    {canvases[i].renderMode=RenderMode.ScreenSpaceCamera;canvases[i].worldCamera=camera;canvases[i].planeDistance=camera.nearClipPlane+1;}
                }
                Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1280,800),0,0);pixels.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=previous;RenderTexture.active=active;
                for(int i=0;i<canvases.Length;i++){canvases[i].renderMode=modes[i];canvases[i].worldCamera=cameras[i];canvases[i].planeDistance=distances[i];}
                target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(pixels);Canvas.ForceUpdateCanvases();
            }
        }
        public static string ReviewGeometryAndControls()
        {
            var boot=UnityEngine.Object.FindFirstObjectByType<DemoGameBootstrap>();
            var error=boot.RunFaceAppearanceAcceptance();
            if(error!=null)throw new InvalidOperationException(error);
            return PortraitInterfaces.Audit();
        }
    }
}
