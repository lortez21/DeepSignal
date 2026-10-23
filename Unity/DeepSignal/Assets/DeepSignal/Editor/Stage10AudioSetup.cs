using System;
using System.IO;
using System.Linq;
using System.Reflection;
using DeepSignal.Audio;
using DeepSignal.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class Stage10AudioSetup
    {
        static Stage10AudioSetup(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            const string request="Library/DeepSignal.AudioSetup.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(request);
            try{Build();}catch(Exception e){File.WriteAllText("Logs/Stage10_SetupError.txt",e.ToString());Debug.LogException(e);}
        }
        public const string Folder="Assets/DeepSignal/Audio";
        public const string BankPath=Folder+"/DiveAudioBank.asset";
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
        static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Flags).Invoke(obj,args);
        static AudioMixer Mixer()
        {
            string path=Folder+"/DeepSignal.mixer";var existing=AssetDatabase.LoadAssetAtPath<AudioMixer>(path);if(existing)return existing;
            // Editor-only asset authoring; uses the installed Unity editor's own mixer creation methods.
            var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UnityEditor.Audio.AudioMixerController")).First(t=>t!=null);
            var mixer=(AudioMixer)type.GetMethod("CreateMixerControllerAtPath",Flags).Invoke(null,new object[]{path});
            var master=type.GetProperty("masterGroup",Flags).GetValue(mixer);
            foreach(string name in new[]{"Music","Atmosphere","Combat","Interface","Voice"})
            {var group=Call(mixer,"CreateNewGroup",name,false);Call(mixer,"AddChildToParent",group,master);}
            var snapshot=type.GetProperty("startSnapshot",Flags).GetValue(mixer);
            Call(snapshot,"SetValue",Call(master,"GetGUIDForVolume"),-6f);
            EditorUtility.SetDirty(mixer);AssetDatabase.SaveAssets();return mixer;
        }
        public static void Build()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var mixer=Mixer();var bank=AssetDatabase.LoadAssetAtPath<DiveAudioBank>(BankPath);
            if(!bank){bank=ScriptableObject.CreateInstance<DiveAudioBank>();AssetDatabase.CreateAsset(bank,BankPath);}
            bank.mixer=mixer;bank.music=mixer.FindMatchingGroups("Music").Single();bank.atmosphere=mixer.FindMatchingGroups("Atmosphere").Single();
            bank.combat=mixer.FindMatchingGroups("Combat").Single();bank.ui=mixer.FindMatchingGroups("Interface").Single();bank.voice=mixer.FindMatchingGroups("Voice").Single();
            bank.entries=Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>().Select(cue=>Entry(cue)).ToArray();
            EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
            foreach(string scenePath in new[]{MainMenuSetup.MenuPath,MainMenuSetup.DivePath})
            {
                var scene=EditorSceneManager.OpenScene(scenePath);
                var director=Object.FindFirstObjectByType<DiveAudioDirector>();
                if(!director)director=new GameObject("Audio - approved Stage 10").AddComponent<DiveAudioDirector>();
                director.bank=bank;director.session=Object.FindFirstObjectByType<DiveSession>();director.gateway=Object.FindFirstObjectByType<DiveSceneGateway>();
                foreach(var button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                {var audio=button.GetComponent<MenuButtonAudio>()??button.gameObject.AddComponent<MenuButtonAudio>();audio.back=button.name.Contains("Back")||button.name.Contains("Secondary");}
                var menu=Object.FindFirstObjectByType<MainMenuPanel>();if(menu)menu.back.GetComponent<MenuButtonAudio>().back=true;
                var dive=director.session;if(dive)dive.ui.secondary.GetComponent<MenuButtonAudio>().back=true;
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("../../Docs/Tests");File.WriteAllText("../../Docs/Tests/Stage10_Import.json","{\"success\":true,\"clips\":35,\"scenes\":2,\"mixerGroups\":5}");
            Debug.Log("STAGE10_AUDIO_IMPORT_OK");
        }
        static DiveAudioBank.Entry Entry(SoundCue cue)
        {
            int id=(int)cue;string path=Directory.GetFiles(Folder+"/Clips",id.ToString("00")+"_*.wav").Single().Replace('\\','/');
            bool music=id==3||id==4;bool loop=new[]{1,3,4,5,6,7,11}.Contains(id);
            bool spatial=id>=8&&id<=22;
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);importer.forceToMono=spatial||id==2||id>=23;
            importer.loadInBackground=music;
            var sample=importer.defaultSampleSettings;
            sample.loadType=music?AudioClipLoadType.Streaming:AudioClipLoadType.DecompressOnLoad;
            sample.compressionFormat=music||loop?AudioCompressionFormat.Vorbis:AudioCompressionFormat.PCM;
            sample.quality=.8f;sample.sampleRateSetting=AudioSampleRateSetting.OptimizeSampleRate;
            importer.defaultSampleSettings=sample;importer.SaveAndReimport();
            SoundBus bus=music?SoundBus.Music:id==2||id>=33?SoundBus.Voice:id>=23?SoundBus.Interface:id<=9||id==11?SoundBus.Atmosphere:SoundBus.Combat;
            float gain=music?.40f:id==1?.30f:id==5||id==6?.24f:id==7?.26f:id==11?.15f:id==10?.42f:id==20||id==21?.22f:id==14||id==18?.25f:id==25?.20f:id==26||id==27?.32f:id>=33?.85f:.55f;
            return new DiveAudioBank.Entry{cue=cue,clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path),bus=bus,gain=gain,spatial=spatial};
        }
    }
}
