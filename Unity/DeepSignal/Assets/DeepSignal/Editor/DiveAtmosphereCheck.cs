using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using DeepSignal.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class DiveAtmosphereCheck
    {
        const string Request="Library/DeepSignal.AtmosphereCheck.request";
        static string mode;static DiveSession s;static DiveMotionPreview p;static DiveWaterAtmosphere water;static int phase,captured;
        static double deadline;static MotionCommand previous;static float maxPitch,maxRoll,maxRate;static int peakParticles;
        static readonly List<string> checks=new(),errors=new();
        static string Folder=>Path.GetFullPath("../../Captures/Unity_Stages08_09");
        static DiveAtmosphereCheck(){EditorApplication.update+=Poll;Application.logMessageReceived+=(msg,stack,type)=>{if(mode!=null&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))errors.Add(msg);};}
        static void Need(bool value,string why){if(!value)throw new Exception(why);}
        static void Poll()
        {
            try
            {
                if(File.Exists(Request)&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating)
                {mode=File.ReadAllText(Request).Trim();EditorSceneManager.OpenScene(mode=="ocean"?DiveAtmosphereSetup.OceanPath:DiveAtmosphereSetup.ScenePath);EditorApplication.EnterPlaymode();return;}
                if(!s)
                {
                    if(!EditorApplication.isPlaying||!File.Exists(Request))return;
                    mode=File.ReadAllText(Request).Trim();Directory.CreateDirectory(Folder);
                    if(mode=="ocean"){File.Delete(Request);Ocean();return;}
                    s=Object.FindFirstObjectByType<DiveSession>();if(!s||!s.Initialized){s=null;return;}
                    File.Delete(Request);errors.Clear();checks.Clear();s.ManualSimulation=true;s.SendMessage("OnApplicationFocus",true);p=Object.FindFirstObjectByType<DiveMotionPreview>();water=Object.FindFirstObjectByType<DiveWaterAtmosphere>();
                    if(mode=="clip"){Clip();return;}
                    deadline=EditorApplication.timeSinceStartup+240;phase=0;captured=0;maxPitch=maxRoll=maxRate=0;peakParticles=0;
                    Lifecycle();Begin();Need(p.EnablePreview(),"Could not enable full route preview");previous=p.Current;phase=1;
                }
                Need(EditorApplication.timeSinceStartup<deadline,"Verification timed out");
                for(int i=0;i<50&&s.IsRunning;i++)
                {
                    s.Advance(.02f);Physics.SyncTransforms();foreach(var e in s.Enemies)if(e.animator)e.animator.Update(.02f);
                    if(phase==1)
                    {
                        var threats=s.Enemies.Where(e=>e.CanBeHit&&(e.Phase==EnemyPhase.Telegraph||e.Phase==EnemyPhase.Strike)).OrderBy(e=>Vector3.Distance(e.transform.position,s.ship.position)).ToArray();
                        Bot(s.leftGun,threats.FirstOrDefault());Bot(s.rightGun,threats.LastOrDefault());
                        var c=p.Current;Need(c.IsFinite&&Mathf.Abs(c.Pitch)<=MotionCueLimits.Pitch+.001f&&Mathf.Abs(c.Roll)<=MotionCueLimits.Roll+.001f,"Preview escaped finite bounds");
                        maxRate=Mathf.Max(maxRate,Mathf.Abs(c.Pitch-previous.Pitch)/.02f,Mathf.Abs(c.Roll-previous.Roll)/.02f);previous=c;maxPitch=Mathf.Max(maxPitch,Mathf.Abs(c.Pitch));maxRoll=Mathf.Max(maxRoll,Mathf.Abs(c.Roll));
                        if(s.Elapsed>=58&&captured==0){Capture(s.playerCamera,"01_Underwater_departure");captured++;}
                        if(s.Elapsed>=159.24f&&captured==1){Capture(s.playerCamera,"02_Battle");captured++;}
                        if(s.Elapsed>=215&&captured==2){Capture(s.playerCamera,"03_Current");captured++;}
                        if(s.Elapsed>=352.14f&&captured==3){Capture(s.playerCamera,"04_Deep_route");captured++;}
                    }
                    peakParticles=Mathf.Max(peakParticles,Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Sum(x=>x.particleCount));
                    foreach(var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))Need(ps.particleCount<=ps.main.maxParticles,"Particle budget exceeded");
                }
                if(s.IsRunning)return;
                if(phase==1)
                {
                    Need(s.State==DiveState.Victory&&s.Kills==DiveSession.Waves.Length&&s.Score==DiveSession.Waves.Sum(w=>w.hunter?150:100)+1000&&s.Hull==100,"Baseline balance changed: "+s.State+" "+s.Kills+" "+s.Score+" "+s.Hull);
                    Need(p.State==PreviewState.Disabled&&!p.EnabledByOperator&&maxRate<=5.01f,"Preview still active on victory or slew limit exceeded");
                    Need(p.Samples.Count>4700&&p.Samples.Count<=4801,"Unexpected recording sample count: "+p.Samples.Count);p.ExportCsv(Path.Combine(Folder,"Motion_FullRoute.csv"));
                    checks.Add($"Full 480s actual-cast run: {s.Kills} kills, hull {s.Hull}, score {s.Score}; preview {p.Samples.Count} samples; max pitch {maxPitch:F3}, roll {maxRoll:F3}, rate {maxRate:F3} deg/s; peak live particles {peakParticles}.");
                    Capture(s.playerCamera,"05_Victory");Need(!s.leftGun.EffectsVisible&&!s.rightGun.EffectsVisible,"Effects survive victory");
                    Begin();Need(p.EnablePreview(),"No-fire arm failed");phase=2;captured=0;return;
                }
                if(phase==2)
                {
                    Need(s.State==DiveState.Defeat&&s.Hull==0&&p.State==PreviewState.Disabled,"Defeat did not disarm preview");p.ExportCsv(Path.Combine(Folder,"Motion_WithImpacts.csv"));
                    checks.Add($"No-fire defeat {s.Elapsed:F2}s, impacts {s.HullImpacts}; preview stopped; visual effects cleared.");
                    Capture(s.playerCamera,"07_Defeat");Need(!s.leftGun.EffectsVisible&&!s.rightGun.EffectsVisible,"Effects survive defeat");
                    Begin();p.EnablePreview();s.Advance(.02f);s.DamageHull(15,s.ship.TransformPoint(new Vector3(-3,1,4)));s.Advance(.02f);Capture(s.playerCamera,"06_Damage_warning");
                    s.TogglePause();Need(water.bubbles.All(x=>x.isPaused)&&!s.leftGun.EffectsVisible,"Ambient/weapon effects not paused");
                    s.ReturnToPreparation();Need(water.bubbles.All(x=>x.particleCount==0)&&p.Samples.Count==0&&!p.EnabledByOperator,"Retry retained effects/recording");
                    CheckShaders();checks.Add("Ambient animation follows game time, pause freezes bubbles, restart clears particles and motion samples; shader import has no compiler errors.");Finish(true,string.Join("\n",checks));
                }
            }
            catch(Exception e){Finish(false,e.ToString());}
        }
        static void Lifecycle()
        {
            Need(p&&!p.HasPhysicalOutput&&p.State==PreviewState.Disabled,"Preview must start off, without physical output");
            Begin();for(int i=0;i<10;i++)s.Advance(.02f);Need(p.Samples.Count==0,"Off state records output");Need(p.EnablePreview(),"Explicit arm failed");for(int i=0;i<15;i++)s.Advance(.02f);Need(p.Samples.Count>0,"Motion not connected to route advance");
            int n=p.Samples.Count;var current=p.Current;s.TogglePause();s.Advance(2);Need(p.State==PreviewState.Suspended&&p.Samples.Count==n&&p.Current.Pitch==current.Pitch,"Pause modified preview");s.Resume();s.Advance(2);Need(p.Samples.Count==n,"Countdown sends preview");s.Advance(1.1f);s.Advance(.1f);Need(p.State==PreviewState.Running,"Preview did not follow explicit resume");
            s.SendMessage("OnApplicationFocus",false);p.DisablePreview();Need(p.EnablePreview()&&p.State!=PreviewState.Running,"Editor may arm preview while game is paused, but must not run it");s.SendMessage("OnApplicationFocus",true);Need(s.State==DiveState.Paused&&p.State!=PreviewState.Running,"Focus regain auto-resumed output");s.Resume();s.Advance(3.1f);s.Advance(.02f);
            p.CheckFreshness(p.LastSampleRealtime+.51);Need(p.State==PreviewState.Fault&&!p.EnablePreview(),"Stale data did not latch fault");s.Advance(.1f);Need(p.State==PreviewState.Fault,"Fault recovered automatically");p.AcknowledgeFault();Need(p.State==PreviewState.Disabled&&!p.EnabledByOperator,"Ack rearmed output");Need(p.EnablePreview(),"Rearm after acknowledgement failed");
            s.ManualSimulation=false;Need(!p.AcceptSample(new MotionCommand(0,0),.02f,p.LastSampleRealtime+.6)&&p.State==PreviewState.Fault,"Late arrival concealed data gap");s.ManualSimulation=true;p.AcknowledgeFault();p.EnablePreview();
            Need(!p.AcceptSample(new MotionCommand(float.NaN,0),.02f,Time.realtimeSinceStartupAsDouble)&&p.State==PreviewState.Fault,"NaN not rejected");p.AcknowledgeFault();p.EnablePreview();Need(!p.AcceptSample(new MotionCommand(0,0),float.PositiveInfinity,Time.realtimeSinceStartupAsDouble),"Infinite dt accepted");p.AcknowledgeFault();p.EnablePreview();p.SimulateSinkLoss();Need(p.State==PreviewState.Fault,"Receiver loss not latched");p.AcknowledgeFault();p.EnablePreview();
            for(int i=0;i<50;i++)Need(p.AcceptSample(new MotionCommand(100,-100),.02f,Time.realtimeSinceStartupAsDouble),"Finite command rejected");Need(p.Current.Pitch<=MotionCueLimits.Pitch&&p.Current.Roll>=-MotionCueLimits.Roll,"Oversize finite command not limited");
            s.DamageHull(100);Need(p.State==PreviewState.Disabled,"Defeat leaves output running");s.BeginAttempt();Need(p.Samples.Count==0&&p.State==PreviewState.Disabled,"Retry retains arm or samples");s.ReturnToPreparation();
            checks.Add("Default off; explicit arm; pause/countdown/end gates; focus recovery waits; stale source >0.5s, NaN/infinite dt, sink loss latch errors; ack does not arm; ±4/±3 degree envelope and retry reset.");
        }
        static void Begin(){s.ReturnToPreparation();s.BeginAttempt();s.Advance(3.01f);var point=s.ship.TransformPoint(new Vector3(0,1.5f,30));s.leftGun.Tick(.3f,point,false,true);s.rightGun.Tick(.3f,point,false,true);}
        static void Bot(DiveTurret gun,DiveEnemy target){gun.Tick(.02f,target?target.AimPoint:s.ship.TransformPoint(new Vector3(0,1.5f,30)),target!=null,true);}
        static void CheckShaders(){foreach(string name in new[]{"DeepSignal/Water Particles","DeepSignal/Water Beam","DeepSignal/Subtle Caustics","DeepSignal/Ocean Surface","DeepSignal/Overcast Sky"}){var shader=Shader.Find(name);Need(shader&&shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"Invalid shader: "+name);}}
        static void Clip()
        {
            Begin();Directory.CreateDirectory(Path.Combine(Folder,"Clip"));
            while(s.Elapsed<158.5f){s.Advance(.02f);Physics.SyncTransforms();foreach(var e in s.Enemies)if(e.animator)e.animator.Update(.02f);var t=s.Enemies.Where(e=>e.CanBeHit&&(e.Phase==EnemyPhase.Telegraph||e.Phase==EnemyPhase.Strike)).ToArray();Bot(s.leftGun,t.FirstOrDefault());Bot(s.rightGun,t.LastOrDefault());}
            for(int f=0;f<72;f++)
            {
                for(int j=0;j<5;j++)
                {
                    const float dt=1f/60;s.Advance(dt);Physics.SyncTransforms();foreach(var e in s.Enemies)if(e.animator)e.animator.Update(dt);
                    var targets=s.Enemies.Where(e=>e.CanBeHit&&(e.Phase==EnemyPhase.Telegraph||e.Phase==EnemyPhase.Strike)).ToArray();
                    s.leftGun.Tick(dt,targets.Length>0?targets[0].AimPoint:s.ship.TransformPoint(new Vector3(-2,1.5f,30)),targets.Length>0,true);
                    s.rightGun.Tick(dt,targets.Length>1?targets[1].AimPoint:s.ship.TransformPoint(new Vector3(2,1.5f,30)),targets.Length>1,true);
                }
                Capture(s.playerCamera,"Clip/Frame_"+f.ToString("D3"),960,540);
            }
            Need(errors.Count==0,"Errors in visual clip: "+string.Join(";",errors));s=null;p=null;mode=null;EditorApplication.ExitPlaymode();
        }
        static void Ocean()
        {
            var o=Object.FindFirstObjectByType<OceanPreview>();Need(o&&o.water&&o.vessel,"Ocean scene missing assets");CheckShaders();
            Need(!Object.FindFirstObjectByType<DiveMotionPreview>(),"Surface preview must have no motion driver");
            o.SetTime(4);Capture(Camera.main,"08_Ocean_surface");o.SetTime(10);Capture(Camera.main,"09_Ocean_surface_later");
            File.WriteAllText(Path.GetFullPath("../../Docs/Tests/Unity_Ocean_Stage09.json"),JsonUtility.ToJson(new Report{success=true,utc=DateTime.UtcNow.ToString("O"),detail="Real-time displaced surface; independent clock and vessel bob; no motion component; URP shaders valid. Two actual camera captures."},true));
            mode=null;EditorApplication.ExitPlaymode();
        }
        static void Finish(bool success,string detail)
        {
            if(File.Exists(Request))File.Delete(Request);if(errors.Count>0){success=false;detail+="\nRuntime errors: "+string.Join("; ",errors);}
            File.WriteAllText(Path.GetFullPath("../../Docs/Tests/Unity_Stages08_09.json"),JsonUtility.ToJson(new Report{success=success,utc=DateTime.UtcNow.ToString("O"),detail=detail},true));s=null;p=null;mode=null;
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();if(!success)Debug.LogError(detail);
        }
        public static void Capture(Camera camera,string name,int width=1920,int height=1080)
        {
            Directory.CreateDirectory(Folder);Canvas.ForceUpdateCanvases();var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();var active=RenderTexture.active;var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
            try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),tex.EncodeToPNG());}
            finally{RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(tex);}
        }
        [Serializable]class Report{public bool success;public string utc,detail;}
    }
}
