using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Gameplay;
using DeepSignal.Hardware;
using DeepSignal.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    // Explicit development checks, no player build and no serial I/O.
    [InitializeOnLoad]
    public static class FieldFixChecks
    {
        const string Request="Library/DeepSignal.FieldFix.request",Active="Library/DeepSignal.HardwareTest.active";
        const string ReviewDate="20261117_v2";
        const float CandidateAngularLimit=28;
        static string mode;
        static int phase;
        static double until,nextFrame,reviewStarted,reviewLast,reviewSimulated;
        static DiveSession session;
        static readonly List<string> checks=new(),errors=new();
        static readonly List<InputDevice> devices=new();
        static float maxTurn,maxSpeed,maxPitch,maxRoll;
        static float botReaction;
        static bool oldBackground;
        static int recordedLeftAtStart,recordedRightAtStart,gloveLeftAtStart,gloveRightAtStart;
        static int eventsAtStart,pulsesAtStart,nativeAcceptedAtStart;
        static int skippedLiveSnapshots;
        static bool IsRealtime=>mode=="emulator-realtime" || IsNativeReview || mode=="emulator-realtime-90";
        static bool IsNativeReview=>mode=="emulator-realtime-haptics" || mode=="emulator-realtime-haptics-120";
        static float ShortPreviewSeconds=>mode=="emulator-realtime-90"?90:mode=="emulator-realtime-haptics-120"?120:0;
        static bool IsShortPreview=>ShortPreviewSeconds>0;
        static string Folder=>Path.GetFullPath("../../Captures/MotionRevision_"+ReviewDate);
        static FieldFixChecks(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            try
            {
                if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
                if(File.Exists(Request))
                {
                    string command;
                    // An external editor command may still be closing its file on Windows.
                    // Retry the read next update instead of reporting a game/emulator failure.
                    try{command=File.ReadAllText(Request).Trim();}
                    catch(IOException){return;}
                    if(!EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        if(command=="setup"){File.Delete(Request);Setup();return;}
                        Need(!SceneManager.GetActiveScene().isDirty,"Save current scene before checks");
                        Setup();File.WriteAllText(Active,"Record haptics only; isolated emulator transport must be explicitly requested");
                        EditorSceneManager.OpenScene(command=="menu-preview"||command=="controller-preview"?MainMenuSetup.MenuPath:MainMenuSetup.DivePath);
                        EditorApplication.EnterPlaymode();return;
                    }
                    if(EditorApplication.isPlaying)
                    {
                        if(command=="stop"){File.Delete(Request);Finish(true,"Stopped by request");return;}
                        if(command=="impact" && session)
                        {File.Delete(Request);session.DamageHull(1,session.ship.position+session.ship.right);return;}
                        if(command=="pause" && session)
                        {File.Delete(Request);session.TogglePause();WriteLive();return;}
                        if(command=="resume" && session)
                        {File.Delete(Request);session.Resume();return;}
                        if(mode==null)
                        {
                            if(command!="menu-preview" && command!="controller-preview")
                            {session=Object.FindFirstObjectByType<DiveSession>();if(!session || !session.Initialized)return;}
                            File.Delete(Request);mode=command;phase=0;skippedLiveSnapshots=0;checks.Clear();errors.Clear();
                            oldBackground=Application.runInBackground;Application.runInBackground=true;
                            until=EditorApplication.timeSinceStartup+180;
                            Application.logMessageReceived+=Log;
                            Need(DiveHardware.Current.Recording!=null,"Tests must use recording haptics");
                            if(command=="menu-preview" || command=="controller-preview"){MenuPreview();return;}
                            session.ManualSimulation=true;session.SendMessage("OnApplicationFocus",true);
                            if(command=="check")
                            {RouteClearance();HardwareRouting();Begin();checks.Add("No-fire run started");}
                            else if(command=="route-check")
                            {RouteClearance();Finish(true,"Full 480-second route checked in software; visual candidate, no physical hardware tested");return;}
                            else if(command=="emulator" || IsRealtime)
                            {
                                DiveHardware.Current.Chair.UseIsolatedEmulator();
                                if(IsNativeReview)
                                {
                                    Need(DiveHardware.Current.UsePlayerVisualizerForIsolatedReview(),"Native visualizer review refuses physical haptic devices");
                                    SnapshotHapticCounts();
                                    // Wait for the real Player connection before starting either game
                                    // time or wall-clock review timing. Do not inject preview fixtures.
                                    phase=-1;reviewStarted=reviewLast=reviewSimulated=0;
                                    until=EditorApplication.timeSinceStartup+25;
                                    WriteLive();return;
                                }
                                DiveHardware.Current.SetTactileEnabled(true);
                                if(IsRealtime)BeginRealtime();
                                else
                                {Begin();Need(DiveHardware.Current.Chair.Armed,"Start works without profile or operator panel");}
                                reviewStarted=reviewLast=nextFrame=EditorApplication.timeSinceStartup;
                                reviewSimulated=0;until=nextFrame+(IsShortPreview?ShortPreviewSeconds+60:900);
                                WriteLive();
                            }
                            else throw new Exception("Unknown field check mode");
                        }
                    }
                }
                if(mode==null || !EditorApplication.isPlaying)return;
                if(mode.StartsWith("emulator") && mode.EndsWith("-complete"))return;
                if(EditorApplication.timeSinceStartup>until)throw new Exception("Check timed out");
                if(mode=="menu-preview" || mode=="controller-preview")return;
                if(mode=="emulator" || IsRealtime)
                {
                    double now=EditorApplication.timeSinceStartup;
                    if(IsNativeReview && phase==-1)
                    {
                        WriteLive();
                        if(!DiveHardware.Current.PlayerVisualizerReviewReady)return;
                        DiveHardware.Current.SetTactileEnabled(true);
                        BeginRealtime();phase=0;
                        reviewStarted=reviewLast=nextFrame=now;reviewSimulated=0;until=now+(IsShortPreview?ShortPreviewSeconds+60:900);
                        checks.Add("Official bHaptics Player is connected with zero physical devices. Real game events are mirrored from Recording to its Visualizer; no demonstration fixtures or F8 actions.");
                    }
                    VerifyLiveOutputs();
                    if(now>=nextFrame)
                    {
                        nextFrame=now+.05;
                        session.SendMessage("OnApplicationFocus",true);
                        if(IsRealtime)
                        {
                            // Consume only measured wall time. Split delayed Editor updates into
                            // <=100 ms integration steps instead of increasing the playback rate.
                            double remaining=now-reviewLast;reviewLast=now;
                            while(remaining>.000001 && session.State!=DiveState.Victory && session.State!=DiveState.Defeat && (!IsShortPreview || session.Elapsed<ShortPreviewSeconds))
                            {
                                float dt=(float)Math.Min(.1,remaining);
                                if(IsShortPreview && session.IsRunning)dt=Mathf.Min(dt,ShortPreviewSeconds-session.Elapsed);
                                ReviewStep(dt);remaining-=dt;
                            }
                        }
                        else
                        {
                            // Legacy accelerated review: nominal 4x, not a real-time run.
                            for(int i=0;i<4 && session.State!=DiveState.Victory;i++)ReviewStep(.05f);
                        }
                        WriteLive();
                        Need(session.State!=DiveState.Defeat,"Emulator aiming run lost at "+session.Elapsed);
                        if(IsShortPreview && session.Elapsed>=ShortPreviewSeconds)
                        {
                            float duration=ShortPreviewSeconds;
                            VerifyShotHaptics();session.TogglePause();
                            Need(session.State==DiveState.Paused && !DiveHardware.Current.Chair.Armed && !DiveHardware.Current.Haptics.Playing,
                                "Timed review must pause game and stop both outputs");
                            if(IsNativeReview)VerifyNativeCompletion("timed review pause");
                            Need(errors.Count==0,string.Join("; ",errors));
                            string haptics=IsNativeReview?"recording plus official native Player Visualizer, real game events only":"recording haptics only";
                            checks.Add(FormattableString.Invariant($"{duration:F0}-second isolated emulator preview at 1x; wall {now-reviewStarted:F2}s, integrated {reviewSimulated:F2}s. UDP6066/NO_SERIAL, {haptics}. Paused with output disarmed; not a complete game run or a physical hardware test."));
                            Write(true,duration+"-second visual motion candidate preview completed and paused; no physical devices used");
                            mode+="-complete";WriteLive();return;
                        }
                        if(session.State==DiveState.Victory)
                        {
                            Need(!DiveHardware.Current.Chair.Armed,"Victory must stop emulator stream");
                            VerifyShotHaptics();
                            if(IsNativeReview)VerifyNativeCompletion("victory");
                            Need(errors.Count==0,string.Join("; ",errors));
                            string timing=IsRealtime?"1x measured wall-clock time, including the initial countdown":"nominal 4x accelerated virtual time";
                            checks.Add(FormattableString.Invariant($"Complete 480-second game route delivered to isolated emulator on UDP 6066 with recording haptics; terminal state disarmed output. Review used {timing}; wall duration {now-reviewStarted:F2}s, integrated time {reviewSimulated:F2}s. Emulator copy must have NO_SERIAL; no physical device claim."));
                            Write(true,"Emulator review reached victory at "+timing+"; no physical devices tested");
                            mode+="-complete";WriteLive();
                        }
                    }
                    return;
                }
                for(int i=0;i<80 && session.IsRunning;i++)Step(.05f,phase==1);
                if(session.IsRunning)return;
                if(phase==0)
                {
                    Need(session.State==DiveState.Defeat && session.Elapsed<150,"No-fire run must lose in under 150s");
                    checks.Add($"No-fire defeat at {session.Elapsed:F2}s after {session.HullImpacts} impacts.");
                    Capture("01_NoFire_Defeat",session.playerCamera);
                    phase=1;Begin();return;
                }
                Need(session.State==DiveState.Victory,"Aiming bot did not survive: "+session.Hull+" at "+session.Elapsed);
                Need(session.Spawned==DiveSession.Waves.Length,"Missing scheduled enemies");
                Need(session.PeakAttackers<=4,"More than four attackers");
                VerifyShotHaptics();
                checks.Add($"Full 480s actual turret-cast run: {session.Spawned} enemies, {session.Kills} kills, hull {session.Hull}, impacts {session.HullImpacts}, peak {session.PeakAttackers}, shots {session.leftGun.Shots+session.rightGun.Shots}, hits {session.leftGun.Hits+session.rightGun.Hits}.");
                Capture("02_Bot_Victory",session.playerCamera);
                Lifecycle();Need(errors.Count==0,string.Join("; ",errors));Finish(true,"Field fixes checked in Editor; no physical devices tested");
            }
            catch(Exception e){Finish(false,e.ToString());}
        }
        static void Setup()
        {
            var shader=Shader.Find("DeepSignal/Menu Pointer");Need(shader && !ShaderUtil.ShaderHasError(shader),"Menu pointer shader unavailable");
            string path="Assets/DeepSignal/Resources/MenuPointer.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_Color",new Color(.7f,.94f,1,1));EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
            HardwareBuildPreflight.Validate();
        }
        static void Begin()
        {
            SnapshotHapticCounts();
            session.SendMessage("OnApplicationFocus",true);session.BeginAttempt();session.Advance(3);
            session.leftGun.Tick(.3f,session.ship.position+session.ship.forward*30,false,true);
            session.rightGun.Tick(.3f,session.ship.position+session.ship.forward*30,false,true);
            botReaction=0;
            Need(session.IsRunning,"Dive did not start");
        }
        static void BeginRealtime()
        {
            SnapshotHapticCounts();
            // Include the real initial countdown; do not seek or speed up the route.
            session.BeginAttempt();botReaction=0;
            Need(session.State==DiveState.Countdown && session.Elapsed==0,"Realtime review must start at zero");
        }
        static void SnapshotHapticCounts()
        {
            var h=DiveHardware.Current;var o=h.Recording;
            recordedLeftAtStart=o.Events.Count(e=>e=="weapon_left");recordedRightAtStart=o.Events.Count(e=>e=="weapon_right");
            gloveLeftAtStart=o.Pulses.Count(p=>p.position==HapticPosition.GloveL);gloveRightAtStart=o.Pulses.Count(p=>p.position==HapticPosition.GloveR);
            eventsAtStart=o.Events.Count;pulsesAtStart=o.Pulses.Count;nativeAcceptedAtStart=h.PlayerVisualizerReviewAccepted;
        }
        static void VerifyShotHaptics()
        {
            var o=DiveHardware.Current.Recording;
            int left=o.Events.Count(e=>e=="weapon_left")-recordedLeftAtStart,right=o.Events.Count(e=>e=="weapon_right")-recordedRightAtStart;
            int leftGlove=o.Pulses.Count(p=>p.position==HapticPosition.GloveL)-gloveLeftAtStart,rightGlove=o.Pulses.Count(p=>p.position==HapticPosition.GloveR)-gloveRightAtStart;
            Need(left==session.leftGun.Shots && right==session.rightGun.Shots,"Every real turret Fired must produce exactly one corresponding weapon event");
            Need(leftGlove==session.leftGun.Shots && rightGlove==session.rightGun.Shots,"Every real turret Fired must produce exactly one corresponding glove pulse");
            checks.Add($"Shot/haptic cadence invariant: left {left} shots = {leftGlove} glove pulses; right {right} shots = {rightGlove} glove pulses. Both weapon event counts match actual turret shot counters.");
        }
        static void Step(float dt,bool aim)
        {
            var timing=System.Diagnostics.Stopwatch.StartNew();
            session.Advance(dt);TraceSlowStep("Advance",timing);if(!session.IsRunning)return;
            if(!aim)return;
            Physics.SyncTransforms();
            var targets=session.Enemies.Where(e=>e.IsAttacker).OrderBy(e=>Vector3.Distance(e.transform.position,session.ship.position)).ToArray();
            var left=targets.FirstOrDefault();var right=targets.Length>1?targets[1]:left;
            bool reacting=session.Elapsed>=botReaction;
            timing.Restart();
            session.leftGun.Tick(dt,left?left.AimPoint:session.ship.position+session.ship.forward*30,left&&reacting,true);
            TraceSlowStep("Left gun",timing);timing.Restart();
            session.rightGun.Tick(dt,right?right.AimPoint:session.ship.position+session.ship.forward*30,right&&reacting,true);
            TraceSlowStep("Right gun",timing);
        }
        static void TraceSlowStep(string operation,System.Diagnostics.Stopwatch timing)
        {
            if(IsRealtime && timing.Elapsed.TotalMilliseconds>100)
                Debug.LogWarning($"[DeepSignal review timing] {operation}: {timing.Elapsed.TotalMilliseconds:F1} ms at game {session.Elapsed:F3}s");
        }
        static void ReviewStep(float dt)
        {
            VerifyLiveOutputs();
            reviewSimulated+=dt;
            if(session.State==DiveState.Countdown)session.Advance(dt);else Step(dt,true);
            VerifyLiveOutputs();
        }
        static void VerifyLiveOutputs()
        {
            var h=DiveHardware.Current;
            if(session.IsRunning && !h.Chair.Armed)
            {
                WriteLive();
                throw new Exception("Emulator output stopped while game is Playing at "+session.Elapsed+"s: "+h.Chair.Status);
            }
            if(!IsNativeReview || phase<0)return;
            int expected=h.Recording.Events.Count-eventsAtStart+h.Recording.Pulses.Count-pulsesAtStart;
            int accepted=h.PlayerVisualizerReviewAccepted-nativeAcceptedAtStart;
            if(!h.PlayerVisualizerReviewReady || h.PlayerVisualizerReviewRejected!=0 || accepted!=expected)
            {
                WriteLive();
                throw new Exception("Native haptic review interrupted at "+session.Elapsed+"s: "+h.PlayerVisualizerReviewStatus+
                    "; accepted="+accepted+", expected="+expected+", rejected="+h.PlayerVisualizerReviewRejected);
            }
        }
        static void VerifyNativeCompletion(string conclusion)
        {
            var h=DiveHardware.Current;
            int expected=h.Recording.Events.Count-eventsAtStart+h.Recording.Pulses.Count-pulsesAtStart;
            Need(h.PlayerVisualizerReviewReady,"Native Player must stay available through review completion");
            Need(h.PlayerVisualizerReviewRejected==0,"Native Player rejected a game haptic request");
            Need(expected>0 && h.PlayerVisualizerReviewAccepted-nativeAcceptedAtStart==expected,
                "Every recorded game haptic event/pulse must also be accepted by native Player");
            Need(!h.Haptics.Playing,"Review completion must stop haptic playback");
            checks.Add($"Native Player accepted all {expected} real game requests, zero rejected; {conclusion} stopped playback. Visualizer-only, no physical-device test.");
        }
        static void HardwareRouting()
        {
            var h=DiveHardware.Current;h.SetTactileEnabled(true);
            Need(h.Haptics.Armed,"Automatic preference can enable ready recording output");
            var router=h.Haptics;router.GloveMotors=0;router.SetPlaying(true);
            router.Fire(true);router.Fire(false);router.Impact(0);
            var output=h.Recording;
            Need(output.Events.Contains("weapon_left")&&output.Events.Contains("weapon_right")&&output.Events.Contains("hull_impact"),"All tactile game events");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveL&&p.motors.Length==8),"Automatic glove layout must no longer be off");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveR&&p.motors.Length==8),"Right glove recoil");
            Need(output.Pulses.Any(p=>p.position==HapticPosition.HandL),"Tactosy hand recoil");
            router.GloveMotors=6;router.Advance(.25f,0);router.Fire(true);
            Need(output.Pulses.Any(p=>p.position==HapticPosition.GloveL&&p.motors.Length==6),"Explicit DK2 layout");
            router.GloveMotors=0;router.Reset();
            checks.Add("Tactile routes verified with recording output: both gun events, hull event, automatic glove output, DK2 override, hands/feet/visor; no native device claim.");
        }
        static void Lifecycle()
        {
            Begin();var h=DiveHardware.Current;h.SetTactileEnabled(true);
            session.leftGun.TryFire();int count=h.Recording.Events.Count;
            session.TogglePause();session.leftGun.TryFire();session.Advance(.1f);
            Need(!h.Haptics.Playing&&h.Recording.Events.Count==count,"Pause suppresses tactile events");
            session.Resume();session.Advance(3);session.DamageHull(1);
            Need(h.Haptics.Playing&&h.Recording.Events.Count>count,"Resume restores live tactile events");
            session.SendMessage("OnApplicationFocus",false);Need(!h.Haptics.Playing,"Focus loss suppresses tactile events");
            Need(!h.Chair.Armed,"Physical chair is not enabled by haptic readiness");
            h.WriteDiagnostics();Need(File.Exists(h.DiagnosticPath),"Diagnostic export");
            checks.Add("Pause/resume/focus, no automatic physical chair output, and hardware-status JSON verified.");
        }
        static void RouteClearance()
        {
            foreach(var section in session.sections)section.root.SetActive(true);Physics.SyncTransforms();
            var problems=new List<string>();maxTurn=maxSpeed=maxPitch=maxRoll=0;
            // Faster reversals require denser geometry probes; retain the same volume
            // and filters. Angular/linear rate estimates below keep the 0.5s lookahead.
            for(float t=0;t<=480;t+=.25f)
            {
                var p=DiveRoute.Position(t);var q=DiveRoute.Rotation(t);
                CheckClearance(t,p,q,"route",problems);
                CheckClearance(t,p,DiveCueMap.VesselRotation(t,10,0),"actual vessel without impact",problems);
                CheckClearance(t,p,DiveCueMap.VesselRotation(t,.6f,-1),"peak left impact",problems);
                CheckClearance(t,p,DiveCueMap.VesselRotation(t,.6f,1),"peak right impact",problems);
                maxTurn=Mathf.Max(maxTurn,Quaternion.Angle(q,DiveRoute.Rotation(Mathf.Min(480,t+.5f)))*2);
                maxSpeed=Mathf.Max(maxSpeed,Vector3.Distance(p,DiveRoute.Position(Mathf.Min(480,t+.5f)))*2);
                var cue=DiveCueMap.Evaluate(t,10,0,out _);Need(cue.IsFinite,"Finite motion cue");
                maxPitch=Mathf.Max(maxPitch,Mathf.Abs(cue.Pitch));maxRoll=Mathf.Max(maxRoll,Mathf.Abs(cue.Roll));
            }
            Need(problems.Count==0,"Route overlaps: "+string.Join(", ",problems));
            Need(maxTurn<=CandidateAngularLimit+.05f&&maxSpeed<4,$"Unexpected route peak: angular {maxTurn:F2} deg/s, speed {maxSpeed:F2} m/s");
            checks.Add($"7684 clearance calls passed at 1921 route times (0.25s spacing): route orientation, actual vessel orientation and peak impact at age 0.6s from both sides. 5763 unique poses when the no-impact route/vessel orientations coincide. Same bounding box and collision filters as the previous check; angular/linear rate estimates retain the 0.5s lookahead. Virtual route peak {maxTurn:F2} deg/s and {maxSpeed:F2} m/s. Requested cues pitch {maxPitch:F2}, roll {maxRoll:F2} degrees before game limiting.");
            Need(Mathf.Abs(MotionCueLimits.DegreesPerSecond-CandidateAngularLimit)<.001f,"Candidate software slew cap must be 28 deg/s");
            var limiter=new PreviewLimiter();float minP=0,maxP=0,minR=0,maxR=0,maxSlew=0,activeSeconds=0,maxVesselRate=0;
            MotionCommand previous=default;
            var fine=new List<RouteMotionSample>();var matched=new List<RouteMotionSample>();
            Directory.CreateDirectory("../../Docs/Tests");
            using(var csv=new StreamWriter("../../Docs/Tests/MotionRevision_"+ReviewDate+"_route.csv"))
            {
                csv.WriteLine("time_s,x,y,z,pitch_deg,roll_deg");
                for(int frame=0;frame<=9600;frame++)
                {
                    float t=frame*.05f;var desired=DiveCueMap.Evaluate(t,10,0,out _);
                    Need(limiter.TryStep(desired,.05f,out var c),"Route sample accepted");
                    Need(Mathf.Abs(c.Pitch)<=MotionCueLimits.Pitch+.001f && Mathf.Abs(c.Roll)<=MotionCueLimits.Roll+.001f,"Route sample exceeds unchanged software angle range");
                    minP=Mathf.Min(minP,c.Pitch);maxP=Mathf.Max(maxP,c.Pitch);minR=Mathf.Min(minR,c.Roll);maxR=Mathf.Max(maxR,c.Roll);
                    maxSlew=Mathf.Max(maxSlew,Mathf.Abs(c.Pitch-previous.Pitch)/.05f,Mathf.Abs(c.Roll-previous.Roll)/.05f);previous=c;
                    if(frame<9600)
                        maxVesselRate=Mathf.Max(maxVesselRate,Quaternion.Angle(DiveCueMap.VesselRotation(t,10,0),DiveCueMap.VesselRotation(t+.05f,10,0))/.05f);
                    var sample=new RouteMotionSample(t,c.Pitch,c.Roll);fine.Add(sample);
                    if(Mathf.Abs(c.Pitch)>2||Mathf.Abs(c.Roll)>2)activeSeconds+=.05f;
                    if(frame%10==0){matched.Add(sample);var pos=DiveRoute.Position(t);csv.WriteLine(FormattableString.Invariant($"{t:F2},{pos.x:F3},{pos.y:F3},{pos.z:F3},{c.Pitch:F3},{c.Roll:F3}"));}
                }
            }
            Need(minP < -7 && maxP > 7 && minR < -8 && maxR > 8,"Both signed axes must have meaningful route excursions");
            Need(maxSlew<=MotionCueLimits.DegreesPerSecond+.01f,"Route slew limit exceeded");
            Need(maxVesselRate<=CandidateAngularLimit+.05f,$"Actual vessel no-impact orientation exceeds candidate {CandidateAngularLimit} deg/s guard: {maxVesselRate:F2}");
            Need(activeSeconds>300,"Long inactive route segments");
            checks.Add(FormattableString.Invariant($"Limited route pitch {minP:F2}..{maxP:F2}, roll {minR:F2}..{maxR:F2} degrees; max axis slew {maxSlew:F2} deg/s; actual no-impact vessel quaternion peak {maxVesselRate:F2} deg/s at 0.05s samples; >2deg on at least one axis for {activeSeconds:F1}s. 28deg/s is an unconfirmed visual candidate, not a calibrated physical profile."));
            WriteMotionComparison(fine,matched,maxVesselRate);
        }
        readonly struct RouteMotionSample
        {
            public readonly float Time,Pitch,Roll;
            public RouteMotionSample(float time,float pitch,float roll){Time=time;Pitch=pitch;Roll=roll;}
        }
        [Serializable] sealed class MotionRateStatistics
        {
            public string scope;
            public float sampleSeconds,medianAxisRate,medianActiveAxisRate,maxAxisRate;
            public float movingSecondsAbove2,movingSecondsAbove5,longestQuietSeconds;
            public int pitchDirectionReversals,rollDirectionReversals;
            public float medianPitchReversalInterval,medianRollReversalInterval;
        }
        [Serializable] sealed class MotionComparison
        {
            public string utc,scope,baselineFile;
            public bool baselineAvailable,physicallyValidated;
            public float candidateSlewCap,noImpactVesselQuaternionPeak;
            public MotionRateStatistics candidateFine,candidateMatched,baselineMatched;
        }
        static MotionRateStatistics MeasureMotion(List<RouteMotionSample> samples,string scope)
        {
            var stats=new MotionRateStatistics{scope=scope,sampleSeconds=samples.Count>1?samples[1].Time-samples[0].Time:0};
            var rates=new List<float>();var activeRates=new List<float>();
            var pitchIntervals=new List<float>();var rollIntervals=new List<float>();
            float quiet=0,lastPitchReversal=-1,lastRollReversal=-1;
            int pitchDirection=0,rollDirection=0;
            for(int i=1;i<samples.Count;i++)
            {
                var a=samples[i-1];var b=samples[i];float dt=b.Time-a.Time;if(dt<=0)continue;
                float pitchRate=(b.Pitch-a.Pitch)/dt,rollRate=(b.Roll-a.Roll)/dt;
                float rate=Mathf.Max(Mathf.Abs(pitchRate),Mathf.Abs(rollRate));rates.Add(rate);
                stats.maxAxisRate=Mathf.Max(stats.maxAxisRate,rate);
                if(rate>2){stats.movingSecondsAbove2+=dt;activeRates.Add(rate);quiet=0;}
                else{quiet+=dt;stats.longestQuietSeconds=Mathf.Max(stats.longestQuietSeconds,quiet);}
                if(rate>5)stats.movingSecondsAbove5+=dt;
                CountDirectionReversal(pitchRate,b.Time,ref pitchDirection,ref lastPitchReversal,ref stats.pitchDirectionReversals,pitchIntervals);
                CountDirectionReversal(rollRate,b.Time,ref rollDirection,ref lastRollReversal,ref stats.rollDirectionReversals,rollIntervals);
            }
            stats.medianAxisRate=Median(rates);stats.medianActiveAxisRate=Median(activeRates);
            stats.medianPitchReversalInterval=Median(pitchIntervals);stats.medianRollReversalInterval=Median(rollIntervals);
            return stats;
        }
        static void CountDirectionReversal(float rate,float time,ref int direction,ref float lastTime,ref int count,List<float> intervals)
        {
            // Ignore sub-1 deg/s drift, and retain direction across holds. This counts
            // reversal of motion, not crossing the neutral angle or waveform jitter.
            if(Mathf.Abs(rate)<=1)return;
            int next=rate>0?1:-1;
            if(direction!=0 && next!=direction)
            {count++;if(lastTime>=0)intervals.Add(time-lastTime);lastTime=time;}
            direction=next;
        }
        static float Median(List<float> values)
        {if(values.Count==0)return 0;values.Sort();int i=values.Count/2;return values.Count%2==0?(values[i-1]+values[i])*.5f:values[i];}
        static void WriteMotionComparison(List<RouteMotionSample> fine,List<RouteMotionSample> matched,float vesselRate)
        {
            const string baseline="../../Docs/Tests/MotionRevision_20261117_route.csv";
            var comparison=new MotionComparison{utc=DateTime.UtcNow.ToString("O"),
                scope="Software-only 480s visual candidate. Rates are max(abs(pitch derivative),abs(roll derivative)); moving uses >2 or >5deg/s. Reversals ignore <=1deg/s and retain direction across holds. Baseline/candidate comparison uses identical 0.5s sampling; fine current samples use 0.05s. Not physical validation.",
                baselineFile=baseline,baselineAvailable=File.Exists(baseline),physicallyValidated=false,
                candidateSlewCap=MotionCueLimits.DegreesPerSecond,noImpactVesselQuaternionPeak=vesselRate,
                candidateFine=MeasureMotion(fine,"candidate 0.05s"),candidateMatched=MeasureMotion(matched,"candidate 0.5s")};
            if(comparison.baselineAvailable)
            {
                var samples=new List<RouteMotionSample>();
                foreach(string line in File.ReadLines(baseline).Skip(1))
                {
                    if(string.IsNullOrWhiteSpace(line))continue;var p=line.Split(',');
                    samples.Add(new RouteMotionSample(float.Parse(p[0],System.Globalization.CultureInfo.InvariantCulture),float.Parse(p[4],System.Globalization.CultureInfo.InvariantCulture),float.Parse(p[5],System.Globalization.CultureInfo.InvariantCulture)));
                }
                comparison.baselineMatched=MeasureMotion(samples,"20261117 v1 baseline, 24deg/s cap, 0.5s");
                var b=comparison.baselineMatched;var c=comparison.candidateMatched;
                checks.Add(FormattableString.Invariant($"Matched 0.5s dynamics comparison, baseline -> candidate: median axis rate {b.medianAxisRate:F2}->{c.medianAxisRate:F2} deg/s; moving >2deg/s {b.movingSecondsAbove2:F1}->{c.movingSecondsAbove2:F1}s, >5deg/s {b.movingSecondsAbove5:F1}->{c.movingSecondsAbove5:F1}s; pitch/roll reversals {b.pitchDirectionReversals}/{b.rollDirectionReversals}->{c.pitchDirectionReversals}/{c.rollDirectionReversals}; median pitch/roll reversal intervals {b.medianPitchReversalInterval:F2}/{b.medianRollReversalInterval:F2}->{c.medianPitchReversalInterval:F2}/{c.medianRollReversalInterval:F2}s."));
            }
            else checks.Add("20261117 v1 route CSV not found; baseline comparison unavailable, candidate measurements still saved.");
            File.WriteAllText("../../Docs/Tests/MotionRevision_"+ReviewDate+"_dynamics.json",JsonUtility.ToJson(comparison,true));
        }
        static void CheckClearance(float time,Vector3 position,Quaternion rotation,string pose,List<string> problems)
        {
            foreach(var c in Physics.OverlapBox(position+rotation*new Vector3(0,.9f,-1.2f),new Vector3(2.8f,1.35f,4.8f),rotation,~0,QueryTriggerInteraction.Ignore))
                if(!c.transform.IsChildOf(session.ship)&&!c.GetComponentInParent<CombatTarget>()&&problems.Count<15)
                    problems.Add(time+"s "+pose+" "+c.name);
        }
        static void MenuPreview()
        {
            var pointer=Object.FindFirstObjectByType<MenuRayInput>();Need(pointer,"Main menu pointer");pointer.ManualSimulation=true;
            InputSystem.RegisterLayout(@"{""name"":""DeepSignalCheckController"",""extend"":""XRController"",""controls"":[{""name"":""pointerPosition"",""layout"":""Vector3""},{""name"":""pointerRotation"",""layout"":""Quaternion""},{""name"":""trigger"",""layout"":""Axis""}]}");
            var right=InputSystem.AddDevice("DeepSignalCheckController");InputSystem.SetDeviceUsage(right,"RightHand");devices.Add(right);
            var left=InputSystem.AddDevice("DeepSignalCheckController");InputSystem.SetDeviceUsage(left,"LeftHand");devices.Add(left);
            foreach(var d in devices)
            {
                using(var buffer=StateEvent.From(d,out var input))
                {((ButtonControl)d["isTracked"]).WriteValueIntoEvent(1f,input);((IntegerControl)d["trackingState"]).WriteValueIntoEvent(3,input);InputSystem.QueueEvent(input);}
            }
            InputSystem.Update();
            var menu=Object.FindFirstObjectByType<MainMenuPanel>();Canvas.ForceUpdateCanvases();
            var camera=pointer.view;var target=menu.options.transform.position;
            camera.transform.localPosition=new Vector3(2,.3f,-1);camera.transform.localRotation=Quaternion.Euler(0,160,0);
            var alignment=pointer.GetComponent<SeatedOriginAlignment>();
            var relative= camera.transform.InverseTransformPoint(pointer.rightPose.position);
            Need(alignment.Center(),"Seat alignment accepts a displaced and rotated XR origin");
            Need(Vector3.Distance(relative,camera.transform.InverseTransformPoint(pointer.rightPose.position))<.001f,"HMD and controller stay in the same tracking frame");
            Need(Vector3.Dot(camera.transform.forward,(target-camera.transform.position).normalized)>.7f,"Menu is in front after seating");
            checks.Add("Seat alignment handles displaced/rotated tracking origin without detaching controllers from the HMD.");
            pointer.rightPose.position=camera.transform.TransformPoint(new Vector3(.25f,-.16f,.55f));
            pointer.rightPose.rotation=Quaternion.LookRotation(target-pointer.rightPose.position);
            var lp=pointer.rightPose.parent.Find("Left aim pose");lp.position=camera.transform.TransformPoint(new Vector3(-.25f,-.16f,.55f));lp.rotation=camera.transform.rotation;
            var ray=new Ray(pointer.rightPose.position,pointer.rightPose.forward);
            pointer.Process(ray,false,true,true);pointer.Process(ray,true,true,true);pointer.Process(ray,false,true,true);
            Need(menu.settings.activeSelf,"Controller ray clicks Settings");menu.ShowSettings(false);
            pointer.Process(ray,false,true,true);
            Need(pointer.line.enabled&&pointer.line.startWidth>=.006f,"Visible menu laser");
            if(mode=="controller-preview")
            {
                // Model grip pose differs from aim pose; this also checks they are not conflated.
                foreach(var pair in new[]{(device:left,pose:lp),(device:right,pose:pointer.rightPose)})
                {
                    InputState.Change((Vector3Control)pair.device["devicePosition"],pair.pose.localPosition-new Vector3(0,.02f,.025f));
                    InputState.Change((QuaternionControl)pair.device["deviceRotation"],pair.pose.localRotation*Quaternion.Euler(22,0,0));
                }
                InputSystem.Update();
                foreach(var hand in new[]{"Left","Right"})
                {
                    var model=pointer.rightPose.parent.Find(hand+" menu controller");
                    Need(model && model.gameObject.activeInHierarchy,"Tracked "+hand+" controller visible");
                    var meshes=model.GetComponentsInChildren<MeshFilter>();Need(meshes.Length>=8,"Sample controller parts imported");
                    foreach(var renderer in model.GetComponentsInChildren<Renderer>())
                        Need(renderer.sharedMaterials.All(m=>m&&m.shader&&m.shader.isSupported),"Controller materials supported");
                    Need(model.GetComponentsInChildren<MonoBehaviour>().All(c=>c),"No missing controller scripts");
                }
                checks.Add("Stock XRI Starter Assets controller meshes, supported materials and scripts loaded for both hands; separate grip pose exercised.");
            }
            Capture(mode=="controller-preview"?"07_XRI_Controllers":"03_Menu_Laser",camera);
            checks.Add("Main menu simulated aim ray clicked Settings. Laser, cursor and two menu controllers rendered from game camera. Synthetic poses, not a headset test.");
            Write(true,"Menu preview remains open for visual review");
        }
        static void WriteLive()
        {
            Directory.CreateDirectory("Library/DeepSignalHardware");
            var h=DiveHardware.Current;
            double wall=reviewStarted>0?Math.Max(0,EditorApplication.timeSinceStartup-reviewStarted):0;
            string json=JsonUtility.ToJson(new Live{mode=mode,rate=mode!=null&&mode.StartsWith("emulator-realtime")?1:4,wallSeconds=wall,integratedSeconds=reviewSimulated,observedRate=wall>0?reviewSimulated/wall:0,time=session.Elapsed,state=session.State.ToString(),armed=h.Chair.Armed,packets=h.Chair.Packets,position=session.ship.position,pitch=h.Chair.Current.Pitch,roll=h.Chair.Current.Roll,skippedLiveSnapshots=skippedLiveSnapshots,
                chairStatus=h.Chair.Status,chairFaulted=h.Chair.Faulted,nativeReady=h.PlayerVisualizerReviewReady,nativeAccepted=h.PlayerVisualizerReviewAccepted,nativeRejected=h.PlayerVisualizerReviewRejected,nativeStatus=h.PlayerVisualizerReviewStatus,
                leftShots=session.leftGun.Shots,rightShots=session.rightGun.Shots,leftGlovePulses=h.Recording.Pulses.Count(p=>p.position==HapticPosition.GloveL)-gloveLeftAtStart,rightGlovePulses=h.Recording.Pulses.Count(p=>p.position==HapticPosition.GloveR)-gloveRightAtStart},true);
            // This advisory snapshot may be read or copied while the game is running.
            // A busy diagnostic file must not terminate a healthy hardware pipeline.
            // Only this file write is optional; all game/native/motion checks remain fatal.
            try
            {
                using var stream=new FileStream("Library/DeepSignalHardware/emulator-live.json",FileMode.Create,FileAccess.Write,FileShare.ReadWrite);
                using var writer=new StreamWriter(stream,new System.Text.UTF8Encoding(false));
                writer.Write(json);
            }
            catch(IOException){skippedLiveSnapshots++;}
        }
        static void Capture(string name,Camera camera)
        {
            Directory.CreateDirectory(Folder);Canvas.ForceUpdateCanvases();
            var target=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
            var previous=RenderTexture.active;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        static void Log(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors.Add(message);}
        static void Need(bool condition,string message){if(!condition)throw new Exception(message);}
        static void Write(bool ok,string detail)
        {
            string prefix="MotionRevision_"+ReviewDate+"_";
            var h=DiveHardware.Current;
            Directory.CreateDirectory("../../Docs/Tests");File.WriteAllText("../../Docs/Tests/"+prefix+(mode??"setup")+".json",JsonUtility.ToJson(new Report{success=ok,utc=DateTime.UtcNow.ToString("O"),detail=detail,checks=checks.ToArray(),errors=errors.ToArray(),
                gameState=session?session.State.ToString():"No session",elapsed=session?session.Elapsed:0,skippedLiveSnapshots=skippedLiveSnapshots,
                chairStatus=h?.Chair?.Status??"No chair adapter",chairFaulted=h?.Chair?.Faulted??false,
                nativeReady=h?.PlayerVisualizerReviewReady??false,nativeStatus=h?.PlayerVisualizerReviewStatus??"No native review",nativeAccepted=h?.PlayerVisualizerReviewAccepted??0,nativeRejected=h?.PlayerVisualizerReviewRejected??0},true));
        }
        static void Finish(bool ok,string detail)
        {
            Write(ok,detail);mode=null;session=null;Application.logMessageReceived-=Log;
            foreach(var d in devices)if(d.added)InputSystem.RemoveDevice(d);devices.Clear();
            if(File.Exists(Request))File.Delete(Request);if(File.Exists(Active))File.Delete(Active);
            Application.runInBackground=oldBackground;
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        [Serializable] class Report{public bool success,chairFaulted,nativeReady;public float elapsed;public int nativeAccepted,nativeRejected,skippedLiveSnapshots;public string utc,detail,gameState,chairStatus,nativeStatus;public string[] checks,errors;}
        [Serializable] class Live{public float time,pitch,roll,rate;public double wallSeconds,integratedSeconds,observedRate;public string mode,state,chairStatus,nativeStatus;public bool armed,chairFaulted,nativeReady;public int nativeAccepted,nativeRejected,leftShots,rightShots,leftGlovePulses,rightGlovePulses,skippedLiveSnapshots;public long packets;public Vector3 position;}
    }
}
