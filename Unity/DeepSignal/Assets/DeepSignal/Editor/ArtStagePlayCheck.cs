using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR;
using DeepSignal.Prototype;

namespace DeepSignal.Editor
{
    // Runs only on an explicit local request. Uses virtual input devices, never OS or chair input.
    [InitializeOnLoad]
    public static class ArtStagePlayCheck
    {
        private const string Request = "Library/DeepSignal.ArtPlayCheck.request";
        private static ArtStagePreview preview;
        private static Animator[] animators;
        private static float[] times;
        private static Mouse mouse;
        private static Keyboard keyboard;
        private static int stage;
        private static double next, deadline;

        static ArtStagePlayCheck()
        {
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
            EditorApplication.quitting += Cleanup;
        }
        private static void Tick()
        {
            try
            {
                if (File.Exists(Request) && !EditorApplication.isPlayingOrWillChangePlaymode
                    && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
                {
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != UnderwaterStageSetup.ScenePath)
                        throw new Exception("Open the stage 04 scene first.");
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (preview == null)
                {
                    if (!EditorApplication.isPlaying || EditorApplication.isPaused || !File.Exists(Request)) return;
                    File.Delete(Request);
                    preview = UnityEngine.Object.FindFirstObjectByType<ArtStagePreview>();
                    Require(preview && Camera.main, "Missing preview or main camera.");
                    Require(!XRSettings.isDeviceActive, "This automated check is for desktop mode only.");
                    Require(preview.controls.actionMaps.SelectMany(m => m.actions).All(a => a.enabled), "Pose input actions are not enabled.");
                    Require(Mathf.Abs(Camera.main.transform.position.y - 1.53f) < .01f, "Seated camera height changed.");
                    animators = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None);
                    Require(animators.Length == 2 && animators.All(a => a.runtimeAnimatorController), "Missing creature preview controllers.");
                    times = animators.Select(a => a.GetCurrentAnimatorStateInfo(0).normalizedTime).ToArray();
                    mouse = InputSystem.AddDevice<Mouse>("Deep Signal stage validation mouse");
                    keyboard = InputSystem.AddDevice<Keyboard>("Deep Signal stage validation keyboard");
                    stage = 0; next = EditorApplication.timeSinceStartup + .7;
                    deadline = EditorApplication.timeSinceStartup + 15;
                    return;
                }
                if (!EditorApplication.isPlaying) throw new Exception("Play mode ended during verification.");
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Stage preview test timed out.");
                if (EditorApplication.timeSinceStartup < next) return;
                if (stage == 0)
                {
                    for (int i = 0; i < animators.Length; i++)
                        Require(animators[i].GetCurrentAnimatorStateInfo(0).normalizedTime > times[i] + .01f, "Swim animation is not advancing.");
                    InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(120, 30), buttons = 2 });
                    stage = 1; next = EditorApplication.timeSinceStartup + .4;
                }
                else if (stage == 1)
                {
                    Require(Quaternion.Angle(Quaternion.identity, preview.view.localRotation) > 1, "Desktop look did not respond to mouse input.");
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                    stage = 2; next = EditorApplication.timeSinceStartup + .4;
                }
                else if (stage == 2)
                {
                    Require(Quaternion.Angle(Quaternion.identity, preview.view.localRotation) < .01f, "Desktop look reset failed.");
                    Require(UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                        .Where(x => x).All(x => !x.GetType().Name.Contains("FoundationBench") && !x.GetType().Name.Contains("FutuRift")), "Unexpected motion component in art scene.");
                    UnderwaterStageSetup.CaptureAll();
                    string screen = Path.GetFullPath("../../Captures/Unity_Stage04/00_GameView_Play.png");
                    ScreenCapture.CaptureScreenshot(screen);
                    stage = 3; next = EditorApplication.timeSinceStartup + .4;
                }
                else
                {
                    preview.enabled = false;
                    Require(preview.controls.actionMaps.SelectMany(m => m.actions).All(a => !a.enabled), "Pose inputs remained enabled after preview shutdown.");
                    Write(true, "PASS: seated camera, enabled pose bindings, both Swim controllers advancing, virtual mouse look and R reset, input cleanup. No motion components. Editor desktop only; no headset or chair validation.");
                    Cleanup(); EditorApplication.ExitPlaymode();
                }
            }
            catch (Exception e)
            {
                if (File.Exists(Request)) File.Delete(Request);
                Write(false, e.ToString()); Cleanup(); Debug.LogException(e);
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            }
        }
        private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
        private static void Cleanup()
        {
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            mouse = null; keyboard = null; preview = null;
        }
        private static void Write(bool success, string detail)
        {
            string path = Path.GetFullPath("../../Docs/Tests/Unity_Stage04_Play.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(new Result { success = success, detail = detail, utc = DateTime.UtcNow.ToString("O") }, true));
        }
        [Serializable] private class Result { public bool success; public string detail, utc; }
    }
}
