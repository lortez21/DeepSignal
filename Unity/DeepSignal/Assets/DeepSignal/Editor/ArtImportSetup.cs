using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeepSignal.Editor
{
    public static class ArtImportSetup
    {
        public const string Root = "Assets/DeepSignal/Art";
        [Serializable] public class MaterialInfo
        {
            public string name;
            public float[] color, emission;
            public float metallic, smoothness, emissionStrength;
            public bool glass;
        }
        [Serializable] public class AssetInfo
        {
            public string name, collection;
            public int resolution, meshes, triangles, bones;
            public MaterialInfo[] materials;
            public string[] clips;
        }
        public static Color ColorOf(float[] value) => new Color(value[0], value[1], value[2], value.Length > 3 ? value[3] : 1);
        private static string Safe(string text) => string.Concat(text.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_'));

        public static void Prepare()
        {
            foreach (string folder in new[] { "Materials", "Prefabs", "Controllers" }) Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string json in Directory.GetFiles(Root + "/Data", "*.json"))
            {
                var info = JsonUtility.FromJson<AssetInfo>(File.ReadAllText(json));
                string basePath = Root + "/Textures/" + info.name + "_BaseColor.png";
                string normalPath = Root + "/Textures/" + info.name + "_Normal.png";
                ConfigureTexture(basePath, false, info.resolution);
                ConfigureTexture(normalPath, true, info.resolution);
                var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
                var normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                var maps = new Dictionary<string, Material>();
                foreach (var data in info.materials)
                {
                    string path = Root + "/Materials/" + info.name + "_" + Safe(data.name) + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!material)
                    {
                        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        AssetDatabase.CreateAsset(material, path);
                    }
                    material.name = Path.GetFileNameWithoutExtension(path);
                    material.SetFloat("_Metallic", data.metallic);
                    material.SetFloat("_Smoothness", data.smoothness);
                    // Blender's thin fins and mouth lining are authored as two-sided surfaces.
                    if (info.bones > 0) material.SetFloat("_Cull", (float)CullMode.Off);
                    if (data.glass || data.name.Contains("optical glass"))
                    {
                        material.SetColor("_BaseColor", new Color(.16f, .34f, .37f, .045f));
                        material.SetTexture("_BaseMap", null);
                        material.SetTexture("_BumpMap", null);
                        material.DisableKeyword("_NORMALMAP");
                        material.SetFloat("_Surface", 1);
                        material.SetFloat("_Blend", 0);
                        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        material.SetFloat("_ZWrite", 0);
                        material.SetFloat("_Cull", (float)CullMode.Off);
                        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        material.SetOverrideTag("RenderType", "Transparent");
                        material.renderQueue = (int)RenderQueue.Transparent;
                        material.SetShaderPassEnabled("ShadowCaster", false);
                    }
                    else
                    {
                        material.SetColor("_BaseColor", Color.white);
                        material.SetTexture("_BaseMap", baseMap);
                        material.SetTexture("_BumpMap", normalMap);
                        material.SetFloat("_BumpScale", .65f);
                        material.EnableKeyword("_NORMALMAP");
                    }
                    if (data.emissionStrength > 0)
                    {
                        material.EnableKeyword("_EMISSION");
                        material.SetColor("_EmissionColor", ColorOf(data.emission) * Mathf.Min(2.5f, data.emissionStrength));
                        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                    }
                    material.enableInstancing = true;
                    EditorUtility.SetDirty(material);
                    maps.Add(data.name, material);
                }
                string modelPath = Root + "/Models/" + info.name + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                importer.globalScale = 1;
                importer.useFileScale = true;
                importer.importCameras = false;
                importer.importLights = false;
                importer.isReadable = true; // Stage 3 deformation / collider validation; revisit in optimization.
                importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.animationType = info.bones > 0 ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.Legacy;
                importer.importAnimation = info.bones > 0 || info.name == "Turret" || info.name == "Vessel";
                foreach (var pair in maps)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key.Replace('|', '_')), pair.Value);
                importer.SaveAndReimport();
                if (info.bones > 0)
                {
                    var clips = importer.defaultClipAnimations;
                    foreach (var clip in clips)
                    {
                        clip.loopTime = clip.name.Contains("Swim");
                        clip.loopPose = clip.loopTime;
                        clip.lockRootRotation = true;
                        clip.lockRootPositionXZ = true;
                        clip.lockRootHeightY = true;
                    }
                    importer.clipAnimations = clips;
                    importer.SaveAndReimport();
                }
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                var wrapper = new GameObject(info.name);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                model.transform.SetParent(wrapper.transform, false);
                model.transform.localRotation = Quaternion.Euler(0, 180, 0) * source.transform.localRotation;
                // These are art samples only: no movement commands or combat behaviour.
                foreach (var animation in model.GetComponentsInChildren<Animation>()) animation.playAutomatically = false;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                    if (r.sharedMaterials.Any(m => m && m.renderQueue >= 3000)) r.shadowCastingMode = ShadowCastingMode.Off;
                if (info.bones > 0)
                {
                    var animator = model.GetComponent<Animator>();
                    if (!animator) animator = model.AddComponent<Animator>();
                    animator.applyRootMotion = false;
                    string cp = Root + "/Controllers/" + info.name + "_ArtPreview.controller";
                    var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(cp);
                    if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(cp);
                    var machine = controller.layers[0].stateMachine;
                    foreach (var state in machine.states) machine.RemoveState(state.state);
                    var swim = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                        .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.name.Contains("Swim"));
                    if (!swim) throw new Exception(info.name + " has no imported Swim clip.");
                    var defaultState = machine.AddState("Swim - art preview only");
                    defaultState.motion = swim; machine.defaultState = defaultState;
                    animator.runtimeAnimatorController = controller;
                    EditorUtility.SetDirty(controller);
                }
                if (info.name.StartsWith("Rock") || info.name.StartsWith("Station") || info.name == "SafeDock")
                {
                    foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
                PrefabUtility.SaveAsPrefabAsset(wrapper, Root + "/Prefabs/" + info.name + ".prefab");
                UnityEngine.Object.DestroyImmediate(wrapper);
            }
            AssetDatabase.SaveAssets();
        }
        public static void OrientExisting()
        {
            foreach (string path in Directory.GetFiles(Root + "/Prefabs", "*.prefab"))
            {
                var wrapper = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/" + name + ".fbx");
                    wrapper.transform.GetChild(0).localRotation = Quaternion.Euler(0, 180, 0) * source.transform.localRotation;
                    PrefabUtility.SaveAsPrefabAsset(wrapper, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(wrapper); }
            }
            AssetDatabase.SaveAssets();
        }
        private static void ConfigureTexture(string path, bool normal, int size)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.maxTextureSize = size;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
    }
}
