using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Bhaptics.SDK2;
using DeepSignal.Gameplay;
using DeepSignal.Hardware;
using DeepSignal.Motion;
using FutuRIFT;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class HardwareIntegrationCheck
    {
        const string Request="Library/DeepSignal.HardwareCheck.request";
        const string Active="Library/DeepSignal.HardwareTest.active";
        const string ReviewDate="20261117_recovery";
        static bool running,oldBackground;
        static double deadline;
        static int phase;
        static readonly List<string> checks=new();
        static readonly List<string> errors=new();
        static HardwareIntegrationCheck(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            try
            {
                if(File.Exists(Request) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
                {
                    Need(!SceneManager.GetActiveScene().isDirty,"Current scene has unsaved changes");
                    File.WriteAllText(Active,"No native haptics and no chair output during automated tests");
                    EditorSceneManager.OpenScene(MainMenuSetup.MenuPath);EditorApplication.EnterPlaymode();return;
                }
                if(!running && File.Exists(Request) && EditorApplication.isPlaying)
                {
                    File.Delete(Request);running=true;phase=0;checks.Clear();errors.Clear();
                    Application.logMessageReceived+=Log;
                    oldBackground=Application.runInBackground;Application.runInBackground=true;
                    deadline=EditorApplication.timeSinceStartup+100;
                    CheckConfiguration();CheckRouter();CheckLoopback();CheckGuardedTransport();
                    var h=DiveHardware.Current;
                    Need(h && h.Recording!=null && !h.Haptics.Armed,"No automatic native output");
                    Need(!h.Chair.Armed && !h.Chair.Configured && !h.Chair.Arm(),"Recording test cannot create physical output");
                    Need(Object.FindObjectsByType<DiveHardware>(FindObjectsSortMode.None).Length==1,"Exactly one service");
                    checks.Add("MainMenu: one persistent service, disarmed, recording output only.");
                    SceneManager.LoadScene("Dive");phase=1;
                }
                if(!running || !EditorApplication.isPlaying)return;
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Hardware test timeout");
                if(phase==1)
                {
                    var s=Object.FindFirstObjectByType<DiveSession>();if(!s || !s.Initialized)return;
                    s.ManualSimulation=true;s.SendMessage("OnApplicationFocus",true);
                    var h=DiveHardware.Current;var r=h.Recording;
                    Need(!h.Haptics.Armed,"Scene change did not arm output");
                    h.Haptics.GloveMotors=6;h.Haptics.Arm(true);s.BeginAttempt();
                    Need(!h.Haptics.Playing,"Countdown has no tactile effects");
                    s.Advance(3);Need(h.Haptics.Playing,"Playing transition bound");
                    Need(s.leftGun.TryFire() && s.rightGun.TryFire(),"Both real turrets fire");
                    Need(r.Events.Contains("weapon_left") && r.Events.Contains("weapon_right"),"Both turret events reach router");
                    s.DamageHull(1,s.ship.position+s.ship.right);Need(r.Events.Contains("hull_impact"),"Hull event bound");
                    CheckChairBindings(s,h.Chair);
                    int n=r.Events.Count,stop=r.Stops;s.TogglePause();s.Advance(.1f);s.leftGun.TryFire();
                    Need(r.Events.Count==n && r.Stops>stop && !h.Haptics.Playing,"Pause stops and suppresses cues");
                    s.Resume();s.Advance(3);s.SendMessage("OnApplicationFocus",false);
                    Need(s.State==DiveState.Paused && !h.Haptics.Playing,"Focus loss stops cues");
                    s.SendMessage("OnApplicationFocus",true);s.Resume();s.Advance(3);
                    while(s.IsRunning)
                    {foreach(var enemy in s.Enemies.ToArray())if(enemy.IsAttacker)enemy.TakeHit(1000);s.Advance(.1f);}
                    Need(s.State==DiveState.Victory && !h.Haptics.Playing,"Victory stops cues");
                    Need(r.Events.Contains("engine_pulse") && r.Events.Contains("current_wave"),"480-second route exercises ambience and current cues");
                    s.BeginAttempt();s.Advance(3);s.DamageHull(100);
                    Need(s.State==DiveState.Defeat && !h.Haptics.Playing,"Defeat stops cues");
                    s.BeginAttempt();s.Advance(3);s.ReturnToPreparation();
                    Need(!h.Haptics.Playing && h.Haptics.CueCount==0,"Retry/preparation clears tactile schedule");
                    checks.Add("Actual game bindings: both turrets, damage, 480-second route, pause, focus loss, resume countdown, victory, defeat and retry passed.");
                    SceneManager.LoadScene("MainMenu");phase=2;
                }
                else if(phase==2)
                {
                    Need(!DiveHardware.Current.Haptics.Playing,"Return to menu stops cues");
                    Need(Object.FindObjectsByType<DiveHardware>(FindObjectsSortMode.None).Length==1,"No duplicate across scene changes");
                    checks.Add("Return to MainMenu: no active cues; service not duplicated.");
                    Need(errors.Count==0,"Unity logged errors during hardware check");Finish(true,"Software checks passed; no physical devices used.");
                }
            }
            catch(Exception e){if(!running){running=true;checks.Clear();errors.Clear();}Finish(false,e.Message);}
        }
        static void CheckConfiguration()
        {
            var settings=BhapticsSettings.Instance;
            Need(settings.AppId=="6ae898d54d27f53602ce5a0e" && settings.ApiKey.Length>0,"Configured application/key");
            Need(settings.LastDeployVersion==1 && settings.DefaultDeploy.Contains("weapon_left"),"Offline deploy embedded");
            string[] required={"weapon_left","weapon_right","hull_impact","engine_pulse","current_wave"};
            Need(settings.EventData!=null && required.All(id=>settings.EventData.Any(e=>e.key==id)),"All five published events embedded");
            var importer=(PluginImporter)AssetImporter.GetAtPath("Assets/Bhaptics/SDK2/Scripts/Core/Plugins/x86_64/bhaptics_library.dll");
            Need(importer!=null && importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64),"Windows x64 native library enabled");
            bool installed=bhaptics_library.isPlayerInstalled(); // Read only; does not launch Player or emit haptics.
            checks.Add("SDK 2.8.2 native Windows DLL loads. bHaptics Player installed here: "+installed+". Application/key and all five events, deployment v1, embedded locally.");
        }
        static void CheckRouter()
        {
            var output=new RecordingHapticOutput();var router=new HapticRouter(output);router.SetPlaying(true);
            router.Fire(true);router.Advance(.1f,205);Need(output.Events.Count==0,"Disarmed router silent");
            router.Arm(true);router.GloveMotors=6;router.Fire(true);router.Fire(true);router.Fire(false);
            Need(output.Events.Count==2,"Per-gun rate limit");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveL && p.motors.Length==6),"DK2 mapping");
            router.GloveMotors=8;router.Advance(.25f,205);router.Fire(true);
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveL && p.motors.Length==8),"DK3 mapping");
            router.Impact(90);
            Need(output.Pulses.Any(p=>p.position==HapticPosition.Head && p.motors.Length==4),"Visor mapping");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.HandL && p.motors.Length==3),"Hands mapping");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.FootR && p.motors.Length==3),"Feet mapping");
            Need(output.Pulses.All(p=>p.motors.All(v=>v>=0 && v<=100) && p.duration<=250),"Bounded finite pulses");
            int n=output.Events.Count;router.Arm(false);router.Advance(.25f,205);router.Fire(false);router.Impact(0);
            Need(output.Events.Count==n,"Disarm/dropout suppresses new output");
            router.Arm(true);router.SetPlaying(false);router.Fire(false);Need(output.Events.Count==n,"Paused router silent");
            checks.Add("Tactile routing: default-off, throttling, DK2/DK3, hands/feet/visor, bounded pulses, disarm and pause passed.");
        }
        static void CheckLoopback()
        {
            // A receiver created here owns a random loopback port. Never contacts 50505/6065 or COM.
            using var receiver=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));receiver.Client.ReceiveTimeout=1500;
            using var sender=new TestSender((IPEndPoint)receiver.Client.LocalEndPoint);
            var controller=new FutuRIFTController(sender){Pitch=1.25f,Roll=-.75f};
            sender.Connect();controller.Start();
            try
            {
                IPEndPoint from=null;byte[] packet=receiver.Receive(ref from);
                Need(MemoryPacketSink.TryDecode(packet,out var sample,out var error),"Vendor packet CRC: "+error);
                Need(Math.Abs(sample.Pitch-1.25f)<.0001f && Math.Abs(sample.Roll+.75f)<.0001f,"Loopback axes preserved");
                sender.Disconnect();controller.Stop();int count=sender.Count;Thread.Sleep(230);
                Need(sender.Count==count,"Queued timer callbacks cannot send after disconnect");
                checks.Add("FutuRIFT vendor encoder -> isolated UDP loopback -> 33-byte frame/CRC/values verified; queued sends blocked after stop. No COM/50505/6065/physical platform used.");
            }
            finally{sender.Disconnect();controller.Stop();}
        }
        static void CheckGuardedTransport()
        {
            Need(Math.Abs(FutuRiftOutput.PitchLimit-14)<.001f && Math.Abs(FutuRiftOutput.RollLimit-16)<.001f,
                "Visual candidate keeps the existing +/-14 pitch and +/-16 roll software ranges");
            Need(Math.Abs(FutuRiftOutput.DegreesPerSecond-28)<.001f,"Visual candidate declares 28 deg/s software slew cap");
            using(var standard=new FutuRiftOutput())
                Need(standard.Port==6065 && !standard.IsRunning && standard.Packets==0,"Lecture endpoint ready without a file, no stream on construction");
            using var receiver=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));receiver.Client.ReceiveTimeout=1500;
            using var output=FutuRiftOutput.CreateIsolatedReceiver(((IPEndPoint)receiver.Client.LocalEndPoint).Port);
            Need(!output.IsRunning && output.Packets==0,"Constructing transport does not start output");
            output.Begin();output.Submit(new MotionCommand(1000,1000),.1f);
            IPEndPoint from=null;byte[] bytes=receiver.Receive(ref from);
            float initialStep=FutuRiftOutput.DegreesPerSecond*.1f;
            Need(Math.Abs(initialStep-2.8f)<.001f,"28 deg/s candidate permits a 2.8-degree change per 0.1s sample");
            Need(MemoryPacketSink.TryDecode(bytes,out var sample,out _) && Math.Abs(sample.Pitch+initialStep)<.001f && Math.Abs(sample.Roll+initialStep)<.001f,"CapsuleController inverted axes and slew applied to actual UDP packet");
            for(int i=0;i<40;i++)output.Submit(new MotionCommand(1000,-1000),.1f);
            while(receiver.Available>0)receiver.Receive(ref from);
            bytes=receiver.Receive(ref from);
            Need(MemoryPacketSink.TryDecode(bytes,out sample,out _) && Math.Abs(sample.Pitch+FutuRiftOutput.PitchLimit)<.001f && Math.Abs(sample.Roll-FutuRiftOutput.RollLimit)<.001f,"Decoded packet respects game cue ceilings after inversion");
            output.End();long count=output.Packets;Thread.Sleep(220);Need(count==output.Packets,"Disarm blocks queued actual transport sends");
            output.Begin();Thread.Sleep(750);Need(!output.IsRunning && output.Fault.Contains("fresh"),"Independent timer watchdog stops stale output");
            output.Begin();bool rejected=false;try{output.Submit(new MotionCommand(float.NaN,0),.1f);}catch(ArgumentException){rejected=true;}
            Need(rejected && !output.IsRunning,"Non-finite samples stop actual transport");
            checks.Add($"Lecture endpoint 6065 configured without files; no stream before game start. Real isolated UDP packets invert both vessel axes and obey unchanged {FutuRiftOutput.PitchLimit}/{FutuRiftOutput.RollLimit}-degree clamp and candidate {FutuRiftOutput.DegreesPerSecond}-degree/s slew (first 0.1s step = {initialStep:F1} degrees); stop, stale-data watchdog and NaN rejection passed. 28deg/s is a visual candidate, unconfirmed on physical hardware; these are software checks, not installation certification.");
        }
        static void CheckChairBindings(DiveSession session,DiveChair chair)
        {
            using var receiver=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));receiver.Client.ReceiveTimeout=1500;
            session.ReturnToPreparation();chair.UseIsolatedReceiver(((IPEndPoint)receiver.Client.LocalEndPoint).Port);
            Need(chair.Configured && chair.Enabled && !chair.Armed,"Standard path is ready without file/F8");
            session.BeginAttempt();Need(!chair.Armed,"Countdown remains silent");session.Advance(3);
            Need(chair.Armed,"Start and countdown automatically start stream");session.Advance(.1f);
            IPEndPoint from=null;receiver.Receive(ref from);
            session.DamageHull(1,session.ship.position+session.ship.right);
            for(int i=0;i<16;i++)session.Advance(.05f);
            while(receiver.Available>0)receiver.Receive(ref from);
            byte[] impactPacket=receiver.Receive(ref from);
            Need(MemoryPacketSink.TryDecode(impactPacket,out var impact,out _),"Hull impact frame CRC");
            var baseCue=DiveCueMap.Evaluate(session.Elapsed,10,0,out _);
            Need(-impact.Roll>baseCue.Roll+.5f,"Real hull hit adds roll before CapsuleController output inversion");
            long count=chair.Packets;
            session.TogglePause();Need(!chair.Armed,"Actual pause disarms stream");Thread.Sleep(160);Need(chair.Packets==count,"No packets after game pause");
            session.Resume();Need(!chair.Armed,"Resume countdown silent");session.Advance(3);Need(chair.Armed,"Resume needs no F8");
            session.SendMessage("OnApplicationFocus",false);Need(!chair.Armed,"Focus loss disarms stream");
            session.SendMessage("OnApplicationFocus",true);Need(!chair.Armed,"Regaining focus alone does not restart stream");
            session.Resume();session.Advance(3);Need(chair.Armed,"Explicit Resume starts after focus loss");
            chair.SetEnabled(false);session.TogglePause();session.Resume();session.Advance(3);
            Need(!chair.Armed,"Manual OFF survives Resume");chair.SetEnabled(true);Need(chair.Armed,"Explicit ON while playing");
            Thread.Sleep(750);chair.Poll();Need(chair.Faulted && !chair.Armed && session.State==DiveState.Paused,"Stale stream latches fault and pauses the game");
            float stoppedAt=session.Elapsed;session.Advance(.1f);Need(session.Elapsed==stoppedAt && !chair.Armed,"Fault cannot silently resume gameplay or motion");
            session.Resume();Need(!chair.Armed && session.IsResuming,"Explicit timeout recovery stays silent during countdown");
            session.Advance(3);Need(chair.Armed && !chair.Faulted,"Explicit Resume recovers sample timeout after countdown");
            session.ReturnToPreparation();session.BeginAttempt();session.Advance(3);Need(chair.Armed && !chair.Faulted,"Explicit new attempt clears fault");
            session.DamageHull(100);Need(!chair.Armed,"Defeat stops stream");
            session.BeginAttempt();session.Advance(3);Need(chair.Armed,"Retry starts stream without F8");
            chair.Bind(null);Need(!chair.Armed,"Scene detach stops stream");chair.Bind(session);
            checks.Add("Actual chair game binding: no file/F8; Start/Resume/retry start after countdown; route/hull-hit alter decoded UDP; pause/focus loss/defeat/menu stop; regained focus alone stays paused; manual OFF persists; sample timeout pauses the game and needs an explicit Resume countdown.");
        }
        sealed class TestSender:ISender,IDisposable
        {
            readonly UdpClient udp=new();readonly IPEndPoint endpoint;readonly object gate=new();
            public bool IsConnected{get;private set;}public int Count{get;private set;}
            public TestSender(IPEndPoint endpoint){this.endpoint=endpoint;}
            public void Connect(){lock(gate)IsConnected=true;}
            public void Disconnect(){lock(gate)IsConnected=false;}
            public void Send(byte[] bytes){lock(gate){if(!IsConnected)return;udp.Send(bytes,bytes.Length,endpoint);Count++;}}
            public void Dispose(){Disconnect();udp.Dispose();}
        }
        static void Need(bool condition,string reason){if(!condition)throw new Exception(reason);}
        static void Log(string message,string trace,LogType type){if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)errors.Add(message);}
        static void Finish(bool success,string detail)
        {
            running=false;Application.logMessageReceived-=Log;Application.runInBackground=oldBackground;
            if(File.Exists(Request))File.Delete(Request);if(File.Exists(Active))File.Delete(Active);
            Directory.CreateDirectory("../../Docs/Tests");
            File.WriteAllText("../../Docs/Tests/Hardware_CapsuleController_"+ReviewDate+".json",JsonUtility.ToJson(new Report{success=success,detail=detail,utc=DateTime.UtcNow.ToString("O"),physicallyValidated=false,pitchLimit=FutuRiftOutput.PitchLimit,rollLimit=FutuRiftOutput.RollLimit,slewCandidate=FutuRiftOutput.DegreesPerSecond,checks=checks.ToArray(),errors=errors.ToArray()},true));
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        [Serializable]class Report{public bool success,physicallyValidated;public float pitchLimit,rollLimit,slewCandidate;public string detail,utc;public string[] checks,errors;}
    }
}
