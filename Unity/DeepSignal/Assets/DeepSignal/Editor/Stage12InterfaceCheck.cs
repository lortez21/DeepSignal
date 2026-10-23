using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DeepSignal.Audio;
using DeepSignal.Gameplay;
using DeepSignal.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class Stage12InterfaceCheck
    {
        const string Request = "Library/DeepSignal.Stage12Check.request";
        const string Folder = "../../Captures/Unity_Stage12";
        static bool running, hadMusic, hadEffects, oldBackground, capture=true;
        static float oldMusic, oldEffects, frozen;
        static int phase, inputStep;
        static double deadline, next;
        static DiveSession session;
        static Keyboard keyboard;
        static readonly List<string> checks = new(), errors = new();
        static Stage12InterfaceCheck()
        {
            EditorApplication.update += Poll;
            Application.logMessageReceived += (m, stack, type) => { if (running && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)) errors.Add(m); };
        }
        static void Need(bool value, string detail) { if (!value) throw new Exception(detail); }
        static void Poll()
        {
            try
            {
                if (File.Exists(Request) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
                { EditorSceneManager.OpenScene(MainMenuSetup.MenuPath); EditorApplication.EnterPlaymode(); return; }
                if (!running && File.Exists(Request) && EditorApplication.isPlaying)
                {
                    capture=File.ReadAllText(Request).Trim()!="validate";
                    File.Delete(Request); running = true; phase = 0; checks.Clear(); errors.Clear(); deadline = EditorApplication.timeSinceStartup + 180;
                    hadMusic = PlayerPrefs.HasKey("DeepSignal.Music"); hadEffects = PlayerPrefs.HasKey("DeepSignal.Effects"); oldMusic = MainMenuPanel.Music; oldEffects = MainMenuPanel.Effects;
                    oldBackground = Application.runInBackground; Application.runInBackground = true; EditorApplication.isPaused = false;
                    Directory.CreateDirectory(Folder);
                }
                if (!running || !EditorApplication.isPlaying) return;
                Need(EditorApplication.timeSinceStartup < deadline, "Stage 12 check timed out");
                if (phase == 5) { InputCheck(); return; }
                var menu = Object.FindFirstObjectByType<MainMenuPanel>();
                var audio = DiveAudioDirector.Current;
                if (phase == 0)
                {
                    if (!menu || Time.timeSinceLevelLoad < 1) return;
                    menu.pointer.ManualSimulation = true; menu.pointer.SendMessage("OnApplicationFocus", true); audio.SendMessage("OnApplicationFocus", true);
                    Need(menu.enabled && menu.home.activeSelf && !menu.settings.activeSelf, "Default page wrong");
                    var viewport = menu.pointer.view.WorldToViewportPoint(menu.transform.position);
                    Need(viewport.z > 0 && viewport.x > .05f && viewport.x < .7f && viewport.y > .25f && viewport.y < .75f, "Main menu moved away from the player's seated view: " + viewport);
                    Need(menu.musicLevel && menu.effectsLevel, "Volume bars not connected");
                    Need(menu.start.GetComponentInChildren<Text>().text == "Start", "Start caption wrong");
                    Need(menu.options.GetComponentInChildren<Text>().text == "Settings" && menu.exit.GetComponentInChildren<Text>().text == "Exit", "Home labels wrong");
                    NoRussian(menu.home); Capture(menu.pointer.view, menu.transform, "MainMenu");
                    var ray = To(menu.pointer.view, menu.options.transform);
                    menu.pointer.Cancel(); menu.pointer.Process(ray, true, true); menu.pointer.Process(ray, false, true);
                    Need(menu.home.activeSelf, "Held trigger selected Settings on arrival");
                    Click(menu, menu.options); Need(menu.settings.activeSelf && !menu.home.activeSelf, "Settings did not open"); NoRussian(menu.settings);
                    Capture(menu.pointer.view, menu.transform, "Settings");
                    Click(menu, menu.back); Click(menu, menu.options);
                    Need(audio.CueCounts.ContainsKey(SoundCue.UIHover) && audio.CueCounts.ContainsKey(SoundCue.UIClick) && audio.CueCounts.ContainsKey(SoundCue.UIBack), "UI sounds not wired: " + string.Join(",", audio.CueCounts.Keys));
                    Click(menu, menu.musicDown); Need(Mathf.Abs(MainMenuPanel.Music - Mathf.Clamp01(oldMusic - .1f)) < .011f, "Music change not saved"); CheckLevel(menu.musicLevel, MainMenuPanel.Music);
                    Click(menu, menu.effectsDown); Need(Mathf.Abs(MainMenuPanel.Effects - Mathf.Clamp01(oldEffects - .1f)) < .011f, "Effects change not saved"); CheckLevel(menu.effectsLevel, MainMenuPanel.Effects);
                    for (int i = 0; i < 15; i++) { Click(menu, menu.musicDown); Click(menu, menu.effectsDown); }
                    Need(MainMenuPanel.Music == 0 && MainMenuPanel.Effects == 0, "Lower volume limit"); CheckLevel(menu.musicLevel, 0); CheckLevel(menu.effectsLevel, 0);
                    audio.TickAudio(1); Need(audio.MusicLevel == 0, "Music not muted by new controls");
                    for (int i = 0; i < 15; i++) { Click(menu, menu.musicUp); Click(menu, menu.effectsUp); }
                    Need(MainMenuPanel.Music == 1 && MainMenuPanel.Effects == 1, "Upper volume limit"); CheckLevel(menu.musicLevel, 1); CheckLevel(menu.effectsLevel, 1);
                    Restore(); menu.Refresh(); Click(menu, menu.back); Need(menu.home.activeSelf, "Back failed");
                    menu.pointer.Process(ray, false, true); menu.pointer.Process(ray, true, true); menu.pointer.Process(ray, true, false); menu.pointer.Process(ray, false, true);
                    Need(menu.home.activeSelf, "Tracking loss clicked a button");
                    checks.Add("English Home/Settings labels; ray release and tracking-loss guards; all volume buttons, 0/100 limits, live segmented bars, saved values and mixer; hover/click/back audio.");
                    Click(menu, menu.start); Need(menu.gateway.Busy, "Start did not load Dive"); phase = 1; return;
                }
                if (phase == 1)
                {
                    session = Object.FindFirstObjectByType<DiveSession>(); if (!session || !session.Initialized || session.State != DiveState.Countdown) return;
                    session.ManualSimulation = true; session.SendMessage("OnApplicationFocus", true); audio.SendMessage("OnApplicationFocus", true);
                    Need(session.ui.sceneGateway.FadeAlpha == 0 && session.Elapsed == 0, "Route started before fade ended");
                    session.Advance(3.01f); session.Advance(42); session.DamageHull(12); session.Advance(.1f); session.TogglePause();
                    var ui = session.ui; var pause = ui.pausePanel;
                    Need(pause && pause.gameObject.activeInHierarchy && !ui.menuContent.activeSelf && !ui.hud.gameObject.activeSelf, "Pause/result visibility conflict");
                    Need(pause.path.text == $"{session.Progress * 100:0}%" && pause.hull.text == "88%" && pause.time.text == "0:42 / 8:00", "Pause shows placeholder values"); CheckLevel(pause.route, session.Progress);
                    Need(pause.resume.GetComponentInChildren<Text>().text == "Resume" && pause.mainMenu.GetComponentInChildren<Text>().text == "Main Menu", "Pause button translation wrong");
                    frozen = session.Elapsed; var ship = session.ship.position; session.Advance(5);
                    Need(session.Elapsed == frozen && session.ship.position == ship && !session.leftGun.TryFire(), "Pause did not stop gameplay");
                    Capture(session.playerCamera, pause.transform, "Pause");
                    var ray = To(session.playerCamera, pause.resume.transform); ui.CancelPointer(); ui.ProcessRay(ray, true, true); ui.ProcessRay(ray, false, true); Need(session.State == DiveState.Paused, "Held-on-open resumed");
                    ui.ProcessRay(ray, false, true); ui.ProcessRay(ray, true, true); ui.ProcessRay(ray, true, false); ui.ProcessRay(ray, false, true); Need(session.State == DiveState.Paused, "Tracking loss resumed");
                    Click(ui, ui.ActivePrimary); Need(session.State == DiveState.Countdown && !pause.gameObject.activeSelf && ui.countdownGroup.activeSelf, "Resume did not enter countdown");
                    session.Advance(3.01f); int shots = session.rightGun.Shots; var aim = session.ship.TransformPoint(new Vector3(0, 1.5f, 30));
                    session.rightGun.Tick(.3f, aim, true, true); Need(session.rightGun.Shots == shots, "Held trigger fired immediately after resume");
                    session.rightGun.Tick(.3f, aim, false, true); session.rightGun.Tick(.3f, aim, true, true); Need(session.rightGun.Shots == shots + 1, "Release failed to rearm weapon");
                    session.SendMessage("OnApplicationFocus", false); session.SendMessage("OnApplicationFocus", true); Need(session.State == DiveState.Paused, "Focus return resumed automatically");
                    Click(ui, ui.ActivePrimary); session.Advance(3.01f);
                    Need(!Object.FindFirstObjectByType<DiveMotionPreview>().EnabledByOperator, "New UI enabled motion preview");
                    checks.Add("Start/fade/countdown; live pause values; no HUD/result overlap; route and weapons frozen; new Resume ray, countdown and release-before-fire; tracking/focus recovery stays paused; motion remains disabled.");
                    session.ManualSimulation = false; keyboard = InputSystem.AddDevice<Keyboard>("Stage12 UI input check"); inputStep = 0; phase = 5; next = EditorApplication.timeSinceStartup + .1; return;
                }
                if (phase == 2)
                {
                    for (int i = 0; i < 100 && session.IsRunning; i++) { session.Advance(.2f); foreach (var enemy in session.Enemies) if (enemy.CanBeHit) enemy.TakeHit(100); }
                    if (session.IsRunning) return;
                    Need(session.State == DiveState.Victory && session.Elapsed == 480 && session.Spawned == DiveSession.Waves.Length, "Full route did not reach victory");
                    Need(session.ui.menuContent.activeSelf && !session.ui.pausePanel.gameObject.activeSelf && session.ui.title.text == "БАЗА ДОСТИГНУТА", "Approved victory panel changed/hidden");
                    Capture(session.playerCamera, null, "Victory"); Click(session.ui, session.ui.primary);
                    Need(session.State == DiveState.Countdown && session.Hull == 100 && session.Elapsed == 0 && session.Score == 0, "Victory retry reset failed");
                    session.Advance(3.01f); session.Advance(20); session.DamageHull(100);
                    Need(session.State == DiveState.Defeat && session.ui.menuContent.activeSelf && !session.ui.pausePanel.gameObject.activeSelf && session.ui.title.text == "СВЯЗЬ ПОТЕРЯНА", "Approved defeat panel changed/hidden");
                    Capture(session.playerCamera, null, "Defeat"); Click(session.ui, session.ui.primary);
                    Need(session.State == DiveState.Countdown && session.Hull == 100 && session.Elapsed == 0 && session.Enemies.Count == 0, "Defeat retry reset failed");
                    session.Advance(3.01f); session.TogglePause(); Click(session.ui, session.ui.ActiveSecondary); Need(session.ui.sceneGateway.Busy, "New Main Menu button not connected");
                    checks.Add($"Full 480s route / {DiveSession.Waves.Length} spawns; approved Russian victory/defeat panels preserved; both result retries reset state; new pause Main Menu button starts scene transition."); phase = 3; return;
                }
                if (phase == 3)
                {
                    if (!menu || menu.gateway.Busy || Time.timeSinceLevelLoad < 1) return;
                    menu.pointer.ManualSimulation = true;
                    Need(menu.home.activeSelf && !menu.settings.activeSelf && menu.enabled, "Return did not reset menu");
                    Need(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1 && Object.FindObjectsByType<DiveAudioDirector>(FindObjectsSortMode.None).Length == 1, "Scene transition leaked audio");
                    Click(menu, menu.options); CheckLevel(menu.musicLevel, MainMenuPanel.Music); CheckLevel(menu.effectsLevel, MainMenuPanel.Effects); Click(menu, menu.back);
                    Need(errors.Count == 0, string.Join("\n", errors));
                    Click(menu, menu.exit); checks.Add("Return to Home/Settings remains usable; one audio director/listener; Exit button invoked Editor stop path (standalone Application.Quit remains for the build test)."); Finish(true, string.Join("\n", checks));
                }
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }
        static void InputCheck()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            switch (inputStep++)
            {
                case 0: InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); break;
                case 1: Need(session.State == DiveState.Paused && session.ui.pausePanel.gameObject.activeSelf, "Escape did not open new pause"); frozen = session.Elapsed; InputSystem.QueueStateEvent(keyboard, new KeyboardState()); break;
                case 2: Need(session.Elapsed == frozen, "Paused Update advanced route"); InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.X)); break;
                case 3: Need(session.State == DiveState.Countdown && !session.ui.pausePanel.gameObject.activeSelf, "X did not resume through countdown"); InputSystem.QueueStateEvent(keyboard, new KeyboardState()); break;
                default:
                    session.ManualSimulation = true; session.Advance(3.01f); InputSystem.RemoveDevice(keyboard); keyboard = null;
                    checks.Add("Actual Update/input: Escape opens white pause; X closes it and resumes through countdown."); phase = 2; return;
            }
            next = EditorApplication.timeSinceStartup + .15;
        }
        static void CheckLevel(MenuLevelDisplay level, float value) { int n = Mathf.RoundToInt(value * level.segments.Length); Need(level.segments.Count(s => s.color == level.active) == n, "Segmented indicator differs from its real value"); }
        static void NoRussian(GameObject page) { foreach (var t in page.GetComponentsInChildren<Text>()) Need(!Regex.IsMatch(t.text, "[А-Яа-яЁё]"), "Untranslated Home/Settings text: " + t.text); }
        static Ray To(Camera camera, Transform target) { Canvas.ForceUpdateCanvases(); return new Ray(camera.transform.position, target.position - camera.transform.position); }
        static void Click(MainMenuPanel menu, Button b) { var ray = To(menu.pointer.view, b.transform); menu.pointer.Process(ray, false, true); menu.pointer.Process(ray, true, true); menu.pointer.Process(ray, false, true); }
        static void Click(DiveInterface ui, Button b) { var ray = To(session.playerCamera, b.transform); ui.ProcessRay(ray, false, true); ui.ProcessRay(ray, true, true); ui.ProcessRay(ray, false, true); }
        static void Restore() { if (hadMusic) PlayerPrefs.SetFloat("DeepSignal.Music", oldMusic); else PlayerPrefs.DeleteKey("DeepSignal.Music"); if (hadEffects) PlayerPrefs.SetFloat("DeepSignal.Effects", oldEffects); else PlayerPrefs.DeleteKey("DeepSignal.Effects"); PlayerPrefs.Save(); }
        static void Finish(bool success, string detail)
        {
            if (!running) return; Restore(); Application.runInBackground = oldBackground; running = false;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard); keyboard = null;
            File.WriteAllText("../../Docs/Tests/Stage12_PlayMode.json", JsonUtility.ToJson(new Report { success = success, detail = detail, errors = errors.ToArray(), utc = DateTime.UtcNow.ToString("O") }, true));
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }
        static void Capture(Camera camera, Transform panel, string name)
        {
            if(!capture)return;
            var position = camera.transform.position; var fov = camera.fieldOfView; var aspect = camera.aspect;
            var data = camera.GetUniversalAdditionalCameraData(); var aa = data.antialiasing; var quality = data.antialiasingQuality;
            try
            {
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;
                camera.fieldOfView = 52; camera.aspect = 16f / 9f; Render(camera, name + "_Overview", 1920, 1080);
                if (panel)
                {
                    camera.transform.position = new Vector3(panel.position.x, panel.position.y, position.z); camera.fieldOfView = name == "Pause" ? 45 : 43; camera.aspect = 1200f / 1360f;
                    Render(camera, name + "_Detail", 1200, 1360);
                }
            }
            finally { camera.transform.position = position; camera.fieldOfView = fov; camera.aspect = aspect; data.antialiasing = aa; data.antialiasingQuality = quality; }
        }
        static void Render(Camera camera, string name, int w, int h)
        {
            Canvas.ForceUpdateCanvases(); var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); var old = RenderTexture.active; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try { RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt }); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); File.WriteAllBytes(Folder + "/" + name + ".png", tex.EncodeToPNG()); }
            finally { RenderTexture.active = old; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); }
        }
        [Serializable] class Report { public bool success; public string detail, utc; public string[] errors; }
    }
}
