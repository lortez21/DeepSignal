using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;

namespace DeepSignal.Editor
{
    // Configuration and validation only. This class has no player-build invocation.
    [InitializeOnLoad]
    public static class Stage13PCVRSetup
    {
        public const string ProfilePath="Assets/Settings/BuildProfiles/DeepSignal-PCVR-Check.asset";
        const string Request="Library/DeepSignal.Stage13Setup.request";
        static Stage13PCVRSetup(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(Request);
            try{Configure();}catch(Exception e){Save(new Report{error=e.ToString()});Debug.LogException(e);}
        }
        [MenuItem("Deep Signal/Prepare PC VR Profile (No Build)")]
        public static void Configure()
        {
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if(!profile)
            {
                // Unity 6000.0 exposes activation publicly, but creation is an editor-internal factory.
                // Use the same factory as the profile window, with an exact signature guard.
                var factory=typeof(BuildProfile).GetMethod("CreateInstance",BindingFlags.NonPublic|BindingFlags.Static,null,
                    new[]{typeof(BuildTarget),typeof(StandaloneBuildSubtarget)},null);
                if(factory==null)throw new NotSupportedException("Profile factory changed. Create the Windows profile in Build Profiles first.");
                profile=(BuildProfile)factory.Invoke(null,new object[]{BuildTarget.StandaloneWindows64,StandaloneBuildSubtarget.Player});
                if(!profile)throw new Exception("Unity did not create a Windows profile.");
                Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));AssetDatabase.Refresh();AssetDatabase.CreateAsset(profile,ProfilePath);
            }
            profile.overrideGlobalScenes=true;
            profile.scenes=new[]{new EditorBuildSettingsScene(MainMenuSetup.MenuPath,true),new EditorBuildSettingsScene("Assets/DeepSignal/Scenes/Dive.unity",true)};
            EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();BuildProfile.SetActiveBuildProfile(profile);
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64)throw new Exception("Windows x64 target did not activate.");
            EditorUserBuildSettings.development=true;
            EditorUserBuildSettings.connectProfiler=false;
            EditorUserBuildSettings.allowDebugging=false;
            EditorUserBuildSettings.buildWithDeepProfilingSupport=false;
            PlayerSettings.productName="Deep Signal";PlayerSettings.companyName="lortez21";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"com.lortez21.deepsignal");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
            PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
            PlayerSettings.defaultIsNativeResolution=false;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;
            PlayerSettings.runInBackground=true;
            EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
            var xr=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            if(!xr)throw new Exception("Standalone OpenXR settings are missing.");
            if(xr.renderMode!=OpenXRSettings.RenderMode.SinglePassInstanced)throw new Exception("Expected single-pass instanced OpenXR rendering.");
            var scenes=profile.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            var dependencies=AssetDatabase.GetDependencies(scenes,true);
            var shaderErrors=new List<string>();
            foreach(var path in dependencies.Where(p=>p.EndsWith(".shader")))
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
                if(ShaderUtil.ShaderHasError(shader))shaderErrors.Add(path);
            }
            if(shaderErrors.Count>0)throw new Exception("Shader errors: "+string.Join(", ",shaderErrors));
            if(dependencies.Any(p=>p.Contains("/Review/")))throw new Exception("Production scenes depend on review assets.");
            Save(new Report{success=true,utc=DateTime.UtcNow.ToString("o"),profile=ProfilePath,target=EditorUserBuildSettings.activeBuildTarget.ToString(),
                scenes=scenes,development=EditorUserBuildSettings.development,graphicsAPI=string.Join(",",PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64)),
                xrRenderMode=xr.renderMode.ToString(),shaderErrors=shaderErrors.ToArray(),dependencies=dependencies.Length,
                stereoFeatures=xr.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Where(f=>f.enabled).Select(f=>f.name).ToArray()});
        }
        static void Save(Report r){Directory.CreateDirectory("../../Docs/Tests");File.WriteAllText("../../Docs/Tests/Stage13_PCVRPreparation.json",JsonUtility.ToJson(r,true));}
        [Serializable] class Report
        {
            public bool success,development;public bool buildCreated=false,headsetTested=false,physicalMotionEnabled=false;
            public string utc,profile,target,graphicsAPI,xrRenderMode,error;public string[] scenes,stereoFeatures,shaderErrors;public int dependencies;
        }
    }
}
