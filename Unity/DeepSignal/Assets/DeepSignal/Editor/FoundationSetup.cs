using System;
using System.IO;
using DeepSignal.Motion;
using DeepSignal.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using Unity.XR.CoreUtils;
using Object = UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class FoundationSetup
    {
        private const string Base = "Assets/DeepSignal";
        private const string ScenePath = Base + "/Scenes/FoundationBench.unity";
        private const string Request = "Library/DeepSignal.Setup.request";
        private const string ReportPath = "Logs/DeepSignal.Foundation.json";
        private static FutuRiftMemoryOutput probe;
        private static double deadline;
        private static double stoppedAt;
        private static long stoppedCount;
        private static int stage;
        private static bool busy;
        private static Camera captureCamera;
        private static readonly MotionCommand ProbeCommand = new MotionCommand(
            BitConverter.ToSingle(new byte[] { 253, 254, 255, 63 }, 0), -2f);

        static FoundationSetup()
        {
            EditorApplication.update += Poll;
            AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
            EditorApplication.quitting += Cleanup;
        }

        private static void Cleanup() { probe?.End(); }
        private static void Poll()
        {
            if (busy) { PollProbe(); return; }
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating
                || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            Setup();
        }

        [MenuItem("Deep Signal/Prepare foundation and verify local plugin")]
        public static void Setup()
        {
            if (busy) return;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Exit Play mode before preparing the scene.");
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isDirty)
                        throw new InvalidOperationException("Save open scene changes before setup.");
                EnsureFolders();
                ConfigureXR();
                if (!File.Exists(ScenePath)) BuildScene();
                else
                {
                    EditorSceneManager.OpenScene(ScenePath);
                    captureCamera = Camera.main;
                }
                VerifyLimiter();
                probe = new FutuRiftMemoryOutput();
                if (probe.Latest.Count != 0 || probe.IsRunning)
                    throw new Exception("Preview must initially be off.");
                probe.Submit(ProbeCommand);
                probe.Begin();
                stage = 0;
                deadline = EditorApplication.timeSinceStartup + 8;
                busy = true;
                Debug.Log("Deep Signal: checking vendor packets in memory; no network or COM output.");
            }
            catch (Exception exception) { Fail(exception); }
        }

        private static void EnsureFolders()
        {
            foreach (string folder in new[] { "Scenes", "Materials", "Settings", "Settings/InputReferences" })
                Directory.CreateDirectory(Base + "/" + folder);
            AssetDatabase.Refresh();
        }

        private static void ConfigureXR()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, Base + "/Settings/XRGeneralSettings.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            var group = BuildTargetGroup.Standalone;
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            var settings = perTarget.SettingsForBuildTarget(group);
            settings.InitManagerOnStart = true;
            if (!XRPackageMetadataStore.AssignLoader(settings.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group))
                throw new Exception("OpenXR loader assignment failed.");
            FeatureHelpers.RefreshFeatures(group);
            var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openxr == null) throw new Exception("OpenXR settings were not created.");
            var touch = openxr.GetFeature<OculusTouchControllerProfile>();
            var plus = openxr.GetFeature<MetaQuestTouchPlusControllerProfile>();
            if (touch == null || plus == null) throw new Exception("Touch profiles were not discovered.");
            touch.enabled = true;
            plus.enabled = true;
            openxr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.productName = "Deep Signal";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
                new[] { GraphicsDeviceType.Direct3D11 });
            EditorUtility.SetDirty(touch);
            EditorUtility.SetDirty(plus);
            EditorUtility.SetDirty(openxr);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(perTarget);
            AssetDatabase.SaveAssets();
        }

        private static InputActionAsset CreateControls()
        {
            string path = Base + "/Settings/FoundationControls.inputactions";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
            var controls = ScriptableObject.CreateInstance<InputActionAsset>();
            controls.name = "FoundationControls";
            var tracking = controls.AddActionMap("Tracking");
            AddPose(tracking, "Head", "<XRHMD>", "centerEyePosition", "centerEyeRotation");
            AddPose(tracking, "Left", "<XRController>{LeftHand}", "pointerPosition", "pointerRotation");
            AddPose(tracking, "Right", "<XRController>{RightHand}", "pointerPosition", "pointerRotation");
            var bench = controls.AddActionMap("Bench");
            bench.AddAction("LeftFire", InputActionType.Value, "<XRController>{LeftHand}/trigger", expectedControlLayout: "Axis");
            bench.AddAction("RightFire", InputActionType.Value, "<XRController>{RightHand}/trigger", expectedControlLayout: "Axis");
            bench.AddAction("Preview", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton")
                .AddBinding("<Keyboard>/enter");
            bench.AddAction("Pause", InputActionType.Button, "<XRController>{LeftHand}/primaryButton")
                .AddBinding("<Keyboard>/escape");
            File.WriteAllText(path, controls.ToJson());
            Object.DestroyImmediate(controls);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        }
        private static void AddPose(InputActionMap map, string name, string device, string position, string rotation)
        {
            map.AddAction(name + "Position", InputActionType.Value, device + "/" + position, expectedControlLayout: "Vector3");
            map.AddAction(name + "Rotation", InputActionType.Value, device + "/" + rotation, expectedControlLayout: "Quaternion");
            map.AddAction(name + "State", InputActionType.Value, device + "/trackingState", expectedControlLayout: "Integer");
            map.AddAction(name + "Tracked", InputActionType.Value, device + "/isTracked", expectedControlLayout: "Button");
        }
        private static InputActionProperty Action(InputActionAsset asset, string name)
        {
            string path = Base + "/Settings/InputReferences/" + name + ".asset";
            var reference = AssetDatabase.LoadAssetAtPath<InputActionReference>(path);
            if (reference == null)
            {
                reference = InputActionReference.Create(asset.FindAction("Tracking/" + name, true));
                AssetDatabase.CreateAsset(reference, path);
            }
            return new InputActionProperty(reference);
        }
        private static void Track(GameObject target, InputActionAsset controls, string name)
        {
            var driver = target.AddComponent<TrackedPoseDriver>();
            driver.positionInput = Action(controls, name + "Position");
            driver.rotationInput = Action(controls, name + "Rotation");
            driver.trackingStateInput = Action(controls, name + "State");
            driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        }

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.24f, 0.3f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.015f, 0.035f, 0.055f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.018f;
            var light = new GameObject("Key light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.6f;
            light.transform.rotation = Quaternion.Euler(45, -25, 0);
            var dark = Material("Hull", new Color(0.09f, 0.14f, 0.19f));
            var floor = Material("Floor", new Color(0.055f, 0.08f, 0.1f));
            var teal = Material("Teal", new Color(0.08f, 0.65f, 0.72f));
            var orange = Material("Amber", new Color(0.95f, 0.48f, 0.14f));
            var controls = CreateControls();
            var root = new GameObject("XR Origin - seated PC VR");
            var origin = root.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);
            offset.transform.localPosition = new Vector3(0, 1.25f, 0);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(offset.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 80;
            camera.fieldOfView = 70;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<UniversalAdditionalCameraData>();
            Track(cameraObject, controls, "Head");
            origin.Camera = camera;
            origin.Origin = root;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 1.25f;
            var left = new GameObject("Left aim pose");
            left.transform.SetParent(offset.transform, false);
            Track(left, controls, "Left");
            var right = new GameObject("Right aim pose");
            right.transform.SetParent(offset.transform, false);
            Track(right, controls, "Right");

            var bench = new GameObject("Foundation bench - MEMORY ONLY").AddComponent<FoundationBench>();
            bench.controls = controls;
            Box("Floor", new Vector3(0, -0.1f, 6), new Vector3(16, 0.2f, 20), floor);
            Box("Dashboard placeholder", new Vector3(0, 0.55f, 0.8f), new Vector3(2.5f, 0.25f, 0.7f), dark);
            for (int z = 1; z <= 12; z++)
                Box("Range marking", new Vector3(0, 0.006f, z), new Vector3(8, 0.012f, 0.025f), dark);

            Turret("Left", -0.8f, left.transform, teal, dark, controls, bench);
            Turret("Right", 0.8f, right.transform, orange, dark, controls, bench);
            foreach (float x in new[] { -0.8f, 0.8f })
            {
                var target = Box("Test target", new Vector3(x, 1f, 7), new Vector3(0.8f, 0.8f, 0.15f), teal);
                var behaviour = target.AddComponent<PrototypeTarget>();
                behaviour.counter = Label("HITS 0", new Vector3(x, 1.65f, 6.9f), 0.035f, Color.white);
            }
            var pedestal = Box("Preview pedestal", new Vector3(-2.8f, 0.3f, 4.5f), new Vector3(1.25f, 0.6f, 1.1f), dark);
            var chair = new GameObject("Decoded FutuRIFT tilt - not connected to camera");
            chair.transform.position = pedestal.transform.position + Vector3.up * 0.5f;
            var seat = Box("Preview seat", chair.transform.position, new Vector3(0.55f, 0.1f, 0.55f), orange);
            seat.transform.SetParent(chair.transform, true);
            var back = Box("Preview back", chair.transform.position + new Vector3(0, 0.28f, 0.23f), new Vector3(0.55f, 0.6f, 0.1f), orange);
            back.transform.SetParent(chair.transform, true);
            bench.previewChair = chair.transform;
            bench.statusLabel = Label("PREVIEW OFF\nPITCH 0.0   ROLL 0.0\nLOCAL FRAMES 0\nNO UDP / NO SERIAL",
                new Vector3(-2.8f, 2.25f, 4.5f), 0.022f, new Color(0.45f, 0.9f, 1f));
            Label("DEEP SIGNAL", new Vector3(0, 3.2f, 7.5f), 0.085f, Color.white);
            Label("TECHNICAL PROTOTYPE / NOT FINAL ART", new Vector3(0, 2.65f, 7.5f), 0.028f, new Color(0.4f, 0.8f, 0.9f));
            Label("TRIGGERS: FIRE     X: PAUSE\nY: LOCAL MOTION PREVIEW\nDESKTOP: MOUSE BUTTONS / ESC / ENTER",
                new Vector3(0, 0.28f, 3.1f), 0.014f, Color.white);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            captureCamera = camera;
            Selection.activeGameObject = bench.gameObject;
            AssetDatabase.SaveAssets();
        }

        private static void Turret(string hand, float x, Transform pose, Material accent, Material hull,
            InputActionAsset controls, FoundationBench bench)
        {
            Box(hand + " mount", new Vector3(x, 0.7f, 1.1f), new Vector3(0.3f, 0.6f, 0.3f), hull);
            var pivot = new GameObject(hand + " external turret");
            pivot.transform.position = new Vector3(x, 1f, 1.1f);
            var parent = new GameObject(hand + " fixed mount reference");
            pivot.transform.SetParent(parent.transform, true);
            var barrel = Box(hand + " barrel", pivot.transform.position + new Vector3(0, 0, 0.35f), new Vector3(0.14f, 0.14f, 0.7f), hull);
            barrel.transform.SetParent(pivot.transform, true);
            var tip = Box(hand + " muzzle", pivot.transform.position + new Vector3(0, 0, 0.75f), new Vector3(0.18f, 0.18f, 0.12f), accent);
            tip.transform.SetParent(pivot.transform, true);
            var muzzle = new GameObject("Shot origin").transform;
            muzzle.SetParent(pivot.transform, false);
            muzzle.localPosition = new Vector3(0, 0, 0.85f);
            var tracer = new GameObject(hand + " shot tracer").AddComponent<LineRenderer>();
            tracer.positionCount = 2;
            tracer.startWidth = 0.015f;
            tracer.endWidth = 0.008f;
            tracer.sharedMaterial = accent;
            tracer.enabled = false;
            var turret = pivot.AddComponent<PrototypeTurret>();
            turret.bench = bench;
            turret.aimSource = pose;
            turret.muzzle = muzzle;
            turret.controls = controls;
            turret.hand = hand;
            turret.tracer = tracer;
        }
        private static Material Material(string name, Color color)
        {
            string path = Base + "/Materials/Prototype_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
        private static GameObject Box(string name, Vector3 position, Vector3 scale, Material material)
        {
            var result = GameObject.CreatePrimitive(PrimitiveType.Cube);
            result.name = name;
            result.transform.position = position;
            result.transform.localScale = scale;
            result.GetComponent<Renderer>().sharedMaterial = material;
            return result;
        }
        private static TextMesh Label(string text, Vector3 position, float size, Color color)
        {
            var label = new GameObject(text.Split('\n')[0]).AddComponent<TextMesh>();
            label.transform.position = position;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<Renderer>().sharedMaterial = label.font.material;
            label.fontSize = 80;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            label.text = text;
            return label;
        }

        private static void VerifyLimiter()
        {
            var limiter = new PreviewLimiter();
            if (limiter.TryStep(new MotionCommand(float.NaN, 0), 0.02f, out _))
                throw new Exception("NaN was accepted.");
            if (limiter.TryStep(new MotionCommand(0, float.PositiveInfinity), 0.02f, out _))
                throw new Exception("Infinity was accepted.");
            limiter.TryStep(new MotionCommand(100, -100), 10f, out MotionCommand first);
            if (Mathf.Abs(first.Pitch - 0.5f) > 0.0001f || Mathf.Abs(first.Roll + 0.5f) > 0.0001f)
                throw new Exception("Frame-time spike bypassed slew limiting.");
            for (int i = 0; i < 100; i++) limiter.TryStep(new MotionCommand(100, -100), 0.1f, out _);
            if (limiter.Current.Pitch != 4f || limiter.Current.Roll != -3f)
                throw new Exception("Preview limits failed.");
            if (MemoryPacketSink.TryDecode(new byte[4], out _, out _))
                throw new Exception("A truncated packet was accepted.");
        }
        private static void PollProbe()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Local encoder timeout.");
                var packet = probe.Latest;
                if (packet.Error != null) throw new Exception(packet.Error);
                if (stage == 0 && packet.Count >= 3)
                {
                    AssertCommand(packet.Command, ProbeCommand);
                    probe.End();
                    stoppedCount = probe.Latest.Count;
                    stoppedAt = EditorApplication.timeSinceStartup;
                    stage = 1;
                }
                else if (stage == 1 && EditorApplication.timeSinceStartup - stoppedAt >= 0.35)
                {
                    if (probe.Latest.Count != stoppedCount) throw new Exception("Frames accepted after End.");
                    probe.Submit(new MotionCommand(-1f, 1.5f));
                    probe.Begin();
                    stage = 2;
                }
                else if (stage == 2 && packet.Count >= stoppedCount + 3)
                {
                    AssertCommand(packet.Command, new MotionCommand(-1f, 1.5f));
                    probe.End();
                    busy = false;
                    Capture();
                    Directory.CreateDirectory("Logs");
                    File.WriteAllText(ReportPath, JsonUtility.ToJson(new Report
                    {
                        success = true, utc = DateTime.UtcNow.ToString("O"), frames = packet.Count,
                        detail = "OpenXR configured; vendor encoder, escaping, CRC, stop/restart and limiter checked IN MEMORY. No UDP/COM. Headset not tested."
                    }, true));
                    Debug.Log("Deep Signal foundation: PASS. Report: " + ReportPath);
                }
            }
            catch (Exception exception) { Fail(exception); }
        }
        private static void AssertCommand(MotionCommand actual, MotionCommand expected)
        {
            if (Math.Abs(actual.Pitch - expected.Pitch) > 0.00001f || Math.Abs(actual.Roll - expected.Roll) > 0.00001f)
                throw new Exception("Encoded motion axes differ from the requested values.");
        }
        private static void Capture()
        {
            if (captureCamera == null) return;
            string path = Path.GetFullPath("../../Captures/FoundationBench.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var renderTexture = new RenderTexture(1600, 900, 24);
            renderTexture.Create();
            var old = RenderTexture.active;
            var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(captureCamera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = renderTexture });
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = old;
                renderTexture.Release();
                Object.DestroyImmediate(renderTexture);
                Object.DestroyImmediate(texture);
            }
        }
        private static void Fail(Exception exception)
        {
            probe?.End();
            busy = false;
            Directory.CreateDirectory("Logs");
            File.WriteAllText(ReportPath, JsonUtility.ToJson(new Report
            { success = false, utc = DateTime.UtcNow.ToString("O"), detail = exception.ToString() }, true));
            Debug.LogException(exception);
        }
        [Serializable] private sealed class Report
        {
            public bool success;
            public string utc;
            public long frames;
            public string detail;
        }
    }
}
