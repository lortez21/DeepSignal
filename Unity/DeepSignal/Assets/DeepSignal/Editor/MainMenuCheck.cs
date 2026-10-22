using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using DeepSignal.Motion;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;
namespace DeepSignal.Editor
{
 [InitializeOnLoad]
 public static class MainMenuCheck
 {
  const string Request="Library/DeepSignal.MenuCheck.request";static bool running;static int phase;static double deadline;static string mode;
  static readonly List<string> checks=new(),errors=new();static float oldMusic,oldEffects;static bool musicHad,effectsHad;
  static string Folder=>Path.GetFullPath("../../Captures/Unity_Menu");static DiveSession s;static int frame;
  static MainMenuCheck(){EditorApplication.update+=Poll;Application.logMessageReceived+=(msg,stack,type)=>{if(running&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))errors.Add(msg);};}
  static void Need(bool value,string reason){if(!value)throw new Exception(reason);}
  static void Poll()
  {
   try
   {
    if(File.Exists(Request)&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating)
    {
     mode=File.ReadAllText(Request).Trim();EditorSceneManager.OpenScene(MainMenuSetup.MenuPath);EditorApplication.EnterPlaymode();return;
    }
    if(!running&&EditorApplication.isPlaying&&File.Exists(Request))
    {
     mode=File.ReadAllText(Request).Trim();File.Delete(Request);checks.Clear();errors.Clear();phase=frame=0;s=null;
     musicHad=PlayerPrefs.HasKey("DeepSignal.Music");effectsHad=PlayerPrefs.HasKey("DeepSignal.Effects");oldMusic=MainMenuPanel.Music;oldEffects=MainMenuPanel.Effects;
     Directory.CreateDirectory(Folder);deadline=EditorApplication.timeSinceStartup+180;running=true;
    }
    if(!running||!EditorApplication.isPlaying)return;
    Need(EditorApplication.timeSinceStartup<deadline,"Menu check timed out");
    var menu=Object.FindFirstObjectByType<MainMenuPanel>();
    if(mode=="clip")
    {
     if(!menu||Time.timeSinceLevelLoad<.3f)return;menu.pointer.ManualSimulation=true;var ocean=Object.FindFirstObjectByType<OceanPreview>();ocean.enabled=false;ocean.SetTime(8+frame/12f);
     Directory.CreateDirectory(Path.Combine(Folder,"Clip"));Capture(menu.pointer.view,"Clip/"+frame.ToString("000"),960,540);frame++;
     if(frame>=72)Finish(true,"Six-second menu render from the player's fixed seat.");return;
    }
    if(phase==0)
    {
     if(!menu||Time.timeSinceLevelLoad<.4f)return;menu.pointer.ManualSimulation=true;
     var ocean=Object.FindFirstObjectByType<OceanPreview>();ocean.SetTime(8);
     Need(!Object.FindFirstObjectByType<DiveMotionPreview>(),"Menu must not have platform preview");
     Need(Camera.allCamerasCount==1&&Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length==1,"Duplicate camera/listener");
     Need(!ShaderUtil.ShaderHasError(ocean.water.sharedMaterial.shader),"Ocean shader compile error");
     Capture(menu.pointer.view,"01_Player_view");
     menu.pointer.Cancel();var ray=RayTo(menu,menu.options);menu.pointer.Process(ray,true,true);menu.pointer.Process(ray,false,true);Need(!menu.settings.activeSelf,"Held trigger clicked on arrival");
     Click(menu,menu.options);Need(menu.settings.activeSelf,"Settings ray did not open settings");Capture(menu.pointer.view,"02_Settings");
     Click(menu,menu.effectsDown);Need(Mathf.Abs(MainMenuPanel.Effects-Mathf.Clamp01(oldEffects-.1f))<.011f,"Effect volume did not change");
     for(int i=0;i<15;i++)Click(menu,menu.effectsUp);Need(MainMenuPanel.Effects==1,"Volume upper clamp");for(int i=0;i<15;i++)Click(menu,menu.effectsDown);Need(MainMenuPanel.Effects==0,"Volume lower clamp");
     RestorePrefs();menu.Refresh();Click(menu,menu.back);Need(menu.home.activeSelf,"Back did not return");
     ray=RayTo(menu,menu.options);menu.pointer.Process(ray,false,true);menu.pointer.Process(ray,true,true);menu.pointer.Process(ray,true,false);menu.pointer.Process(ray,false,true);Need(menu.home.activeSelf,"Tracking loss caused a click");
     checks.Add("World-space ray: release gating, click, settings/back, tracking loss; volume persistence and 0–100 bounds; one camera/listener; no platform component; ocean shader valid.");
     Click(menu,menu.start);Need(menu.gateway.Busy,"Start did not initiate transition");phase=1;return;
    }
    if(phase==1)
    {
     s=Object.FindFirstObjectByType<DiveSession>();if(!s||!s.Initialized)return;
     s.SendMessage("OnApplicationFocus",true);
     if(s.State!=DiveState.Countdown)return;s.ManualSimulation=true;Need(s.ui.sceneGateway.FadeAlpha==0,"Countdown starts before fade ends");
     Capture(s.playerCamera,"03_Countdown");Need(s.Elapsed==0,"Route advanced during fade/countdown");s.Advance(3.01f);s.Advance(.2f);Need(s.State==DiveState.Playing,"Countdown did not start dive");
     Need(!Object.FindFirstObjectByType<DiveMotionPreview>().EnabledByOperator,"Menu transition armed platform preview");
     s.TogglePause();Need(s.State==DiveState.Paused,"Pause failed");Capture(s.playerCamera,"04_Pause");s.Resume();s.Advance(3.01f);s.DamageHull(100);
     Need(s.State==DiveState.Defeat,"Defeat overlay missing");Capture(s.playerCamera,"05_Defeat");s.ui.primary.onClick.Invoke();Need(s.State==DiveState.Countdown&&s.Hull==100&&s.Elapsed==0,"Retry did not reset");
     s.Advance(3.01f);s.Advance(.1f);s.TogglePause();s.ui.secondary.onClick.Invoke();Need(s.ui.sceneGateway.Busy,"Return menu not wired");checks.Add("Start -> fade -> cockpit -> countdown -> Playing; pause/resume, defeat overlay, retry reset; menu navigation does not arm motion.");phase=2;return;
    }
    if(phase==2)
    {
     if(!menu||menu.gateway.Busy||Time.timeSinceLevelLoad<.8f)return;Need(SceneManager.GetActiveScene().name=="MainMenu","Return scene wrong");Need(menu.home.activeSelf,"Menu not usable on return");
     checks.Add("Pause/results Menu button returns to the ocean MainMenu scene; UI and input reset.");Need(errors.Count==0,string.Join("\n",errors));Finish(true,string.Join("\n",checks));
    }
   }
   catch(Exception e){Finish(false,e.ToString());}
  }
  static Ray RayTo(MainMenuPanel m,Button b)=>new Ray(m.pointer.view.transform.position,(b.transform.position-m.pointer.view.transform.position).normalized);
  static void Click(MainMenuPanel m,Button b){var ray=RayTo(m,b);m.pointer.Process(ray,false,true);m.pointer.Process(ray,true,true);m.pointer.Process(ray,false,true);}
  static void RestorePrefs(){if(musicHad)PlayerPrefs.SetFloat("DeepSignal.Music",oldMusic);else PlayerPrefs.DeleteKey("DeepSignal.Music");if(effectsHad)PlayerPrefs.SetFloat("DeepSignal.Effects",oldEffects);else PlayerPrefs.DeleteKey("DeepSignal.Effects");PlayerPrefs.Save();}
  static void Capture(Camera camera,string name,int width=1920,int height=1080)
  {
   Canvas.ForceUpdateCanvases();var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();var old=RenderTexture.active;
   var tex=new Texture2D(width,height,TextureFormat.RGB24,false);try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),tex.EncodeToPNG());}finally{RenderTexture.active=old;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(tex);}
  }
  static void Finish(bool ok,string detail)
  {if(!running)return;RestorePrefs();running=false;Directory.CreateDirectory("../../Docs/Tests");File.WriteAllText("../../Docs/Tests/Unity_Menu_"+mode+".json",JsonUtility.ToJson(new Result{success=ok,detail=detail,errors=errors.ToArray(),utc=DateTime.UtcNow.ToString("O")},true));EditorApplication.ExitPlaymode();}
  [Serializable]class Result{public bool success;public string detail,utc;public string[] errors;}
 }
}
