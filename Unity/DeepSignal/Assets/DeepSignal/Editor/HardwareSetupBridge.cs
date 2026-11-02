using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeepSignal.Editor
{
    // Local editor commands only. This tool never builds a player or enables motion.
    [InitializeOnLoad]
    public static class HardwareSetupBridge
    {
        const string Request = "Library/DeepSignal.Hardware.request";
        static double panelProbeAt;
        static bool panelProbe, panelBefore;
        static UnityEngine.InputSystem.Keyboard panelKeyboard;
        static HardwareSetupBridge() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if(panelProbe && EditorApplication.timeSinceStartup>=panelProbeAt)
            {
                panelProbe=false;var h=DeepSignal.Hardware.DiveHardware.Current;
                if(panelKeyboard!=null)UnityEngine.InputSystem.InputSystem.QueueStateEvent(panelKeyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                File.WriteAllText("Library/DeepSignalHardware/panel.txt","Service="+(h!=null)+"; Keyboard="+(panelKeyboard!=null)+"; Before="+panelBefore+"; After="+(h&&h.OperatorPanelVisible)+"; Status="+h?.Output?.Status);
            }
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if(EditorApplication.isPlaying && File.ReadAllText(Request).Trim()=="panel-test")
                {
                    File.Delete(Request);
                    var h=DeepSignal.Hardware.DiveHardware.Current;
                    panelKeyboard=UnityEngine.InputSystem.Keyboard.current;panelBefore=h && h.OperatorPanelVisible;
                    if(panelKeyboard!=null)UnityEngine.InputSystem.InputSystem.QueueStateEvent(panelKeyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F8));
                    panelProbe=true;panelProbeAt=EditorApplication.timeSinceStartup+.3;return;
                }
                if(EditorApplication.isPlaying && File.ReadAllText(Request).Trim()=="stop")
                {File.Delete(Request);EditorApplication.ExitPlaymode();}
                return;
            }
            var command = File.ReadAllText(Request).Trim(); File.Delete(Request);
            try
            {
                if (command == "credentials") HardwareCredentialsWindow.Open();
                else if (command.StartsWith("import:")) AssetDatabase.ImportPackage(command.Substring(7), false);
                else if (command == "refresh") AssetDatabase.Refresh();
                else if (command == "package") UnityEditor.PackageManager.UI.Window.Open("76647");
                else if (command == "configure") ConfigureBhaptics();
                else if (command == "preflight") HardwareBuildPreflight.Validate();
                else if (command == "play") EditorApplication.EnterPlaymode();
                else Debug.LogWarning("Unknown DeepSignal hardware editor request.");
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        [MenuItem("Deep Signal/Hardware/Apply local bHaptics setup")]
        public static void ConfigureBhaptics()
        {
            var credentials = JsonUtility.FromJson<HardwareCredentialsWindow.Credentials>(File.ReadAllText(HardwareCredentialsWindow.ConfigPath));
            var settings = Bhaptics.SDK2.BhapticsSettings.Instance;
            settings.AppId = credentials.appId;
            settings.ApiKey = credentials.apiKey;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            bool ok = Bhaptics.SDK2.Scripts.Editor.BhapticsDeployCheck.UpdateEmbeddedDeploy(out int version, out string error);
            Directory.CreateDirectory("Library/DeepSignalHardware");
            File.WriteAllText("Library/DeepSignalHardware/setup.txt", ok ? "bHaptics configured; embedded deployment " + version : "Setup failed: " + error);
            if (!ok) throw new InvalidOperationException("bHaptics setup: " + error);
            // No key in this reusable fallback. The SDK stores the required runtime key locally.
            File.WriteAllText("Assets/DeepSignal/Resources/BhapticsDefaultDeploy.json", settings.DefaultDeploy);
            AssetDatabase.Refresh();
            Debug.Log("DeepSignal bHaptics configured; embedded deployment " + version);
        }
    }

    public sealed class HardwareCredentialsWindow : EditorWindow
    {
        public const string ConfigPath = "Assets/DeepSignal/Resources/LocalHardwareCredentials.json";
        string appId = "", apiKey = "";
        string status = "Local credentials are excluded from Git.";
        [MenuItem("Deep Signal/Hardware/Local bHaptics Credentials")]
        public static void Open()
        {
            foreach(var old in Resources.FindObjectsOfTypeAll<HardwareCredentialsWindow>()) old.Close();
            var w = GetWindow<HardwareCredentialsWindow>("Local bHaptics", true, typeof(SceneView));
            w.minSize = new Vector2(520,190); w.Show();
        }
        void OnEnable()
        {
            if (!File.Exists(ConfigPath)) return;
            var c = JsonUtility.FromJson<Credentials>(File.ReadAllText(ConfigPath)); appId = c.appId; apiKey = c.apiKey;
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("DeepSignal / bHaptics local connection", EditorStyles.boldLabel);
            EditorGUILayout.Space();
            appId = EditorGUILayout.TextField("Application ID", appId);
            apiKey = EditorGUILayout.PasswordField("API Key", apiKey);
            EditorGUILayout.HelpBox(status, MessageType.Info);
            if (GUILayout.Button("Save local credentials", GUILayout.Height(30)))
            {
                if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(apiKey)) { status = "Both fields are required."; return; }
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                File.WriteAllText(ConfigPath, JsonUtility.ToJson(new Credentials { appId=appId.Trim(), apiKey=apiKey.Trim() }, true));
                AssetDatabase.ImportAsset(ConfigPath); status = "Saved locally. No credential values are written to the log.";
            }
        }
        [Serializable] public class Credentials { public string appId, apiKey; }
    }
}
