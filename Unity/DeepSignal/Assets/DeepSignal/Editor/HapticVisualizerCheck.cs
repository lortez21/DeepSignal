using System;
using System.Collections.Generic;
using System.IO;
using DeepSignal.Hardware;
using UnityEditor;
using UnityEngine;

namespace DeepSignal.Editor
{
    // Explicit native-Player smoke check, with no chair and no physical haptic devices.
    // SDK acceptance is recorded separately from a human's observation of the Visualizer.
    [InitializeOnLoad]
    public static class HapticVisualizerCheck
    {
        const string Request = "Library/DeepSignal.HapticVisualizer.request";
        const string ReportPath = "Library/DeepSignal.HapticVisualizer.json";
        static BhapticsOutput output;
        static HapticRouter router;
        static double deadline, nextStep, previewStarted;
        static bool preview;
        static int phase;
        static readonly List<string> checks = new();

        static HapticVisualizerCheck() => EditorApplication.update += Poll;

        [MenuItem("Deep Signal/Hardware/Check Player Visualizer (no devices)")]
        public static void Run() => Begin(false);

        [MenuItem("Deep Signal/Hardware/Preview Player Visualizer for 30 seconds (no devices)")]
        public static void Preview() => Begin(true);

        static void Begin(bool visualReview)
        {
            if (output != null) throw new InvalidOperationException("Visualizer check is already running");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before the standalone Visualizer check");
            checks.Clear();
            phase = 0;
            preview = visualReview;
            previewStarted = 0;
            deadline = EditorApplication.timeSinceStartup + 25;
            nextStep = 0;
            output = new BhapticsOutput();
            router = new HapticRouter(output);
            output.Initialize();
        }

        static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try
            {
                if (File.Exists(Request) && output == null)
                {
                    // Never initialise a second native connection while the game owns one.
                    if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                    string command;
                    try { command = File.ReadAllText(Request).Trim(); }
                    catch (IOException) { return; }
                    File.Delete(Request);
                    Begin(string.Equals(command, "preview", StringComparison.OrdinalIgnoreCase));
                }
                if (output == null) return;
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Play mode started during standalone check");
                output.Refresh();
                Need(output.ConnectedCount == 0, "Physical haptic devices are connected; preview-only check cancelled");
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new InvalidOperationException("Player did not become ready or the check timed out");
                if (!output.Ready || EditorApplication.timeSinceStartup < nextStep) return;
                if (preview) { PreviewStep(); return; }
                nextStep = EditorApplication.timeSinceStartup + .8;

                if (phase == 0)
                {
                    Need(output.PlayerConnected && output.PreviewOnly && !output.HasPhysicalDevices,
                        "Player transport and physical-device status must remain distinct");
                    router.Arm(true);
                    router.SetPlaying(true);
                    checks.Add("Native Player connected with zero physical devices; preview-only status is explicit.");
                    Send("left recoil", () => router.Fire(true));
                }
                else if (phase == 1) Send("right recoil", () => router.Fire(false));
                else if (phase == 2) Send("hull impact", () => router.Impact(0));
                else if (phase == 3) Send("engine pattern", () => output.Play("engine_pulse", .1f, 0));
                else if (phase == 4) Send("current pattern", () => output.Play("current_wave", .15f, 0));
                else if (phase == 5)
                {
                    router.SetPlaying(false);
                    int accepted = output.Accepted, rejected = output.Rejected;
                    router.Fire(true); router.Fire(false); router.Impact(0); router.Advance(.1f, 180);
                    Need(output.Accepted == accepted && output.Rejected == rejected,
                        "Paused routing must not submit new SDK requests");
                    checks.Add("Pause calls StopAll and suppresses shots, impacts and ambient requests.");
                }
                else if (phase == 6)
                {
                    router.SetPlaying(true);
                    for (int i = 0; i < 6; i++) router.Advance(.05f, 0);
                    Send("live recoil after resume", () => router.Fire(true));
                    checks.Add("Resume uses the existing Player connection without a manual arm action.");
                }
                else
                {
                    router.Arm(false);
                    int accepted = output.Accepted, rejected = output.Rejected;
                    router.Fire(false); router.Impact(0);
                    Need(output.Accepted == accepted && output.Rejected == rejected,
                        "Disabled routing must not submit new SDK requests");
                    checks.Add("Disable stops output and suppresses subsequent events; no event queue is replayed.");
                    Finish(true, "Native SDK requests accepted; inspect the official Haptic Visualizer separately.");
                    return;
                }
                phase++;
            }
            catch (InvalidOperationException e) { Finish(false, e.Message); }
            catch (Exception e) { Finish(false, "Visualizer check failed: " + e.GetType().Name); }
        }

        static void PreviewStep()
        {
            double now = EditorApplication.timeSinceStartup;
            if (previewStarted == 0)
            {
                Need(output.PreviewOnly && !output.HasPhysicalDevices,
                    "Visual review requires a connected Player and zero physical devices");
                previewStarted = now;
                deadline = now + 35;
                router.Arm(true); router.SetPlaying(true);
                checks.Add("DEMONSTRATIVE VISUAL REVIEW: 30 seconds, zero physical devices, no chair output.");
                checks.Add("Uses the game native adapter and deployed event IDs. Held motor pulses are review fixtures, not gameplay timing.");
            }
            if (now - previewStarted >= 30)
            {
                Finish(true, "30-second native Visualizer demonstration finished; all effects stopped. No physical hardware tested.");
                return;
            }
            nextStep = now + .6;
            float angle = phase * 24f % 360;
            Send("rotating hull event", () => output.Play("hull_impact", .4f, angle));
            Send("alternating recoil event", () => output.Play(phase % 2 == 0 ? "weapon_left" : "weapon_right", .35f, 0));
            if (phase % 5 == 0)
                Send("ambient event", () => output.Play(phase % 10 == 0 ? "engine_pulse" : "current_wave", .2f, angle));

            // SDK 2.8.2's default direct-motor layout: Vest=32, Hand/Foot=3,
            // Head=4, Glove=8. These held preview fixtures are never sent to devices:
            // Poll refreshes and cancels on any physical device before every step.
            var vest = new int[32];
            int column = phase % 4;
            for (int i = 0; i < vest.Length; i++) if (i % 4 == column) vest[i] = 35;
            Send("held vest preview fixture", () => output.Pulse(HapticPosition.Vest, vest, 700));
            var glove = new[] { 20, 40, 30, 20, 20, 35, 0, 0 };
            Send("held left glove fixture", () => output.Pulse(HapticPosition.GloveL, glove, 700));
            Send("held right glove fixture", () => output.Pulse(HapticPosition.GloveR, glove, 700));
            Send("held hands fixture", () => output.Pulse(phase % 2 == 0 ? HapticPosition.HandL : HapticPosition.HandR, new[] { 30, 25, 20 }, 700));
            Send("held feet fixture", () => output.Pulse(phase % 2 == 0 ? HapticPosition.FootL : HapticPosition.FootR, new[] { 20, 25, 30 }, 700));
            phase++;
        }

        static void Send(string name, Action action)
        {
            int accepted = output.Accepted, rejected = output.Rejected;
            action();
            Need(output.Accepted > accepted && output.Rejected == rejected,
                "SDK did not accept the " + name + " request without physical devices");
            checks.Add("SDK accepted " + name + " with zero physical devices.");
        }

        static void Need(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        static void Finish(bool success, string detail)
        {
            var report = new Report
            {
                success = success, utc = DateTime.UtcNow.ToString("O"), detail = detail,
                demonstrativePreview = preview,
                playerConnected = output?.PlayerConnected ?? false,
                physicalDeviceCount = output?.ConnectedCount ?? 0,
                accepted = output?.Accepted ?? 0, rejected = output?.Rejected ?? 0,
                status = output?.Status ?? "Not initialized", checks = checks.ToArray()
            };
            router?.SetPlaying(false); router?.Arm(false); output?.Dispose();
            output = null; router = null;
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log("[DeepSignal] Haptic Visualizer check: " + (success ? "passed" : "failed") + ". " + detail);
        }

        [Serializable] class Report
        {
            public bool success, playerConnected, demonstrativePreview;
            public int physicalDeviceCount, accepted, rejected;
            public string utc, detail, status;
            public string[] checks;
        }
    }
}
