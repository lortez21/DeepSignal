using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;
using Object = UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class UnderwaterStageSetup
    {
        public const string ScenePath = "Assets/DeepSignal/Scenes/Underwater_Stage04.unity";
        private const string Request = "Library/DeepSignal.ArtStage.request";
        private const string Report = "Logs/DeepSignal.ArtStage.json";
        private const string Root = "Assets/DeepSignal";
        private static bool busy;
        static UnderwaterStageSetup() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (busy || !File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string operation;
            try { operation = File.ReadAllText(Request).Trim(); File.Delete(Request); }
            catch (IOException) { return; }
            busy = true;
            try
            {
                if (operation == "import") ArtImportSetup.Prepare();
                else if (operation == "orient") ArtImportSetup.OrientExisting();
                else if (operation == "build") Build();
                else if (operation == "capture") CaptureAll();
                else if (operation == "diagnose") Diagnose();
                else if (operation == "validate") Validate();
                else throw new Exception("Unknown stage operation: " + operation);
                File.WriteAllText(Report, JsonUtility.ToJson(new Status { success = true, operation = operation, detail = "Stage 3-4 only. No hardware output or combat implementation.", utc = DateTime.UtcNow.ToString("O") }, true));
            }
            catch (Exception e)
            {
                File.WriteAllText(Report, JsonUtility.ToJson(new Status { success = false, operation = operation, detail = e.ToString(), utc = DateTime.UtcNow.ToString("O") }, true));
                Debug.LogException(e);
            }
            finally { busy = false; }
        }
        [MenuItem("Deep Signal/Art/Build underwater stage 04")]
        public static void Build()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new Exception("Save open scene edits before rebuilding the art stage.");
            Directory.CreateDirectory(Root + "/Art/SceneMaterials");
            Directory.CreateDirectory(Root + "/Art/SceneMeshes");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.25f, .40f, .42f);
            RenderSettings.ambientEquatorColor = new Color(.16f, .25f, .27f);
            RenderSettings.ambientGroundColor = new Color(.07f, .12f, .13f);
            RenderSettings.ambientIntensity = 1;
            RenderSettings.reflectionIntensity = .45f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.10f, .23f, .26f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .035f;
            var ship = new GameObject("DS07 - stationary art review").transform;
            Place("Vessel", Vector3.zero, Vector3.zero, Vector3.one, ship);
            Place("Turret", new Vector3(-2, 1.04f, .30f), Vector3.zero, Vector3.one, ship).name = "Left external turret";
            Place("Turret", new Vector3(2, 1.04f, .30f), Vector3.zero, Vector3.one, ship).name = "Right external turret";
            CreateXR(ship);
            var env = new GameObject("First underwater passage - stage 04").transform;
            Ground(env);
            UnityEngine.Random.InitState(3407);
            for (int row = 0; row < 12; row++)
                foreach (int side in new[] { -1, 1 })
                {
                    float z = -12 + row * 7.0f;
                    float x = side * (15.5f + UnityEngine.Random.Range(-1.8f, 2.8f));
                    var wall = Place("Rock" + ((row * 2 + (side > 0 ? 1 : 0)) % 6 + 1).ToString("00"),
                        new Vector3(x, -3.0f, z), new Vector3(UnityEngine.Random.Range(-18, 18), UnityEngine.Random.Range(0, 360), UnityEngine.Random.Range(-12, 12)),
                        new Vector3(UnityEngine.Random.Range(2.2f, 4.8f), UnityEngine.Random.Range(3.8f, 7.5f), UnityEngine.Random.Range(3f, 5.5f)), env);
                    var bound = wall.GetComponentInChildren<Renderer>().bounds;
                    float intrusion = side > 0 ? 7 - bound.min.x : bound.max.x + 7;
                    if (intrusion > 0) wall.transform.position += Vector3.right * side * intrusion;
                }
            for (int i = 0; i < 20; i++)
            {
                float x = UnityEngine.Random.Range(-13f, 13f), z = UnityEngine.Random.Range(5f, 72f);
                Place("Rock" + (i % 6 + 1).ToString("00"), new Vector3(x, -4.2f, z),
                    new Vector3(0, UnityEngine.Random.Range(0, 360), 0), Vector3.one * UnityEngine.Random.Range(.4f, 1.3f), env);
            }
            Place("StationArch", new Vector3(0, -4.1f, 27), new Vector3(0, -8, 3), Vector3.one * 1.85f, env);
            Place("StationSupport", new Vector3(-7.4f, -4.2f, 12), new Vector3(0, 18, -5), new Vector3(1.2f, 1.65f, 1.2f), env);
            Place("StationSupport", new Vector3(7.3f, -4.2f, 35), new Vector3(0, -22, 8), Vector3.one * 1.7f, env);
            Place("StationTruss", new Vector3(-7, 1.1f, 16), new Vector3(0, 8, 5), new Vector3(1.25f, 1.25f, 3), env);
            Place("StationPipe", new Vector3(6.3f, -2.1f, 19), new Vector3(0, -6, 9), new Vector3(1.4f, 1.4f, 4), env);
            Place("StationWreck", new Vector3(-4.8f, -3.75f, 20), new Vector3(0, 30, 0), Vector3.one * 1.8f, env);
            Place("StationBulkhead", new Vector3(6.4f, -3.4f, 9), new Vector3(9, -26, -10), Vector3.one * 1.5f, env);
            for (int i = 0; i < 7; i++)
                Place("SeabedDecor", new Vector3((i % 2 == 0 ? -1 : 1) * UnityEngine.Random.Range(4f, 8f), -4.0f, 8 + i * 7),
                    new Vector3(0, i * 53, 0), Vector3.one * UnityEngine.Random.Range(.8f, 1.5f), env);
            var samples = new GameObject("Creature scale and Swim preview - no AI").transform;
            Place("Rammer", new Vector3(-2.8f, -.2f, 13), new Vector3(0, 150, -5), Vector3.one * .8f, samples);
            Place("Hunter", new Vector3(3.0f, 1.2f, 20), new Vector3(0, 205, 3), Vector3.one * .8f, samples);
            LightAt("Filtered light from above", LightType.Directional, new Vector3(0, 12, 0), new Vector3(58, -25, 0), new Color(.4f, .76f, .8f), 1.6f, 80, 40, true);
            LightAt("Soft water bounce", LightType.Directional, Vector3.zero, new Vector3(-25, 155, 0), new Color(.28f, .54f, .58f), .65f, 80, 40, false);
            LightAt("Cabin soft instrument fill", LightType.Point, new Vector3(0, 1.45f, -.65f), Vector3.zero, new Color(.24f, .65f, .72f), .75f, 4, 60, false);
            LightAt("Cabin warm practical", LightType.Point, new Vector3(-.8f, 1.5f, -.9f), Vector3.zero, new Color(1f, .65f, .36f), .42f, 3, 60, false);
            foreach (int side in new[] { -1, 1 })
                LightAt("DS07 searchlight " + side, LightType.Spot, new Vector3(side * 1.4f, 1.18f, 1.5f), new Vector3(9, side * 6, 0),
                    new Color(.65f, .85f, .8f), 7f, 42, 48, true);
            LightAt("Station amber beacon", LightType.Point, new Vector3(-6.5f, .6f, 12), Vector3.zero, new Color(1f, .37f, .08f), 4f, 12, 60, false);
            LightAt("Distant station blue light", LightType.Point, new Vector3(1, 3, 29), Vector3.zero, new Color(.08f, .63f, .75f), 5f, 15, 60, false);
            AddParticles(env);
            AddVolume();
            AddReviewCamera("Review_Exterior", new Vector3(6.5f, 5.8f, 10), new Vector3(0, .7f, -1), 58);
            AddReviewCamera("Review_Environment", new Vector3(0, 2.8f, 7), new Vector3(0, .5f, 27), 68);
            AddReviewCamera("Review_Creatures", new Vector3(-.5f, .7f, 8), new Vector3(-2.8f, .0f, 13), 46);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = ship.gameObject;
            var sv = SceneView.lastActiveSceneView;
            if (sv) sv.LookAt(new Vector3(0, .8f, 7), Quaternion.Euler(10, 0, 0), 12);
            Debug.Log("Stage 04 assembled. Stationary art preview; no combat, route or physical output.");
        }
        private static GameObject Place(string asset, Vector3 pos, Vector3 rot, Vector3 scale, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArtImportSetup.Root + "/Prefabs/" + asset + ".prefab");
            if (!prefab) throw new Exception("Missing prepared prefab: " + asset);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos; obj.transform.localEulerAngles = rot; obj.transform.localScale = scale;
            return obj;
        }
        private static void CreateXR(Transform ship)
        {
            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(Root + "/Settings/FoundationControls.inputactions");
            var root = new GameObject("XR Origin - seated art stage");
            root.transform.SetParent(ship, false); root.transform.localPosition = new Vector3(0, 0, -.65f);
            var origin = root.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset"); offset.transform.SetParent(root.transform, false);
            offset.transform.localPosition = new Vector3(0, 1.53f, 0);
            var cameraObject = new GameObject("Main Camera"); cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(offset.transform, false);
            var camera = cameraObject.AddComponent<Camera>(); SetupCamera(camera, 70);
            cameraObject.AddComponent<AudioListener>();
            Track(cameraObject, controls, "Head");
            foreach (string hand in new[] { "Left", "Right" })
            {
                var pose = new GameObject(hand + " controller pose - aiming in stage 05");
                pose.transform.SetParent(offset.transform, false); Track(pose, controls, hand);
            }
            origin.Camera = camera; origin.Origin = root; origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 1.53f;
            var preview = root.AddComponent<DeepSignal.Prototype.ArtStagePreview>();
            preview.controls = controls; preview.view = camera.transform;
        }
        private static void Track(GameObject obj, InputActionAsset controls, string name)
        {
            var pose = obj.AddComponent<TrackedPoseDriver>();
            pose.positionInput = new InputActionProperty(AssetDatabase.LoadAssetAtPath<InputActionReference>(Root + "/Settings/InputReferences/" + name + "Position.asset"));
            pose.rotationInput = new InputActionProperty(AssetDatabase.LoadAssetAtPath<InputActionReference>(Root + "/Settings/InputReferences/" + name + "Rotation.asset"));
            pose.trackingStateInput = new InputActionProperty(AssetDatabase.LoadAssetAtPath<InputActionReference>(Root + "/Settings/InputReferences/" + name + "State.asset"));
            pose.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        }
        private static void SetupCamera(Camera camera, float fov)
        {
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = RenderSettings.fogColor;
            camera.nearClipPlane = .035f; camera.farClipPlane = 130; camera.fieldOfView = fov;
            camera.allowHDR = true;
            var data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }
        private static void AddReviewCamera(string name, Vector3 pos, Vector3 target, float fov)
        {
            var camera = new GameObject(name).AddComponent<Camera>(); SetupCamera(camera, fov);
            camera.transform.position = pos; camera.transform.LookAt(target); camera.enabled = false;
        }
        private static void LightAt(string name, LightType type, Vector3 pos, Vector3 rot, Color color, float intensity, float range, float angle, bool shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.type = type; light.transform.position = pos; light.transform.eulerAngles = rot;
            light.color = color; light.intensity = intensity; light.range = range; light.spotAngle = angle;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = .65f;
            light.shadowBias = .025f; light.shadowNormalBias = .15f;
        }
        private static Material SceneMaterial(string name, Color color)
        {
            string path = Root + "/Art/SceneMaterials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", .12f);
            return mat;
        }
        private static void Ground(Transform parent)
        {
            const int nx = 45, nz = 65;
            var verts = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[verts.Length];
            var triangles = new List<int>();
            for (int z = 0; z <= nz; z++) for (int x = 0; x <= nx; x++)
            {
                int i = z * (nx + 1) + x; float px = -45 + x * 2, pz = -25 + z * 2;
                float y = -4.5f + Mathf.PerlinNoise(px * .09f + 25, pz * .08f + 20) * .8f;
                verts[i] = new Vector3(px, y, pz); uv[i] = new Vector2(px * .2f, pz * .2f);
                if (x < nx && z < nz) triangles.AddRange(new[] { i, i + nx + 1, i + 1, i + 1, i + nx + 1, i + nx + 2 });
            }
            string path = Root + "/Art/SceneMeshes/Seabed.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) { mesh = new Mesh { name = "Seabed - initial passage" }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear(); mesh.vertices = verts; mesh.uv = uv; mesh.triangles = triangles.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Silt seabed"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = SceneMaterial("Seabed", new Color(.105f, .15f, .13f));
            go.AddComponent<MeshCollider>().sharedMesh = mesh; EditorUtility.SetDirty(mesh);
        }
        private static void AddParticles(Transform parent)
        {
            var go = new GameObject("Slow suspended particles - basic stage atmosphere"); go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0, 1, 18);
            var particles = go.AddComponent<ParticleSystem>(); var main = particles.main;
            main.startLifetime = 30; main.startSpeed = .025f; main.startSize = new ParticleSystem.MinMaxCurve(.008f, .027f);
            main.startColor = new Color(.38f, .64f, .65f, .28f); main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission; emission.rateOverTime = 15;
            var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(23, 12, 45);
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            string path = Root + "/Art/SceneMaterials/Silt.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", Color.white); mat.SetFloat("_Surface", 1);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = 3000;
            renderer.sharedMaterial = mat;
            particles.Simulate(22, true, true, true);
        }
        private static void AddVolume()
        {
            string path = Root + "/Art/SceneMaterials/UnderwaterVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path);
                var tone = profile.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
                var bloom = profile.Add<Bloom>(true); bloom.intensity.value = .22f; bloom.threshold.value = 1.2f;
                var color = profile.Add<ColorAdjustments>(true); color.postExposure.value = .45f; color.contrast.value = 8; color.saturation.value = -8;
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
            }
            var volume = new GameObject("Underwater color and restrained bloom").AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = profile;
        }
        [MenuItem("Deep Signal/Art/Capture stage 04 views")]
        public static void CaptureAll()
        {
            if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
            string folder = Path.GetFullPath("../../Captures/Unity_Stage04"); Directory.CreateDirectory(folder);
            var camera = Camera.main;
            Capture(camera, Path.Combine(folder, "01_Cockpit.png"));
            var rot = camera.transform.localRotation;
            camera.transform.localRotation = Quaternion.Euler(12, -27, 0);
            Capture(camera, Path.Combine(folder, "02_Cockpit_Left.png")); camera.transform.localRotation = rot;
            foreach (string name in new[] { "Review_Exterior", "Review_Environment", "Review_Creatures" })
                Capture(GameObject.Find(name).GetComponent<Camera>(), Path.Combine(folder, name + ".png"));
        }
        private static void Capture(Camera camera, string path)
        {
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); target.Create();
            var previous = RenderTexture.active; var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image); }
        }
        private static void Diagnose()
        {
            string folder = Path.GetFullPath("../../Captures/Unity_Stage04/Diagnostics"); Directory.CreateDirectory(folder);
            var cam = Camera.main;
            var data = cam.GetUniversalAdditionalCameraData(); bool post = data.renderPostProcessing;
            var glasses = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.sharedMaterials.Any(m=>m && m.renderQueue>=3000) && r.name.Contains("Glass")).ToArray();
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var shadows = lights.Select(l=>l.shadows).ToArray();
            bool fog = RenderSettings.fog;
            var lines = new List<string>();
            lines.Add("Camera " + cam.transform.position + " " + cam.transform.eulerAngles);
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.name.Contains("Vessel") || r.name.Contains("Rock01")))
            {
                lines.Add(r.name + " " + r.bounds.ToString());
                foreach (var m in r.sharedMaterials) lines.Add(m.name + " | " + m.shader.name + " | " + m.GetColor("_BaseColor") + " | texture=" + AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap")) + " | scale=" + m.GetTextureScale("_BaseMap"));
            }
            try
            {
                data.renderPostProcessing=false;
                Capture(cam, Path.Combine(folder,"NoPost.png"));
                foreach(var r in glasses)r.enabled=false;
                Capture(cam,Path.Combine(folder,"NoGlass.png"));
                RenderSettings.fog=false;
                for(int i=0;i<lights.Length;i++)lights[i].shadows=LightShadows.None;
                Capture(cam,Path.Combine(folder,"NoShadowsNoFog.png"));
            }
            finally
            {
                data.renderPostProcessing=post;RenderSettings.fog=fog;
                foreach(var r in glasses)r.enabled=true;
                for(int i=0;i<lights.Length;i++)lights[i].shadows=shadows[i];
            }
            File.WriteAllLines(Path.Combine(folder,"diagnostic.txt"),lines);
        }
        public static void Validate()
        {
            var assets = new List<AssetResult>();
            foreach (string json in Directory.GetFiles(ArtImportSetup.Root + "/Data", "*.json"))
            {
                var info = JsonUtility.FromJson<ArtImportSetup.AssetInfo>(File.ReadAllText(json));
                string path = ArtImportSetup.Root + "/Models/" + info.name + ".fbx";
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var test = Object.Instantiate(source); test.name = "Validation temporary " + info.name;
                try
                {
                    var renderers = test.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0) throw new Exception(info.name + ": no renderers");
                    foreach (var r in renderers) foreach (var m in r.sharedMaterials)
                        if (!m || !m.shader || m.shader.name.Contains("Error") || !AssetDatabase.GetAssetPath(m).StartsWith(ArtImportSetup.Root + "/Materials/"))
                            throw new Exception(info.name + ": missing or unmapped game material/shader: " + r.name + " / " + (m ? m.name + " / " + AssetDatabase.GetAssetPath(m) : "null"));
                    var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
                    var checks = new List<string>();
                    if (info.name == "Turret" || info.name == "Vessel")
                    {
                        if (clips.Length == 0) throw new Exception(info.name + ": missing mechanical animation");
                        var parts = test.GetComponentsInChildren<Transform>();
                        if (info.name == "Turret")
                        {
                            foreach (string pivot in new[] { "Yaw_PIVOT", "Pitch_PIVOT", "Recoil_SLIDER" })
                                if (!parts.Any(p => p.name == pivot)) throw new Exception("Turret missing " + pivot);
                        }
                        foreach (var clip in clips)
                        {
                            clip.SampleAnimation(test, 0);
                            var initialRotation = parts.Select(p => p.localRotation).ToArray();
                            var initialPosition = parts.Select(p => p.localPosition).ToArray();
                            float angle = 0, distance = 0;
                            for (int sample = 1; sample <= 12; sample++)
                            {
                                clip.SampleAnimation(test, clip.length * sample / 13f);
                                for (int i = 0; i < parts.Length; i++)
                                {
                                    angle = Mathf.Max(angle, Quaternion.Angle(initialRotation[i], parts[i].localRotation));
                                    distance = Mathf.Max(distance, Vector3.Distance(initialPosition[i], parts[i].localPosition));
                                }
                            }
                            if (angle < .01f && distance < .001f) throw new Exception(info.name + ": mechanical clip has no movement");
                            checks.Add(clip.name + " mechanical rotation=" + angle.ToString("F2") + " translation=" + distance.ToString("F4"));
                        }
                    }
                    if (info.bones > 0)
                    {
                        foreach (string state in info.clips)
                        {
                            var clip = clips.FirstOrDefault(c => c.name.Contains(state));
                            if (!clip || clip.length <= 0) throw new Exception(info.name + ": missing " + state);
                            var skinned = test.GetComponentInChildren<SkinnedMeshRenderer>();
                            if (!skinned || skinned.bones.Length < 5) throw new Exception(info.name + ": skeleton missing");
                            var mesh = new Mesh();
                            clip.SampleAnimation(test, 0); skinned.BakeMesh(mesh); var a = mesh.vertices;
                            clip.SampleAnimation(test, clip.length * .68f); skinned.BakeMesh(mesh); var b = mesh.vertices;
                            float delta = 0;
                            for (int i = 0; i < a.Length; i++) delta = Mathf.Max(delta, (a[i] - b[i]).magnitude);
                            Object.DestroyImmediate(mesh);
                            if (delta < .0001f) throw new Exception(info.name + ": no visible deformation in " + state);
                            checks.Add(state + " displacement=" + delta.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }
                    var bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                    assets.Add(new AssetResult { name = info.name, renderers = renderers.Length, size = bounds.size, center = bounds.center, clips = clips.Select(c => c.name).ToArray(), checks = checks.ToArray() });
                }
                finally { Object.DestroyImmediate(test); }
            }
            string output = Path.GetFullPath("../../Docs/Tests/Unity_Stage03_04.json"); Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(new Validation { success = true, scope = "Imported FBX/materials/real skinned deformation. Editor only, not headset or platform.", assets = assets.ToArray() }, true));
        }
        [Serializable] private class Status { public bool success; public string operation, detail, utc; }
        [Serializable] private class AssetResult { public string name; public int renderers; public Vector3 size, center; public string[] clips, checks; }
        [Serializable] private class Validation { public bool success; public string scope; public AssetResult[] assets; }
    }
}
