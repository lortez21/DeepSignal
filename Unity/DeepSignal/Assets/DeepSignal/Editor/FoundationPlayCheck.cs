using System;
using System.IO;
using DeepSignal.Prototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace DeepSignal.Editor
{
    // Exercises the serialized bindings and running scene. This is not a headset test.
    [InitializeOnLoad]
    public static class FoundationPlayCheck
    {
        private const string Request = "Library/DeepSignal.PlayCheck.request";
        private static Keyboard keyboard;
        private static FoundationBench bench;
        private static int stage;
        private static double deadline;
        private static double nextAt;
        private static long stoppedFrames;
        private static Quaternion stoppedRotation;

        static FoundationPlayCheck()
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
                    EditorApplication.EnterPlaymode();
                    return;
                }
                if (keyboard == null)
                {
                    if (!EditorApplication.isPlaying || EditorApplication.isPaused || !File.Exists(Request)) return;
                    File.Delete(Request);
                    bench = UnityEngine.Object.FindFirstObjectByType<FoundationBench>();
                    if (bench == null) throw new Exception("Foundation scene is not running.");
                    if (bench.IsPaused || bench.IsPreviewRunning) throw new Exception("Start the check in a fresh Play session.");
                    keyboard = InputSystem.AddDevice<Keyboard>("DeepSignal validation keyboard");
                    stage = 0;
                    deadline = EditorApplication.timeSinceStartup + 10;
                    Queue(Key.Enter);
                    nextAt = EditorApplication.timeSinceStartup + 0.2;
                    return;
                }
                if (!EditorApplication.isPlaying) throw new Exception("Play mode exited during verification.");
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Play input check timed out at stage " + stage);
                if (EditorApplication.timeSinceStartup < nextAt) return;
                switch (stage)
                {
                    case 0:
                        Require(bench.IsPreviewRunning, "Enter binding did not start preview.");
                        Queue();
                        stage = 1;
                        nextAt = EditorApplication.timeSinceStartup + 0.5;
                        break;
                    case 1:
                        Require(bench.PreviewFrameCount >= 3, "No frames reached the running scene.");
                        Require(Quaternion.Angle(Quaternion.identity, bench.previewChair.localRotation) > 0.01f,
                            "Decoded commands did not move the virtual chair.");
                        string screenshot = Path.GetFullPath("../../Captures/FoundationPlay.png");
                        ScreenCapture.CaptureScreenshot(screenshot);
                        Queue(Key.Escape);
                        stage = 2;
                        nextAt = EditorApplication.timeSinceStartup + 0.2;
                        break;
                    case 2:
                        Require(bench.IsPaused && !bench.IsPreviewRunning, "Pause did not stop preview.");
                        stoppedFrames = bench.PreviewFrameCount;
                        stoppedRotation = bench.previewChair.localRotation;
                        Queue();
                        stage = 3;
                        nextAt = EditorApplication.timeSinceStartup + 0.35;
                        break;
                    case 3:
                        Require(bench.PreviewFrameCount == stoppedFrames, "Frames were accepted while paused.");
                        Require(Quaternion.Angle(stoppedRotation, bench.previewChair.localRotation) < 0.001f,
                            "Preview moved while paused.");
                        Queue(Key.Escape);
                        stage = 4;
                        nextAt = EditorApplication.timeSinceStartup + 0.2;
                        break;
                    case 4:
                        Require(!bench.IsPaused && !bench.IsPreviewRunning, "Unpause must not automatically restart preview.");
                        Queue();
                        stage = 5;
                        nextAt = EditorApplication.timeSinceStartup + 0.2;
                        break;
                    case 5:
                        Queue(Key.Enter);
                        stage = 6;
                        nextAt = EditorApplication.timeSinceStartup + 0.3;
                        break;
                    case 6:
                        Require(bench.IsPreviewRunning && bench.PreviewFrameCount > stoppedFrames,
                            "Explicit restart did not resume local frames.");
                        Queue();
                        bench.enabled = false;
                        Require(!bench.IsPreviewRunning, "Disabling the component did not stop output.");
                        bench.enabled = true;
                        Require(!bench.IsPreviewRunning, "Re-enabling the component restarted output.");
                        WriteReport(true, "PASS: virtual keyboard -> serialized bindings -> scene; start, decoded chair motion, pause, no auto-resume, explicit restart, disable. No OS keyboard, headset, UDP or hardware test.");
                        Cleanup();
                        EditorApplication.ExitPlaymode();
                        break;
                }
            }
            catch (Exception exception)
            {
                WriteReport(false, exception.ToString());
                Cleanup();
                Debug.LogException(exception);
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            }
        }
        private static void Queue(params Key[] keys) { InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); }
        private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
        private static void Cleanup()
        {
            if (bench != null) bench.StopPreview("PREVIEW OFF");
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            bench = null;
        }
        private static void WriteReport(bool success, string detail)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/DeepSignal.PlayCheck.json", JsonUtility.ToJson(new Report
            { success = success, utc = DateTime.UtcNow.ToString("O"), detail = detail }, true));
            Debug.Log("Deep Signal Play check: " + detail);
        }
        [Serializable] private sealed class Report
        { public bool success; public string utc; public string detail; }
    }
}
