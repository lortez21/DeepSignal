using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeepSignal.Audio;
using DeepSignal.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;
namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class Stage10AudioCheck
    {
        const string Request="Library/DeepSignal.AudioCheck.request";
        static bool running;static int phase;static double deadline,wait;
        static float oldMusic,oldEffects;static bool hadMusic,hadEffects;
        static DiveSession s;static DiveAudioDirector a;
        static readonly List<string> checks=new(),errors=new();
        static Stage10AudioCheck(){EditorApplication.update+=Poll;Application.logMessageReceived+=(m,st,t)=>{if(running&&(t==LogType.Error||t==LogType.Exception||t==LogType.Assert))errors.Add(m);};}
        static void Need(bool value,string message){if(!value)throw new Exception(message);}
        static int Count(SoundCue cue){a.CueCounts.TryGetValue(cue,out int n);return n;}
        static void Poll()
        {
            try
            {
                if(File.Exists(Request)&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating)
                {EditorSceneManager.OpenScene(MainMenuSetup.MenuPath);EditorApplication.EnterPlaymode();return;}
                if(!running&&File.Exists(Request)&&EditorApplication.isPlaying)
                {
                    File.Delete(Request);running=true;phase=0;checks.Clear();errors.Clear();deadline=EditorApplication.timeSinceStartup+150;wait=EditorApplication.timeSinceStartup+2;
                    hadMusic=PlayerPrefs.HasKey("DeepSignal.Music");hadEffects=PlayerPrefs.HasKey("DeepSignal.Effects");oldMusic=MainMenuPanel.Music;oldEffects=MainMenuPanel.Effects;
                }
                if(!running||!EditorApplication.isPlaying||EditorApplication.timeSinceStartup<wait)return;
                Need(EditorApplication.timeSinceStartup<deadline,"Audio check timeout");
                a=Object.FindFirstObjectByType<DiveAudioDirector>();Need(a,"Missing scene audio director");
                if(phase==0)
                {
                    a.SendMessage("OnApplicationFocus",true);a.TickAudio(2);
                    Need(a.IsMenu&&a.bank.entries.Length==35,"Menu audio bank not assigned");
                    foreach(var e in a.bank.entries)Need(e.clip&&e.clip.length>.1f&&a.bank.Group(e.bus),"Missing clip/group: "+e.cue);
                    Need(a.MusicLevel>0,"Menu music not audible by source gain");
                    PlayerPrefs.SetFloat("DeepSignal.Music",0);a.TickAudio(.1f);Need(a.MusicLevel==0,"Music mute failed");
                    Need(a.GetComponentsInChildren<AudioSource>().Any(v=>v.clip&&v.clip.name.Contains("Ocean")&&v.volume>0),"Music setting muted effects");
                    PlayerPrefs.SetFloat("DeepSignal.Effects",0);a.TickAudio(.1f);
                    a.Click();Need(a.GetComponentsInChildren<AudioSource>().Where(v=>v.clip).All(v=>v.volume==0),"Effects setting did not silence sources");
                    Restore();a.TickAudio(.2f);
                    var menu=Object.FindFirstObjectByType<MainMenuPanel>();menu.pointer.ManualSimulation=true;
                    ExecuteEvents.Execute(menu.options.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerEnterHandler);
                    menu.options.onClick.Invoke();menu.back.onClick.Invoke();
                    Need(Count(SoundCue.UIHover)>0&&Count(SoundCue.UIClick)>0&&Count(SoundCue.UIBack)>0,"Button audio events missing");
                    checks.Add("35 clips and five mixer buses; menu music/ocean; independent music/effects zero and restore; hover/click/back callbacks.");
                    menu.start.onClick.Invoke();phase=1;return;
                }
                if(phase==1)
                {
                    s=Object.FindFirstObjectByType<DiveSession>();if(!s||!s.Initialized||s.State!=DiveState.Countdown)return;
                    s.ManualSimulation=true;s.SendMessage("OnApplicationFocus",true);a.SendMessage("OnApplicationFocus",true);
                    Need(Count(SoundCue.VoiceThree)==1&&a.CountdownNumber==3,"First spoken number missing/duplicated");
                    s.Advance(1.01f);Need(a.CountdownNumber==2&&s.ui.countdown.text=="2"&&a.VoiceSource.clip.name.Contains("VoiceTwo"),"Two not synchronized");
                    s.Advance(1);Need(a.CountdownNumber==1&&s.ui.countdown.text=="1"&&a.VoiceSource.clip.name.Contains("VoiceOne"),"One not synchronized");
                    s.Advance(1);Need(s.IsRunning&&Count(SoundCue.DiveStart)==1,"Start audio not tied to gameplay");a.TickAudio(2);
                    Need(a.SourceCount==27&&a.EngineLevel>0,"Dive loops/pool count incorrect");
                    var enemy=Object.Instantiate(s.rammerPrefab,s.runtimeCreatures);enemy.Initialize(s,0);enemy.transform.position=s.ship.TransformPoint(new Vector3(0,1.8f,12));
                    s.leftGun.Tick(1,enemy.AimPoint,false,true);Physics.SyncTransforms();s.leftGun.TryFire();
                    Need(Count(SoundCue.Gunshot)>0&&Count(SoundCue.OrganicImpact)>0&&Count(SoundCue.RammerHit)>0,"Real turret ray did not trigger audio");
                    Need(a.GetComponentsInChildren<AudioSource>().Any(v=>v.clip&&v.clip.name.Contains("Gunshot")&&v.spatialBlend==1&&v.dopplerLevel==0),"Weapon spatial setup incorrect");
                    Object.Destroy(enemy.gameObject);
                    s.TogglePause();a.TickAudio(2);Need(a.ActiveGameplayVoices==0&&a.EngineLevel==0&&a.CountdownNumber==0,"Pause leaves combat audio");
                    s.Resume();Need(a.CountdownNumber==3&&Count(SoundCue.Resume)>0,"Resume countdown missing");s.Advance(3.01f);
                    s.SendMessage("OnApplicationFocus",false);a.SendMessage("OnApplicationFocus",false);
                    int before=Count(SoundCue.Gunshot);a.Play(SoundCue.Gunshot);Need(Count(SoundCue.Gunshot)==before,"Focus loss accepted effect");
                    s.SendMessage("OnApplicationFocus",true);a.SendMessage("OnApplicationFocus",true);Need(s.State==DiveState.Paused,"Focus return automatically resumed game");
                    s.Resume();s.Advance(3.01f);
                    checks.Add("Real scene start; three separate voice clips synchronized to digits; independent turret hit sounds and spatial source; pause/resume; focus loss silence and manual recovery; 27 bounded sources.");
                    wait=EditorApplication.timeSinceStartup+2.5;phase=2;return;
                }
                if(phase==2)
                {
                    s.DamageHull(70);s.Advance(1);Need(Count(SoundCue.HullImpact)>0&&Count(SoundCue.HullLow)>0,"Hull/low warning missing");
                    s.DamageHull(20);s.Advance(1);Need(Count(SoundCue.HullCritical)>0,"Critical warning missing");
                    s.DamageHull(100);Need(s.State==DiveState.Defeat&&Count(SoundCue.Defeat)==1&&a.ActiveGameplayVoices==0,"Defeat audio cleanup");
                    s.BeginAttempt();Need(s.Hull==100&&s.Elapsed==0&&a.CountdownNumber==3,"Retry reset");s.Advance(3.01f);phase=3;return;
                }
                if(phase==3)
                {
                    for(int i=0;i<100&&s.IsRunning;i++){s.Advance(.1f);foreach(var enemy in s.Enemies)if(enemy.CanBeHit)enemy.TakeHit(100);}
                    if(s.IsRunning)return;
                    Need(s.State==DiveState.Victory&&s.Elapsed==480&&s.Spawned==DiveSession.Waves.Length,"Eight-minute route did not reach victory");
                    Need(Count(SoundCue.Victory)==1,"Victory cue missing/duplicate");
                    for(int i=0;i<12;i++){s.BeginAttempt();s.Advance(3.01f);s.DamageHull(100);}
                    Need(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length==27,"Sources leaked after retries");
                    Need(!Object.FindFirstObjectByType<DeepSignal.Motion.DiveMotionPreview>().EnabledByOperator,"Audio armed movement preview");
                    checks.Add("Hull impacts, two warning thresholds; defeat and retry; complete 480-second route/all scheduled spawns to victory; twelve additional retries without source growth; platform preview stays disabled.");
                    s.ui.secondary.onClick.Invoke();phase=4;return;
                }
                if(phase==4)
                {
                    if(!a.IsMenu||Time.timeSinceLevelLoad<1)return;
                    Need(Object.FindObjectsByType<DiveAudioDirector>(FindObjectsSortMode.None).Length==1,"Director leaked between scenes");
                    Need(a.SourceCount==23&&Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length==1,"Menu source/listener count after return");
                    checks.Add("Return to MainMenu: one scene-owned director, one listener, 23 menu sources, no previous combat voices.");
                    Need(errors.Count==0,string.Join("\n",errors));Finish(true,string.Join("\n",checks));
                }
            }
            catch(Exception e){Finish(false,e.ToString());}
        }
        static void Restore(){if(hadMusic)PlayerPrefs.SetFloat("DeepSignal.Music",oldMusic);else PlayerPrefs.DeleteKey("DeepSignal.Music");if(hadEffects)PlayerPrefs.SetFloat("DeepSignal.Effects",oldEffects);else PlayerPrefs.DeleteKey("DeepSignal.Effects");PlayerPrefs.Save();}
        static void Finish(bool ok,string detail)
        {
            if(!running)return;Restore();running=false;
            File.WriteAllText("../../Docs/Tests/Stage10_PlayMode.json",JsonUtility.ToJson(new Result{success=ok,detail=detail,utc=DateTime.UtcNow.ToString("O"),errors=errors.ToArray()},true));
            EditorApplication.ExitPlaymode();
        }
        [Serializable]class Result{public bool success;public string detail,utc;public string[] errors;}
    }
}
