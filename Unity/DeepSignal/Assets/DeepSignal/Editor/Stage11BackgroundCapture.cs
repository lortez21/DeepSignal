using System;
using System.IO;
using DeepSignal.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class Stage11BackgroundCapture
    {
        static Stage11BackgroundCapture(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            const string request="Library/DeepSignal.DesignBackgrounds.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(request);string old=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            try
            {
                Directory.CreateDirectory("../../Captures/Stage11_Design");
                foreach(string path in new[]{MainMenuSetup.MenuPath,MainMenuSetup.DivePath})
                {
                    EditorSceneManager.OpenScene(path);
                    foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))canvas.enabled=false;
                    var ocean=Object.FindFirstObjectByType<OceanPreview>();if(ocean)ocean.SetTime(8);
                    Capture(Camera.main,ocean?"Ocean_background":"Cockpit_background");
                }
                File.WriteAllText("Logs/Stage11_Backgrounds.json","{\"success\":true,\"uiHiddenForCaptureOnly\":true}");
            }
            catch(Exception e){Debug.LogException(e);}
            finally{EditorSceneManager.OpenScene(string.IsNullOrEmpty(old)?MainMenuSetup.MenuPath:old);}
        }
        static void Capture(Camera camera,string name)
        {
            const int width=1440,height=900;var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
            var old=RenderTexture.active;var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
            try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes("../../Captures/Stage11_Design/"+name+".png",tex.EncodeToPNG());}
            finally{RenderTexture.active=old;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(tex);}
        }
    }
}
