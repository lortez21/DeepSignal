using System;
using System.Collections.Generic;
using System.IO;
using DeepSignal.Gameplay;
using DeepSignal.Hardware;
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
    // Exercises the actual Bench/Pause action and MonoBehaviour.Update, without devices or UDP.
    [InitializeOnLoad]
    public static class PauseInputRegressionCheck
    {
        const string Request="Library/DeepSignal.PauseInputCheck.request";
        const string HardwareGuard="Library/DeepSignal.HardwareTest.active";
        const string GuardText="Pause input regression: recording only; no physical devices or UDP.";
        const string ReportPath="../../Docs/Tests/PauseInput_20261116.json";
        const string Layout="DeepSignalPauseCheckController";
        static readonly List<Action> steps=new();
        static readonly List<string> checks=new(),errors=new();
        static DiveSession session;
        static InputDevice left;
        static bool running,oldBackground;
        static int step;
        static float frozen;
        static double next,deadline;

        static PauseInputRegressionCheck(){EditorApplication.update+=Poll;}

        [MenuItem("DeepSignal/Checks/Pause X input regression")]
        public static void RequestCheck()=>File.WriteAllText(Request,"check");

        static void Need(bool value,string message){if(!value)throw new Exception(message);}

        static void Poll()
        {
            try
            {
                if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
                if(!running && File.Exists(Request))
                {
                    if(!EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,"Save the active scene before the pause check.");
                        if(!File.Exists(HardwareGuard))File.WriteAllText(HardwareGuard,GuardText);
                        EditorSceneManager.OpenScene(MainMenuSetup.DivePath);
                        EditorApplication.EnterPlaymode();
                        return;
                    }
                    if(!EditorApplication.isPlaying)return;
                    session=Object.FindFirstObjectByType<DiveSession>();
                    if(!session || !session.Initialized)return;
                    File.Delete(Request);
                    running=true;checks.Clear();errors.Clear();steps.Clear();step=0;
                    oldBackground=Application.runInBackground;Application.runInBackground=true;
                    Application.logMessageReceived+=Log;
                    Need(DiveHardware.Current && DiveHardware.Current.Recording!=null && !DiveHardware.Current.Chair.Configured,
                        "Pause regression must run with recording output and no configured chair sender.");
                    InputSystem.RegisterLayout(@"{""name"":""DeepSignalPauseCheckController"",""extend"":""XRController"",""controls"":[{""name"":""primaryButton"",""layout"":""Button""}]}");
                    left=InputSystem.AddDevice(Layout);
                    InputSystem.SetDeviceUsage(left,"LeftHand");
                    session.ManualSimulation=true;session.SendMessage("OnApplicationFocus",true);
                    session.BeginAttempt();session.Advance(3.01f);
                    Need(session.State==DiveState.Playing,"Initial countdown failed.");
                    session.ManualSimulation=false;
                    BuildSteps();deadline=EditorApplication.timeSinceStartup+30;next=EditorApplication.timeSinceStartup+.1;
                }
                if(!running)return;
                Need(EditorApplication.isPlaying,"Play mode ended during the pause check.");
                Need(EditorApplication.timeSinceStartup<deadline,"Pause input regression timed out.");
                if(EditorApplication.timeSinceStartup<next)return;
                if(step>=steps.Count){Need(errors.Count==0,string.Join("; ",errors));Finish(true,"Synthetic left XR primaryButton exercised through the real action and Update; no physical devices.");return;}
                steps[step++]();next=EditorApplication.timeSinceStartup+.15;
            }
            catch(Exception e){Finish(false,e.ToString());}
        }

        static void BuildSteps()
        {
            steps.Add(()=>Button(true));
            steps.Add(()=>
            {
                Need(session.State==DiveState.Paused,"A left X edge processed before a second input update was lost.");
                frozen=session.Elapsed;Need(session.ui.pausePanel.gameObject.activeSelf,"Pause panel is hidden.");
                Button(true);
            });
            steps.Add(()=>
            {
                Need(session.State==DiveState.Paused && session.Elapsed==frozen,"Holding X toggled again or advanced the route.");
                Button(false);
            });
            steps.Add(()=>Button(true));
            steps.Add(()=>
            {
                Need(session.IsResuming && !session.ui.pausePanel.gameObject.activeSelf,"The second distinct X press did not resume.");
                var caption=session.ui.countdownGroup.transform.Find("Countdown label").GetComponent<Text>();
                Need(caption.text=="RESUMING" && session.ui.countdown.text!="0","Resume countdown is not clearly displayed.");
                Button(false);
            });
            steps.Add(()=>Button(true));
            steps.Add(()=>
            {
                Need(session.IsResuming && session.Elapsed==frozen,"Repeated X cancelled the resume countdown.");
                // Keep X held across countdown completion: it must not immediately pause again.
                session.Advance(3.01f);
                Need(session.State==DiveState.Playing && !session.IsResuming,"Resume did not finish.");
            });
            steps.Add(()=>
            {
                Need(session.State==DiveState.Playing,"Held X re-paused after the countdown.");Button(false);
                checks.Add("XR X: first press pauses; hold does not toggle; second press resumes; extra X during RESUMING does not cancel; hold through countdown does not re-pause.");
            });

            for(int i=0;i<3;i++)
            {
                steps.Add(()=>Button(true));
                steps.Add(()=>{Need(session.State==DiveState.Paused,"Repeated pause cycle failed.");Button(false);});
                steps.Add(()=>Button(true));
                steps.Add(()=>{Need(session.IsResuming,"Repeated resume cycle failed.");Button(false);session.Advance(3.01f);});
            }
            steps.Add(()=>
            {
                checks.Add("Three additional complete XR X pause/release/resume cycles passed.");
                session.SendMessage("OnApplicationFocus",false);frozen=session.Elapsed;
                Need(session.State==DiveState.Paused,"Focus loss did not pause.");Button(true);
            });
            steps.Add(()=>
            {
                Need(session.State==DiveState.Paused && session.Elapsed==frozen,"Input while unfocused resumed gameplay.");
                session.SendMessage("OnApplicationFocus",true);
            });
            steps.Add(()=>
            {
                Need(session.State==DiveState.Paused,"Focus return or a held button automatically resumed.");Button(false);
            });
            steps.Add(()=>Button(true));
            steps.Add(()=>
            {
                Need(session.IsResuming,"A fresh X after focus recovery did not resume.");Button(false);
                session.SendMessage("OnApplicationFocus",false);
                Need(session.State==DiveState.Paused && !session.IsResuming,"Focus loss did not interrupt resume countdown.");
                session.SendMessage("OnApplicationFocus",true);
            });
            steps.Add(()=>
            {
                Need(session.State==DiveState.Paused,"Interrupted resume continued on focus recovery.");
                session.ui.ActivePrimary.onClick.Invoke();
                Need(session.IsResuming,"The Resume UI button no longer works.");session.Advance(3.01f);
                checks.Add("Focus loss freezes play and cancels countdown; held X/focus recovery cannot auto-resume; a fresh X or the Resume button works.");
                session.SendMessage("OnApplicationPause",true);session.SendMessage("OnApplicationPause",false);
                Need(session.State==DiveState.Paused,"Application pause recovery auto-resumed.");
                Need(!DiveHardware.Current.Chair.Configured && DiveHardware.Current.Chair.Packets==0,"Test produced chair output.");
            });
        }

        static void Button(bool down)
        {
            using(var buffer=StateEvent.From(left,out var input))
            {
                ((ButtonControl)left["primaryButton"]).WriteValueIntoEvent(down?1f:0f,input);
                InputSystem.QueueEvent(input);
            }
            InputSystem.Update();
            // Intentionally update again before MonoBehaviour.Update. A queued action callback
            // must survive this; WasPressedThisFrame on the earlier update does not.
            InputSystem.Update();
        }

        static void Log(string message,string trace,LogType type)
        {if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)errors.Add(message);}

        static void Finish(bool success,string detail)
        {
            Application.logMessageReceived-=Log;
            if(running)Application.runInBackground=oldBackground;
            running=false;
            if(left!=null && left.added)InputSystem.RemoveDevice(left);left=null;
            InputSystem.RemoveLayout(Layout);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath,JsonUtility.ToJson(new Report{success=success,utc=DateTime.UtcNow.ToString("O"),detail=detail,checks=checks.ToArray(),errors=errors.ToArray()},true));
            if(File.Exists(Request))File.Delete(Request);
            // The Play-mode domain reload resets static fields; ownership lives in the marker.
            if(File.Exists(HardwareGuard) && File.ReadAllText(HardwareGuard)==GuardText)File.Delete(HardwareGuard);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        [Serializable]sealed class Report{public bool success;public string utc,detail;public string[] checks,errors;}
    }
}
