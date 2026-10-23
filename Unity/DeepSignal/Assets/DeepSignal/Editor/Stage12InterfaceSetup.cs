using System;
using System.IO;
using System.Linq;
using DeepSignal.Audio;
using DeepSignal.Gameplay;
using DeepSignal.Review;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class Stage12InterfaceSetup
    {
        public const string Folder = "Assets/DeepSignal/Gameplay/UI/WhiteMenus";
        const string Review = "Assets/DeepSignal/Review/UI_v06";
        static Vector3 menuPosition, menuScale;
        static Quaternion menuRotation;
        static Stage12InterfaceSetup() { EditorApplication.update += Poll; }
        static void Poll()
        {
            const string request = "Library/DeepSignal.Stage12.request";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var op = File.ReadAllText(request).Trim(); File.Delete(request);
            if (op == "refresh") { AssetDatabase.Refresh(); return; }
            string old = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            try
            {
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new Exception("Save the current scene first.");
                Build();
                File.WriteAllText("Logs/Stage12_Setup.json", "{\"success\":true,\"screens\":3,\"editablePrefabs\":true,\"hardwareOutput\":false}");
            }
            catch (Exception e) { Debug.LogException(e); File.WriteAllText("Logs/Stage12_Setup.json", JsonUtility.ToJson(new Report { error = e.ToString() })); }
            finally { EditorSceneManager.OpenScene(string.IsNullOrEmpty(old) ? MainMenuSetup.MenuPath : old); }
        }
        [Serializable] class Report { public bool success; public string error; }

        public static void Build()
        {
            Directory.CreateDirectory(Folder + "/Fonts"); AssetDatabase.Refresh();
            foreach (string name in new[] { "DeepSignalUI-Medium.ttf", "DeepSignalUI-SemiBold.ttf", "OFL.txt" })
                if (!File.Exists(Folder + "/Fonts/" + name))
                    if (!AssetDatabase.CopyAsset("Assets/DeepSignal/Review/UI_v04/Fonts/" + name, Folder + "/Fonts/" + name)) throw new Exception("Cannot copy font/license: " + name);
            AssetDatabase.Refresh();
            BuildPage("MainMenu", "HomePage"); BuildPage("Settings", "SettingsPage"); BuildPage("Pause", "PausePanel");
            BuildMenuHost(); InstallMenu(); InstallPause();
            AssetDatabase.SaveAssets();
            foreach (string asset in new[] { "HomePage", "SettingsPage", "PausePanel", "MainMenu" })
                if (AssetDatabase.GetDependencies(Folder + "/" + asset + ".prefab", true).Any(p => p.Contains("/Review/")))
                    throw new Exception("Production prefab still depends on review resources: " + asset);
            Debug.Log("STAGE12_SETUP_OK");
        }
        static void BuildPage(string state, string name)
        {
            EditorSceneManager.OpenScene(Review + "/Review_" + state + ".unity");
            var source = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(c => c.name.StartsWith("ART REVIEW v06"));
            if (state == "MainMenu") { menuPosition = source.transform.position; menuScale = source.transform.localScale; menuRotation = source.transform.rotation; }
            var go = Object.Instantiate(source.gameObject); go.name = name; go.tag = "Untagged";
            var menu = go.GetComponent<MainMenuPanel>(); if (menu) Object.DestroyImmediate(menu);
            Object.DestroyImmediate(go.GetComponent<Canvas>());
            DestroyChild(go.transform, "Settings page");
            if (state != "MainMenu") DestroyChild(go.transform, "Main page");
            foreach (var old in go.GetComponentsInChildren<PortraitReviewGraphic>(true))
            {
                var obj = old.gameObject; var mat = old.material;
                float corner = old.corner, border = old.border; Color top = old.top, bottom = old.bottom, edge = old.edge, tint = old.color; bool hit = old.raycastTarget;
                Object.DestroyImmediate(old);
                var surface = obj.AddComponent<MenuPanelSurface>();
                surface.material = mat; surface.corner = corner; surface.border = border; surface.top = top; surface.bottom = bottom; surface.edge = edge; surface.color = tint; surface.raycastTarget = hit;
                var button = obj.GetComponent<Button>(); if (button) button.targetGraphic = surface;
            }
            foreach (var text in go.GetComponentsInChildren<Text>(true))
                text.font = AssetDatabase.LoadAssetAtPath<Font>(Folder + "/Fonts/" + (text.font.name.Contains("SemiBold") ? "DeepSignalUI-SemiBold.ttf" : "DeepSignalUI-Medium.ttf"));
            foreach (var button in go.GetComponentsInChildren<Button>(true))
            {
                button.onClick = new Button.ButtonClickedEvent();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var colors = button.colors; colors.normalColor = colors.selectedColor = Color.white;
                colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f); colors.pressedColor = new Color(.72f, .75f, .78f); colors.fadeDuration = .08f; button.colors = colors;
                var sound = button.GetComponent<MenuButtonAudio>(); if (!sound) sound = button.gameObject.AddComponent<MenuButtonAudio>();
                sound.enabled = true;
                sound.back = button.name == "Back button" || button.name == "Main menu button";
            }
            var r = (RectTransform)go.transform; r.SetParent(null); r.localPosition = Vector3.zero; r.localRotation = Quaternion.identity; r.localScale = Vector3.one;
            Translate(r, state);
            if (state == "Settings")
            {
                var content = r.Find("Settings - separate review controls"); content.name = "Sound controls";
                AddLevel(content.Find("МУЗЫКА volume card/Level segments")); AddLevel(content.Find("ЭФФЕКТЫ И ГОЛОС volume card/Level segments"));
            }
            if (state == "Pause")
            {
                var content = r.Find("Pause - separate review controls"); content.name = "Pause controls";
                var panel = go.AddComponent<DivePausePanel>(); panel.resume = content.Find("Continue button").GetComponent<Button>(); panel.mainMenu = content.Find("Main menu button").GetComponent<Button>();
                panel.path = content.Find("Route card/Route value").GetComponent<Text>(); panel.time = content.Find("ВРЕМЯ ЗАПЛЫВА card/Value").GetComponent<Text>(); panel.hull = content.Find("КОРПУС card/Value").GetComponent<Text>();
                panel.route = AddLevel(content.Find("Route card/Level segments")); panel.route.active = new Color(.91f, .94f, .96f);
            }
            PrefabUtility.SaveAsPrefabAsset(go, Folder + "/" + name + ".prefab"); Object.DestroyImmediate(go);
        }
        static void Translate(Transform r, string state)
        {
            Set(r, "Footer", state == "Pause" ? "DEEP SIGNAL    •    ЭКСПЕДИЦИЯ 01" : "DEEP SIGNAL    •    EXPEDITION 01");
            if (state == "MainMenu")
            {
                Set(r, "Station ID", "BERTH 07    /    SYSTEM READY"); Set(r, "Russian title", "UNDERWATER EVACUATION");
                Set(r, "Main page/Mission", "REACH THE BASE"); Set(r, "Main page/Mission detail", "8 minutes. Two guns. One way home.");
                ButtonText(r.Find("Main page/Start"), "Start"); ButtonText(r.Find("Main page/Settings"), "Settings"); ButtonText(r.Find("Main page/Exit"), "Exit");
                Set(r, "Main page/Pointer hint", "Point with your right controller\nand press the trigger");
            }
            else if (state == "Settings")
            {
                Set(r, "Station ID", "DEEP SIGNAL  /  AUDIO CONTROL"); Set(r, "Title", "SETTINGS"); Set(r, "Russian title", "SOUND & VOICE");
                var c = r.Find("Settings - separate review controls");
                Set(c, "МУЗЫКА volume card/Label", "Music"); Set(c, "ЭФФЕКТЫ И ГОЛОС volume card/Label", "Sounds & Voice");
                Set(c, "Save hint", "Changes are saved automatically"); ButtonText(c.Find("Back button"), "Back");
                Set(c, "Input hint", "Point at − or +\nand press the right trigger");
            }
            else
            {
                Set(r, "Title", "PAUSE"); Set(r, "Russian title", "DIVE PAUSED");
                var c = r.Find("Pause - separate review controls"); ButtonText(c.Find("Continue button"), "Resume"); ButtonText(c.Find("Main menu button"), "Main Menu");
            }
        }
        static void BuildMenuHost()
        {
            var host = new GameObject("Main menu - editable white panels", typeof(RectTransform), typeof(Canvas), typeof(MainMenuPanel));
            var r = (RectTransform)host.transform; r.sizeDelta = new Vector2(650, 760);
            var canvas = host.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.sortingOrder = 20;
            var home = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/HomePage.prefab")); home.transform.SetParent(r, false);
            var settings = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/SettingsPage.prefab")); settings.transform.SetParent(r, false);
            var panel = host.GetComponent<MainMenuPanel>(); panel.home = home; panel.settings = settings;
            panel.start = home.transform.Find("Main page/Start").GetComponent<Button>(); panel.options = home.transform.Find("Main page/Settings").GetComponent<Button>(); panel.exit = home.transform.Find("Main page/Exit").GetComponent<Button>();
            var content = settings.transform.Find("Sound controls"); panel.back = content.Find("Back button").GetComponent<Button>();
            var music = content.Find("МУЗЫКА volume card"); var effects = content.Find("ЭФФЕКТЫ И ГОЛОС volume card");
            panel.musicDown = music.Find("Volume −").GetComponent<Button>(); panel.musicUp = music.Find("Volume +").GetComponent<Button>(); panel.musicValue = music.Find("Value").GetComponent<Text>(); panel.musicLevel = music.Find("Level segments").GetComponent<MenuLevelDisplay>();
            panel.effectsDown = effects.Find("Volume −").GetComponent<Button>(); panel.effectsUp = effects.Find("Volume +").GetComponent<Button>(); panel.effectsValue = effects.Find("Value").GetComponent<Text>(); panel.effectsLevel = effects.Find("Level segments").GetComponent<MenuLevelDisplay>();
            settings.SetActive(false); PrefabUtility.SaveAsPrefabAsset(host, Folder + "/MainMenu.prefab"); Object.DestroyImmediate(host);
        }
        static void InstallMenu()
        {
            EditorSceneManager.OpenScene(MainMenuSetup.MenuPath);
            var old = Object.FindFirstObjectByType<MainMenuPanel>(); var pointer = old.pointer; var gateway = old.gateway;
            var camera = old.GetComponent<Canvas>().worldCamera;
            Object.DestroyImmediate(old.gameObject);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/MainMenu.prefab"));
            var menu = go.GetComponent<MainMenuPanel>(); menu.pointer = pointer; menu.gateway = gateway; var canvas = go.GetComponent<Canvas>(); canvas.worldCamera = camera; pointer.canvas = canvas;
            var rect = (RectTransform)go.transform; rect.localScale = menuScale; rect.localRotation = menuRotation; rect.anchoredPosition3D = menuPosition;
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu); PrefabUtility.RecordPrefabInstancePropertyModifications(canvas); PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            EditorUtility.SetDirty(pointer); EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
        static void InstallPause()
        {
            EditorSceneManager.OpenScene(MainMenuSetup.DivePath);
            var ui = Object.FindFirstObjectByType<DiveInterface>(); if (ui.pausePanel) Object.DestroyImmediate(ui.pausePanel.gameObject);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/PausePanel.prefab")); go.transform.SetParent(ui.menu.transform, false);
            go.transform.localScale = Vector3.one * (.00175f / ui.menu.transform.lossyScale.x); go.SetActive(false);
            ui.pausePanel = go.GetComponent<DivePausePanel>();
            PrefabUtility.RecordPrefabInstancePropertyModifications(go); PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform); PrefabUtility.RecordPrefabInstancePropertyModifications(ui);
            EditorUtility.SetDirty(ui); EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
        static MenuLevelDisplay AddLevel(Transform t) { var level = t.gameObject.AddComponent<MenuLevelDisplay>(); level.segments = t.GetComponentsInChildren<Image>(true); return level; }
        static void DestroyChild(Transform parent, string name) { var t = parent.Find(name); if (t) Object.DestroyImmediate(t.gameObject); }
        static void Set(Transform parent, string path, string value) { parent.Find(path).GetComponent<Text>().text = value; }
        static void ButtonText(Transform button, string value) { button.GetComponentInChildren<Text>(true).text = value; }
    }
}
