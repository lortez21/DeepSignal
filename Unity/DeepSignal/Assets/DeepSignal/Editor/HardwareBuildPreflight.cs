using System;
using System.Linq;
using Bhaptics.SDK2;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace DeepSignal.Editor
{
    // Validation only. Never initiates a build or movement.
    public sealed class HardwareBuildPreflight:IPreprocessBuildWithReport
    {
        public int callbackOrder=>-100;
        public void OnPreprocessBuild(BuildReport report)
        {
            if(report.summary.platform!=BuildTarget.StandaloneWindows64)
                throw new BuildFailedException("DeepSignal hardware integration is configured for Windows x64 PC VR.");
            Validate();
        }
        [MenuItem("Deep Signal/Hardware/Check build prerequisites (no build)")]
        public static void Validate()
        {
            var settings=BhapticsSettings.Instance;
            if(string.IsNullOrWhiteSpace(settings.AppId)||string.IsNullOrWhiteSpace(settings.ApiKey)||string.IsNullOrWhiteSpace(settings.DefaultDeploy))
                throw new BuildFailedException("bHaptics local credentials/offline deployment missing. Use Deep Signal > Hardware > Apply local bHaptics setup.");
            string[] events={"weapon_left","weapon_right","hull_impact","engine_pulse","current_wave"};
            if(settings.EventData==null||events.Any(id=>!settings.EventData.Any(e=>e.key==id)))
                throw new BuildFailedException("The five DeepSignal haptic events must be embedded before building.");
            var dll=AssetImporter.GetAtPath("Assets/Bhaptics/SDK2/Scripts/Core/Plugins/x86_64/bhaptics_library.dll") as PluginImporter;
            if(dll==null||!dll.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64))
                throw new BuildFailedException("bHaptics Windows x64 DLL is missing or disabled.");
            UnityEngine.Debug.Log("DeepSignal hardware build prerequisites OK. This is not a headset/physical-device test; chair output stays disarmed.");
        }
    }
}
