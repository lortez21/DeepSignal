using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using DeepSignal.Gameplay;
using DeepSignal.Hardware;
using DeepSignal.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    // Runs the real Dive scene with recording haptics and an owned ephemeral receiver.
    // No native bHaptics calls, production receiver, emulator, or physical chair is used.
    [InitializeOnLoad]
    public static class HardwareRecoveryRegressionCheck
    {
        const string Request="Library/DeepSignal.HardwareRecoveryCheck.request";
        const string Guard="Library/DeepSignal.HardwareTest.active";
        const string GuardText="Hardware recovery regression: recording haptics and owned ephemeral UDP only.";
        const string ReportPath="Library/HardwareRecoveryCheck.json";
        const string CapturePath="Library/HardwareRecoveryPause.png";
        const string ExitKey="DeepSignal.HardwareRecoveryCheck.ExitCode";
        const string Layout="DeepSignalRecoveryCheckController";
        static readonly List<Step> steps=new();
        static readonly List<string> checks=new(),errors=new();
        static DiveSession session;
        static DiveHardware hardware;
        static UdpClient receiver;
        static InputDevice left;
        static bool running,oldBackground;
        static int stepIndex,port,received,settledPackets;
        static float frozen;
        static double deadline,nextSample;
        static string activeStep="initialization";

        sealed class Step
        {
            public string name;
            public Action enter;
            public Func<bool> poll;
            public double timeout,started=-1;
        }

        static HardwareRecoveryRegressionCheck(){EditorApplication.update+=Poll;}

        // Batch mode: omit -quit; the asynchronous runner exits after Play mode stops.
        [MenuItem("DeepSignal/Checks/Hardware timeout recovery regression")]
        public static void Run()
        {
            try
            {
                Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Stop Play mode before requesting recovery checks.");
                Directory.CreateDirectory("Library");
                EnsureGuard();
                File.WriteAllText(Request,"Run actual-scene recovery regression");
            }
            catch(Exception e){Finish(false,e.ToString());}
        }

        static void EnsureGuard()
        {
            if(!File.Exists(Guard))File.WriteAllText(Guard,GuardText);
        }

        static void Need(bool value,string message){if(!value)throw new Exception(message);}

        static void Poll()
        {
            int exitCode=SessionState.GetInt(ExitKey,-1);
            if(exitCode>=0 && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.EraseInt(ExitKey);
                if(Application.isBatchMode)EditorApplication.Exit(exitCode);
                return;
            }
            try
            {
                if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
                if(!running && File.Exists(Request))
                {
                    if(!EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,"Save the active scene before this check.");
                        EnsureGuard();
                        EditorSceneManager.OpenScene(MainMenuSetup.DivePath);
                        EditorApplication.EnterPlaymode();
                        return;
                    }
                    if(!EditorApplication.isPlaying)return;
                    session=Object.FindFirstObjectByType<DiveSession>();
                    if(!session || !session.Initialized)return;
                    Initialize();
                }
                if(!running)return;
                Need(EditorApplication.isPlaying,"Play mode ended during the recovery check.");
                Need(EditorApplication.timeSinceStartup<deadline,"Recovery check exceeded 90 seconds.");
                Drain();
                if(stepIndex>=steps.Count)
                {
                    Need(errors.Count==0,string.Join("; ",errors));
                    Finish(true,"Real Dive scene, actual UI/X handlers, repeated watchdog recovery, focus race, invalid sample, and motion OFF. Recording haptics and owned loopback UDP only.");
                    return;
                }
                var step=steps[stepIndex];activeStep=step.name;
                if(step.started<0)
                {
                    step.started=EditorApplication.timeSinceStartup;
                    step.enter?.Invoke();
                }
                Need(EditorApplication.timeSinceStartup-step.started<step.timeout,"Timed out: "+step.name);
                if(step.poll==null || step.poll())
                {
                    checks.Add(step.name);stepIndex++;
                }
            }
            catch(Exception e){Finish(false,activeStep+": "+e);}
        }

        static void Initialize()
        {
            File.Delete(Request);running=true;
            checks.Clear();errors.Clear();steps.Clear();stepIndex=received=0;
            oldBackground=Application.runInBackground;Application.runInBackground=true;
            Application.logMessageReceived+=Log;
            hardware=DiveHardware.Current;
            Need(hardware && DiveHardware.TestWithoutDevices && hardware.Recording!=null && hardware.Output==null && !hardware.Chair.Configured,
                "Guard must initialize recording haptics with no native output or configured chair.");
            receiver=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
            port=((IPEndPoint)receiver.Client.LocalEndPoint).Port;
            Need(port>=1024 && port!=6065 && port!=50505 && port!=6066,"Receiver must use an owned ephemeral, non-production UDP port.");
            hardware.Chair.UseIsolatedReceiver(port);
            hardware.SetTactileEnabled(true);
            InputSystem.RegisterLayout(@"{""name"":""DeepSignalRecoveryCheckController"",""extend"":""XRController"",""controls"":[{""name"":""primaryButton"",""layout"":""Button""}]}");
            left=InputSystem.AddDevice(Layout);InputSystem.SetDeviceUsage(left,"LeftHand");
            session.ManualSimulation=true;session.SendMessage("OnApplicationFocus",true);
            session.BeginAttempt();session.Advance(3.01f);session.Advance(.05f);
            Need(session.IsRunning && hardware.Chair.Armed && hardware.Haptics.Playing,"Initial Start/countdown must arm the isolated stream and recording haptics.");
            deadline=EditorApplication.timeSinceStartup+90;
            BuildSteps();
        }

        static void Add(string name,Action enter,Func<bool> poll=null,double timeout=3)
        {steps.Add(new Step{name=name,enter=enter,poll=poll,timeout=timeout});}

        static void WaitQuiet(string name,double seconds,bool advancePaused=false)
        {
            int baseline=0;double until=0;
            Add(name,()=>{Drain();baseline=received;until=EditorApplication.timeSinceStartup+seconds;},()=>
            {
                if(advancePaused)session.Advance(.05f);
                Need(received==baseline,"Packets appeared while motion must stay stopped.");
                Need(Mathf.Abs(session.Elapsed-frozen)<.0001f,"Simulation advanced while paused/counting down.");
                Need(!hardware.Chair.Armed && !hardware.Haptics.Playing,"Output rearmed without an explicit completed countdown.");
                return EditorApplication.timeSinceStartup>=until;
            },seconds+2);
        }

        static void FreshPackets(string name)
        {
            int baseline=0;
            Add(name,()=>{Drain();baseline=received;nextSample=0;},()=>
            {
                Need(session.IsRunning && hardware.Chair.Armed && !hardware.Chair.Faulted,"Fresh resumed gameplay must remain armed and running.");
                if(EditorApplication.timeSinceStartup>=nextSample)
                {session.Advance(.05f);nextSample=EditorApplication.timeSinceStartup+.04;}
                return received>=baseline+3;
            },3);
        }

        static void CheckStopped(bool notice=true)
        {
            Need(session.State==DiveState.Paused && !session.IsResuming,"Hardware failure must pause this same session.");
            Need(hardware.Chair.Faulted && !hardware.Chair.Armed,"Hardware fault must latch and stop streaming.");
            Need(!hardware.Haptics.Playing,"Hardware pause must stop tactile game events.");
            Need(session.ui && session.ui.pausePanel && session.ui.pausePanel.gameObject.activeInHierarchy,"The actual pause panel must be visible.");
            if(notice)
            {
                Need(!string.IsNullOrWhiteSpace(session.PauseNotice),"Hardware pause must explain the recovery action.");
                var caption=session.ui.pausePanel.transform.Find("Russian title")?.GetComponent<Text>();
                Need(caption && caption.isActiveAndEnabled && caption.text==session.PauseNotice,"Recovery notice must be visible in the real pause panel.");
            }
            frozen=session.Elapsed;Drain();settledPackets=received;
        }

        static void CheckCountdown()
        {
            Need(session.IsResuming && session.State==DiveState.Countdown,"Explicit Continue must start a resume countdown.");
            Need(!hardware.Chair.Armed && !hardware.Haptics.Playing,"Countdown must not emit motion or tactile game events.");
            Need(!string.IsNullOrWhiteSpace(session.PauseNotice),"Recovery notice must persist until resumed gameplay.");
            Need(Mathf.Abs(session.Elapsed-frozen)<.0001f,"Resume must retain the attempt position.");
        }

        static void CompleteCountdown()
        {
            session.ManualSimulation=true;session.Advance(3.01f);session.Advance(.05f);
            Need(session.State==DiveState.Playing && hardware.Chair.Armed && !hardware.Chair.Faulted,"Completed recovery countdown must rearm.");
            Need(string.IsNullOrEmpty(session.PauseNotice),"Notice must clear only after successful resume.");
        }

        static void BuildSteps()
        {
            FreshPackets("Start sends valid bounded CRC packets to the owned ephemeral receiver");
            Add("A real 0.8-second fresh-sample timeout pauses the actual game with visible notice",()=>
            {
                Thread.Sleep(800);hardware.Chair.Poll();CheckStopped();
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(CapturePath));
            });
            WaitQuiet("Paused route and haptics stay frozen; timeout cannot silently restart",.25,true);
            Add("Press X while unfocused, then hold it across focus recovery",()=>
            {
                session.ManualSimulation=false;session.SendMessage("OnApplicationFocus",false);Button(true);
            });
            WaitQuiet("Unfocused X cannot rearm the timed-out output",.15);
            Add("Restore focus without a new input edge",()=>session.SendMessage("OnApplicationFocus",true));
            WaitQuiet("Focus return and held X do not automatically resume or rearm",.15);
            Add("Release X and request Continue through the actual UI button",()=>
            {
                Button(false);session.ManualSimulation=true;
                session.ui.ActivePrimary.onClick.Invoke();CheckCountdown();session.Advance(2.8f);
            });
            WaitQuiet("Continue preserves the attempt and emits no packets during the three-second countdown",.2);
            Add("Complete UI recovery countdown",CompleteCountdown);
            FreshPackets("UI recovery produces fresh valid bounded packets again");

            Add("A second timeout survives focus loss before the first Poll",()=>
            {
                Thread.Sleep(800);
                // This ordering reproduces focus callbacks winning the race against Update/Poll.
                session.SendMessage("OnApplicationFocus",false);
                hardware.SendMessage("OnApplicationFocus",false);
                hardware.Chair.Poll();CheckStopped();
            });
            Add("Restore focus after the second failure",()=>session.SendMessage("OnApplicationFocus",true));
            WaitQuiet("Second fault also stays stopped after focus recovery",.2,true);
            Add("A distinct XR X edge requests recovery through the real input action",()=>
            {session.ManualSimulation=false;Button(false);Button(true);});
            Add("Observe X resume and retain the recovery notice",()=>{},()=>
            {
                if(!session.IsResuming)return false;
                CheckCountdown();Button(false);session.ManualSimulation=true;return true;
            },2);
            WaitQuiet("X recovery also waits for its countdown before output",.15);
            Add("Complete X recovery countdown",CompleteCountdown);
            FreshPackets("Repeated timeout recovery restores fresh valid output");

            Add("Pause again after timeout and request another explicit recovery",()=>
            {
                Thread.Sleep(800);hardware.Chair.Poll();CheckStopped();
            });
            WaitQuiet("Settle a fresh frame before testing countdown freshness",.15);
            Add("Begin recovery with the real Update running",()=>
            {session.ui.ActivePrimary.onClick.Invoke();CheckCountdown();session.ManualSimulation=false;});
            Add("Inject a 0.4-second frame gap inside the recovery countdown",()=>Thread.Sleep(400));
            Add("A stale recovery frame cancels countdown without arming",()=>{},()=>
            {
                if(session.State!=DiveState.Paused)return false;
                session.ManualSimulation=true;frozen=session.Elapsed;
                Need(!session.IsResuming && !hardware.Chair.Armed && !hardware.Haptics.Playing,"Stale countdown armed outputs.");
                Need(!string.IsNullOrWhiteSpace(session.PauseNotice),"Stale countdown lost its recovery notice.");
                return true;
            },2);
            WaitQuiet("Fresh frames alone cannot restart an interrupted recovery countdown",.2,true);
            Add("Explicit Continue remains available after interrupted recovery",()=>
            {session.ui.ActivePrimary.onClick.Invoke();CheckCountdown();CompleteCountdown();});
            FreshPackets("A new explicit recovery succeeds after the interrupted countdown");

            Add("A non-timeout invalid sample pauses and refuses automatic recovery",()=>
            {
                session.Advance(.3f);hardware.Chair.Poll();CheckStopped();
                session.ui.ActivePrimary.onClick.Invoke();
                Need(session.State==DiveState.Paused && !session.IsResuming && hardware.Chair.Faulted,"Non-timeout transport/sample faults must not clear through Continue.");
            });
            WaitQuiet("Denied recovery emits no motion or tactile events",.2,true);
            Add("Explicit motion OFF allows gameplay Continue despite the latched fault",()=>
            {
                hardware.Chair.SetEnabled(false);session.ui.ActivePrimary.onClick.Invoke();
                Need(session.IsResuming && !hardware.Chair.Enabled && !hardware.Chair.Armed,"Motion OFF must allow the existing manual Continue path.");
                session.Advance(3.01f);session.Advance(.05f);hardware.Chair.Poll();
                Need(session.IsRunning && !hardware.Chair.Armed && hardware.Haptics.Playing,"OFF/fault must not immediately pause resumed gameplay.");
                Need(string.IsNullOrEmpty(session.PauseNotice),"Successful OFF resume must clear the stale notice.");
                Drain();settledPackets=received;frozen=session.Elapsed;
            });
            double offUntil=0;
            Add("Gameplay progresses with motion OFF and no chair packets",()=>offUntil=EditorApplication.timeSinceStartup+.25,()=>
            {
                session.Advance(.02f);hardware.Chair.Poll();
                Need(session.IsRunning && !hardware.Chair.Armed && !hardware.Chair.Enabled,"Disabled chair fault interrupted gameplay.");
                Need(received==settledPackets,"Motion OFF unexpectedly emitted UDP.");
                if(EditorApplication.timeSinceStartup<offUntil)return false;
                Need(session.Elapsed>frozen,"OFF mode did not advance the actual route.");return true;
            });
        }

        static void Button(bool down)
        {
            using(var buffer=StateEvent.From(left,out var input))
            {
                ((ButtonControl)left["primaryButton"]).WriteValueIntoEvent(down?1f:0f,input);
                InputSystem.QueueEvent(input);
            }
            InputSystem.Update();InputSystem.Update();
        }

        static void Drain()
        {
            if(receiver==null)return;
            while(receiver.Available>0)
            {
                IPEndPoint source=null;var packet=receiver.Receive(ref source);
                Need(source!=null && IPAddress.IsLoopback(source.Address),"Unexpected non-loopback packet source.");
                Need(MemoryPacketSink.TryDecode(packet,out var command,out var error),"Invalid packet/CRC: "+error);
                Need(command.IsFinite && Mathf.Abs(command.Pitch)<=MotionCueLimits.Pitch+.001f && Mathf.Abs(command.Roll)<=MotionCueLimits.Roll+.001f,
                    "Resumed packet exceeded the declared finite game cue envelope.");
                received++;
            }
        }

        static void Log(string message,string trace,LogType type)
        {if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)errors.Add(message);}

        static void Finish(bool success,string detail)
        {
            Application.logMessageReceived-=Log;
            hardware?.Chair?.Disarm("Recovery regression completed");
            hardware?.Haptics?.SetPlaying(false);
            if(session)session.ManualSimulation=true;
            receiver?.Dispose();receiver=null;
            if(left!=null && left.added)InputSystem.RemoveDevice(left);left=null;
            InputSystem.RemoveLayout(Layout);
            if(running)Application.runInBackground=oldBackground;
            running=false;
            Directory.CreateDirectory("Library");
            File.WriteAllText(ReportPath,JsonUtility.ToJson(new Report
            {
                success=success,utc=DateTime.UtcNow.ToString("O"),detail=detail,
                lastStep=activeStep,udpPort=port,validatedPackets=received,checks=checks.ToArray(),errors=errors.ToArray()
            },true));
            if(File.Exists(Request))File.Delete(Request);
            if(File.Exists(Guard) && File.ReadAllText(Guard)==GuardText)File.Delete(Guard);
            SessionState.SetInt(ExitKey,success?0:1);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
            Debug.Log("[HardwareRecoveryRegressionCheck] "+(success?"PASS":"FAIL")+" — "+Path.GetFullPath(ReportPath)+" — "+detail);
        }

        [Serializable]sealed class Report
        {
            public bool success;
            public string utc,detail,lastStep;
            public int udpPort,validatedPackets;
            public string[] checks,errors;
        }
    }
}
