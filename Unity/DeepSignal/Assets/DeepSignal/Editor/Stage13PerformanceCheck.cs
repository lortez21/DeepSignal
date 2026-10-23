using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using DeepSignal.Gameplay;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DeepSignal.Editor
{
    // Editor-only diagnostic. Never builds a player or enables physical motion.
    [InitializeOnLoad]
    public static class Stage13PerformanceCheck
    {
        const string Request="Library/DeepSignal.Stage13Check.request";
        static bool running, background;
        static int phase, lastFrame;
        static int cycle, resetRenderers=-1, resetAudio=-1, resetObjects=-1;
        static double deadline, ready;
        static string label;
        static Report report;
        static bool allocationCounterAvailable;
        static ProfilerRecorder playerLoop;
        static readonly List<double> timings=new();
        static readonly List<int> batches=new(), triangles=new();
        static Stage13PerformanceCheck(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            try
            {
                if(File.Exists(Request)&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating)
                {
                    if(SceneManager.GetActiveScene().isDirty)throw new Exception("Save current scene before diagnostics.");
                    EditorSceneManager.OpenScene(MainMenuSetup.MenuPath);EditorApplication.EnterPlaymode();return;
                }
                if(!running&&File.Exists(Request)&&EditorApplication.isPlaying)
                {
                    label=File.ReadAllText(Request).Trim();File.Delete(Request);running=true;phase=0;cycle=0;resetRenderers=resetAudio=resetObjects=-1;
                    background=Application.runInBackground;Application.runInBackground=true;EditorApplication.isPaused=false;
                    report=new Report{utc=DateTime.UtcNow.ToString("o"),label=label,unity=Application.unityVersion,gpu=SystemInfo.graphicsDeviceName,cpu=SystemInfo.processorType};
                    long before=GC.GetAllocatedBytesForCurrentThread();var allocationProbe=new byte[4096];
                    allocationCounterAvailable=GC.GetAllocatedBytesForCurrentThread()>before;GC.KeepAlive(allocationProbe);
                    report.allocationCounterAvailable=allocationCounterAvailable;
                    deadline=EditorApplication.timeSinceStartup+180;
                    playerLoop=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"PlayerLoop",1);
                }
                if(!running||!EditorApplication.isPlaying)return;
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Performance diagnostic timed out");
                if(phase==0)
                {
                    var m=Object.FindFirstObjectByType<MainMenuPanel>();if(!m||Time.timeSinceLevelLoad<1)return;
                    m.pointer.ManualSimulation=true;m.pointer.SendMessage("OnApplicationFocus",true);
                    var p=m.options.transform.position;var ray=new Ray(m.pointer.view.transform.position,(p-m.pointer.view.transform.position).normalized);
                    report.metrics.Add(Measure("Menu hover, stationary ray",()=>m.pointer.Process(ray,false,true)));
                    report.metrics.Add(Measure("Menu cancel, no hovered button",()=>m.pointer.Cancel()));
                    BeginFrames();phase=1;
                }
                else if(phase==1&&Frames())
                {Snapshot("MainMenu");SceneManager.LoadScene("Dive");phase=2;}
                else if(phase==2)
                {
                    var s=Object.FindFirstObjectByType<DiveSession>();if(!s||!s.Initialized||Time.timeSinceLevelLoad<1)return;
                    s.ManualSimulation=true;s.SendMessage("OnApplicationFocus",true);s.BeginAttempt();s.Advance(3);
                    CheckHitCounts(s);
                    s.ReturnToPreparation();s.BeginAttempt();s.Advance(3);
                    report.metrics.Add(Measure("HUD unchanged",()=>s.ui.Refresh()));
                    report.metrics.Add(Measure("HUD + route advance, 90 Hz",()=>s.Advance(1f/90),900));
                    s.TogglePause();var p=s.ui.ActivePrimary.transform.position;var ray=new Ray(s.playerCamera.transform.position,(p-s.playerCamera.transform.position).normalized);
                    report.metrics.Add(Measure("Pause hover, stationary ray",()=>s.ui.ProcessRay(ray,false,true)));
                    report.metrics.Add(Measure("Dive pointer cancel, no hovered button",()=>s.ui.CancelPointer()));
                    s.Resume();s.Advance(3);
                    // Advance without damaging the hull; the current last wave is the stress snapshot.
                    while(s.Elapsed<433)
                    {foreach(var e in s.Enemies.ToArray())if(e.IsAttacker)e.TakeHit(1000);s.Advance(Mathf.Min(.1f,433-s.Elapsed));}
                    s.Advance(7);
                    if(s.Enemies.Count(e=>e.IsAttacker)!=3)throw new Exception("Stress snapshot must contain exactly three attackers");
                    BeginFrames();phase=3;
                }
                else if(phase==3&&Frames())
                {
                    Snapshot("Dive, three attackers");Capture();Object.FindFirstObjectByType<DiveSession>().ReturnToPreparation();
                    ready=EditorApplication.timeSinceStartup+.3;phase=4;
                }
                else if(phase==4&&EditorApplication.timeSinceStartup>=ready)
                {
                    var s=Object.FindFirstObjectByType<DiveSession>();
                    if(s.Enemies.Count!=0||s.runtimeCreatures.childCount!=0||s.Elapsed!=0||s.Score!=0||s.Hull!=100)throw new Exception("Retry failed to clear attempt data");
                    int audio=Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length;
                    int renderers=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length;
                    int objects=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length;
                    if(resetAudio<0){resetAudio=audio;resetRenderers=renderers;resetObjects=objects;}
                    else if(audio!=resetAudio||renderers!=resetRenderers||objects!=resetObjects)throw new Exception("Retry accumulated scene objects: "+audio+"/"+renderers+"/"+objects);
                    report.retryChecks.Add("Reset "+cycle+": "+objects+" transforms, "+renderers+" renderers, "+audio+" audio sources; no enemies, elapsed/score reset.");
                    if(cycle==3){s.BeginAttempt();s.Advance(3);phase=5;return;}
                    s.BeginAttempt();s.Advance(3);
                    while(s.State==DiveState.Playing)
                    {foreach(var e in s.Enemies.ToArray())if(e.IsAttacker)e.TakeHit(1000);s.Advance(.25f);}
                    if(s.State!=DiveState.Victory||s.Spawned!=DiveSession.Waves.Length||s.Kills!=DiveSession.Waves.Length||s.PeakAttackers>3)throw new Exception("Full route failed");
                    s.BeginAttempt();s.Advance(3);s.DamageHull(100);
                    if(s.State!=DiveState.Defeat)throw new Exception("Defeat failed");
                    s.BeginAttempt();s.Advance(3);s.TogglePause();s.ReturnToPreparation();
                    cycle++;ready=EditorApplication.timeSinceStartup+.3;
                }
                else if(phase==5)
                {
                    var s=Object.FindFirstObjectByType<DiveSession>();
                    for(int i=0;i<100&&s.IsRunning;i++)
                    {
                        s.Advance(.02f);Physics.SyncTransforms();
                        var targets=s.Enemies.Where(e=>e.CanBeHit).OrderBy(e=>Vector3.Distance(e.transform.position,s.ship.position)).ToArray();
                        Fire(s,s.leftGun,targets.FirstOrDefault());Fire(s,s.rightGun,targets.LastOrDefault());
                    }
                    if(s.IsRunning)return;
                    if(s.State!=DiveState.Victory||s.Spawned!=58||s.Kills!=58||s.PeakAttackers>3)throw new Exception("Real turret-cast route failed: "+s.State+" kills="+s.Kills+" hull="+s.Hull);
                    report.retryChecks.Add("Actual turret casts with ideal automated aim: 480s, "+s.Kills+" kills, hull "+s.Hull+", score "+s.Score+", shots "+s.leftGun.Shots+"/"+s.rightGun.Shots+", hits "+s.leftGun.Hits+"/"+s.rightGun.Hits+". This does not measure human difficulty.");
                    s.BeginAttempt();s.Advance(3);phase=6;
                }
                else if(phase==6)
                {
                    var s=Object.FindFirstObjectByType<DiveSession>();
                    for(int i=0;i<200&&s.IsRunning;i++)s.Advance(.05f);
                    if(s.IsRunning)return;
                    if(s.State!=DiveState.Defeat||s.Hull!=0)throw new Exception("No-fire run did not lose");
                    report.retryChecks.Add("No-fire defeat: "+s.Elapsed.ToString("F2")+" seconds, "+s.HullImpacts+" hull impacts. Terminal fire disabled: "+(!s.leftGun.TryFire()&&!s.rightGun.TryFire()));
                    Finish(null);
                }
            }
            catch(Exception e){if(File.Exists(Request))File.Delete(Request);Finish(e.ToString());}
        }
        static void Fire(DiveSession s,DiveTurret gun,DiveEnemy target)
        {
            var point=target?target.AimPoint:s.ship.TransformPoint(new Vector3(0,1.5f,30));
            gun.Tick(.02f,point,target!=null,true);
        }
        static void Capture()
        {
            var s=Object.FindFirstObjectByType<DiveSession>();
            // Real runtime scene, after timing samples; bring the three enemies into their approach.
            for(int i=0;i<240;i++){s.Advance(.02f);foreach(var e in s.Enemies)if(e.animator)e.animator.Update(.02f);}
            Canvas.ForceUpdateCanvases();
            var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();
            var old=RenderTexture.active;var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try
            {
                RenderPipeline.SubmitRenderRequest(s.playerCamera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();
                Directory.CreateDirectory("../../Captures/Unity_Stage13");File.WriteAllBytes("../../Captures/Unity_Stage13/Combat.png",tex.EncodeToPNG());
            }
            finally{RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);}
        }
        static void CheckHitCounts(DiveSession s)
        {
            foreach(bool hunter in new[]{false,true})
            {
                var e=Object.Instantiate(hunter?s.hunterPrefab:s.rammerPrefab,s.runtimeCreatures);e.Initialize(s,0);
                e.transform.SetPositionAndRotation(s.ship.TransformPoint(new Vector3(0,1.8f,12)),s.ship.rotation*Quaternion.Euler(0,180,0));
                int expected=hunter?2:5;
                for(int hit=1;hit<=expected;hit++)
                {
                    var gun=hit%2==0?s.rightGun:s.leftGun;gun.Tick(.26f,e.AimPoint,false,true);gun.Aim(e.AimPoint,1);Physics.SyncTransforms();
                    if(!gun.TryFire()||e.Health!=(expected-hit)*10)throw new Exception("Incorrect real hit count for "+e.kind+" at "+hit+": "+e.Health);
                }
                if(e.CanBeHit||e.hitShape.enabled)throw new Exception("Defeated collider remains active");
                Object.Destroy(e.gameObject);
            }
            report.retryChecks.Add("Actual independent gun casts: Rammer dies on hit 5, Hunter on hit 2; damage 10 per hit, defeated colliders disabled.");
        }
        static Metric Measure(string name,Action action,int count=2000)
        {
            for(int i=0;i<32;i++)action();
            var timer=new Stopwatch();long allocated=GC.GetAllocatedBytesForCurrentThread();timer.Start();
            for(int i=0;i<count;i++)action();timer.Stop();allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
            return new Metric{name=name,iterations=count,bytesPerCall=allocationCounterAvailable?allocated/(double)count:-1,microsecondsPerCall=timer.Elapsed.TotalMilliseconds*1000/count};
        }
        static void BeginFrames(){timings.Clear();batches.Clear();triangles.Clear();ready=EditorApplication.timeSinceStartup+2;lastFrame=-1;}
        static bool Frames()
        {
            if(EditorApplication.timeSinceStartup<ready||Time.frameCount==lastFrame)return false;
            lastFrame=Time.frameCount;if(playerLoop.Valid)timings.Add(playerLoop.LastValue/1000000d);
            batches.Add(UnityEditor.UnityStats.batches);triangles.Add(UnityEditor.UnityStats.triangles);return batches.Count>=120;
        }
        static void Snapshot(string name)
        {
            var renderers=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var meshes=Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(x=>x.sharedMesh).Select(x=>x.sharedMesh)
                .Concat(Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(x=>x.sharedMesh).Select(x=>x.sharedMesh)).Distinct().ToArray();
            report.scenes.Add(new SnapshotData{name=name,frames=batches.Count,playerLoopAvailable=playerLoop.Valid,playerLoopMedianMs=Percentile(timings,.5),playerLoopP95Ms=Percentile(timings,.95),
                medianBatches=Percentile(batches.Select(x=>(double)x).ToList(),.5),medianTriangles=Percentile(triangles.Select(x=>(double)x).ToList(),.5),
                activeRenderers=renderers.Length,uniqueMeshes=meshes.Length,uniqueMeshVertices=meshes.Sum(x=>x.vertexCount),
                lights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length,particles=Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Sum(x=>x.particleCount),
                audioSources=Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length});
        }
        static double Percentile(List<double> values,double fraction){if(values.Count==0)return -1;values.Sort();return values[Math.Min(values.Count-1,(int)(values.Count*fraction))];}
        static void Finish(string error)
        {
            report??=new Report();report.success=error==null;report.error=error;
            Directory.CreateDirectory("../../Docs/Tests");File.WriteAllText("../../Docs/Tests/Stage13_"+(label??"error")+".json",JsonUtility.ToJson(report,true));
            playerLoop.Dispose();Application.runInBackground=background;running=false;if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        [Serializable] class Metric{public string name;public int iterations;public double bytesPerCall,microsecondsPerCall;}
        [Serializable] class SnapshotData{public string name;public int frames,activeRenderers,uniqueMeshes,uniqueMeshVertices,lights,particles,audioSources;public bool playerLoopAvailable;public double playerLoopMedianMs,playerLoopP95Ms,medianBatches,medianTriangles;}
        [Serializable] class Report{public bool success,allocationCounterAvailable;public string label,utc,unity,gpu,cpu,error;public string limitation="Editor desktop view. Fixed-pose render snapshots and isolated method measurements; not headset FPS or a player build benchmark. bytesPerCall=-1 means allocation counter unavailable.";public List<Metric> metrics=new();public List<SnapshotData> scenes=new();public List<string> retryChecks=new();}
    }
}
