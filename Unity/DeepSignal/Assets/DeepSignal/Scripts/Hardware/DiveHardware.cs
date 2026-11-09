using DeepSignal.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DeepSignal.Hardware
{
    // Tactile feedback follows connected Player devices automatically; chair activation remains explicit.
    public sealed class DiveHardware : MonoBehaviour
    {
        public static DiveHardware Current { get; private set; }
        public static bool TestWithoutDevices;
        public HapticRouter Haptics { get; private set; }
        public BhapticsOutput Output { get; private set; }
        public RecordingHapticOutput Recording { get; private set; }
        public DiveChair Chair { get; private set; }
        DiveSession session;
        bool panel;
        public bool OperatorPanelVisible=>panel;
        float pollAt;
        float retryAt,diagnosticsAt,testAt;
        bool tactileEnabled=true;
        Vector2 scroll;
        string notice="Tactile feedback connects automatically. Chair motion is enabled separately.";
        string lastLogStatus;
        public string ReadinessSummary { get; private set; }="Проверка оборудования…";
        public string DiagnosticPath=>System.IO.Path.Combine(Application.persistentDataPath,"HardwareStatus.json");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
#if UNITY_EDITOR
            TestWithoutDevices=System.IO.File.Exists("Library/DeepSignal.HardwareTest.active");
#endif
            if(Current)return;
            new GameObject("DeepSignal hardware — operator controlled").AddComponent<DiveHardware>();
        }
        void Awake()
        {
            if(Current && Current!=this){Destroy(gameObject);return;}
            Current=this;DontDestroyOnLoad(gameObject);
            Chair=new DiveChair();
            if(!TestWithoutDevices && System.IO.File.Exists(DiveChair.ProfilePath))Chair.LoadProfile();
            if(TestWithoutDevices){Recording=new RecordingHapticOutput();Haptics=new HapticRouter(Recording);}
            else {Output=new BhapticsOutput();Haptics=new HapticRouter(Output);Output.Initialize();}
            SceneManager.sceneLoaded+=SceneLoaded;
        }
        void SceneLoaded(Scene scene,LoadSceneMode mode){Bind(FindFirstObjectByType<DiveSession>());}
        public void Bind(DiveSession next)
        {
            if(session)
            {
                session.leftGun.Fired-=Left;session.rightGun.Fired-=Right;
                session.StateTransition-=Transition;session.SimulationAdvanced-=Advance;
                session.AttemptReset-=ResetAttempt;session.HullDamaged-=Impact;
            }
            Haptics?.SetPlaying(false);session=next;
            Chair?.Bind(next);
            if(!session)return;
            session.leftGun.Fired+=Left;session.rightGun.Fired+=Right;
            session.StateTransition+=Transition;session.SimulationAdvanced+=Advance;
            session.AttemptReset+=ResetAttempt;session.HullDamaged+=Impact;
            if(session.Initialized)Transition(session.State);
        }
        void Left()=>Haptics.Fire(true);
        void Right()=>Haptics.Fire(false);
        void ResetAttempt()=>Haptics.Reset();
        void Advance(float dt)=>Haptics.Advance(dt,session.Elapsed);
        void Impact(int damage,Vector3 point)
        {
            Vector3 local=session.ship.InverseTransformPoint(point);
            Haptics.Impact(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg);
        }
        void Transition(DiveState state)
        {
            Haptics.SetPlaying(state==DiveState.Playing && session.HasFocus);
            WriteDiagnostics();
        }
        public void SetTactileEnabled(bool value)
        {
            tactileEnabled=value;
            Haptics.Arm(value && (Recording!=null || (Output!=null && Output.Ready)));
            notice=value?"Automatic tactile feedback enabled":"Tactile feedback switched off";
        }
        void Update()
        {
            if(Keyboard.current!=null && Keyboard.current.f8Key.wasPressedThisFrame)panel=!panel;
            Chair?.Poll();
            if(Output!=null && Time.unscaledTime>=pollAt)
            {
                pollAt=Time.unscaledTime+1;
                bool lost=Output.Refresh();
                if(lost || !Output.Ready)Haptics.Arm(false);
                if(!Output.PlayerConnected && Time.unscaledTime>=retryAt)
                {
                    retryAt=Time.unscaledTime+5;
                    Haptics.Arm(false);Output.Dispose();Output.Initialize();
                }
                // No backlog is replayed. Only subsequent live game events reach restored devices.
                bool desired=tactileEnabled && Output.Ready;
                if(Haptics.Armed!=desired)Haptics.Arm(desired);
                Haptics.SetPlaying(session && session.IsRunning);
            }
            if(Time.unscaledTime>=diagnosticsAt){diagnosticsAt=Time.unscaledTime+2;WriteDiagnostics();}
        }
        public void TestTactile(string cue)
        {
            if(Time.unscaledTime<testAt || !Haptics.Armed || (session && session.IsRunning))return;
            testAt=Time.unscaledTime+1;Haptics.TestCue(cue);WriteDiagnostics();
        }
        public void WriteDiagnostics()
        {
            if(Haptics==null || Chair==null)return;
            ReadinessSummary="Тактильность: "+(Haptics.Armed?"подключена":Output!=null&&Output.Ready?"выключена":"устройства не подключены")+
                "\nКресло: "+(Chair.Armed?"передача движения":Chair.Prepared?"готово к старту":Chair.Configured?"ожидает включения оператором":"не настроено — движение выключено");
            try
            {
                var report=new HardwareReport{utc=System.DateTime.UtcNow.ToString("O"),gameState=session?session.State.ToString():"MainMenu",
                    elapsed=session?session.Elapsed:0,tactileEnabled=tactileEnabled,tactileArmed=Haptics.Armed,
                    tactilePlaying=Haptics.Playing,bhapticsStatus=Output?.Status??"Recording only",devices=Output?.DeviceSummary??"No physical devices",
                    lastRequest=Output?.LastRequest??Haptics.LastCue,accepted=Output?.Accepted??0,rejected=Output?.Rejected??0,
                    chairConfigured=Chair.Configured,chairArmed=Chair.Armed,chairStatus=Chair.Status,packets=Chair.Packets};
                System.IO.Directory.CreateDirectory(Application.persistentDataPath);
                System.IO.File.WriteAllText(DiagnosticPath,JsonUtility.ToJson(report,true));
                string state=report.bhapticsStatus+" | tactile="+report.tactileArmed+" | "+report.chairStatus;
                if(state!=lastLogStatus){lastLogStatus=state;Debug.Log("[DeepSignal hardware] "+state);}
            }
            catch(System.IO.IOException){}catch(System.UnauthorizedAccessException){}
        }
        [System.Serializable] class HardwareReport
        {
            public string utc,gameState,bhapticsStatus,devices,lastRequest,chairStatus;
            public bool tactileEnabled,tactileArmed,tactilePlaying,chairConfigured,chairArmed;
            public float elapsed;public int accepted,rejected;public long packets;
        }
        void OnApplicationFocus(bool focus){if(!focus){Haptics?.SetPlaying(false);Chair?.Disarm("Focus lost; stream stopped");}}
        void OnApplicationPause(bool pause){if(pause){Haptics?.SetPlaying(false);Chair?.Disarm("Application paused; stream stopped");}}
        void OnDisable(){Haptics?.Arm(false);Chair?.Disarm();}
        void OnDestroy()
        {
            if(Current!=this)return;
            SceneManager.sceneLoaded-=SceneLoaded;Bind(null);Output?.Dispose();Chair?.Dispose();Current=null;
        }
        void OnGUI()
        {
            if(Haptics==null || Chair==null)return;
            if(GUI.Button(new Rect(12,Screen.height-38,Mathf.Min(760,Screen.width-24),28),
                "HARDWARE / F8   |   Tactile: "+(Haptics.Armed?"ON":Output?.Status??"TEST")+"   |   Chair: "+(Chair.Armed?"STREAMING":Chair.Configured?"READY / OFF":"NOT CONFIGURED")))panel=!panel;
            if(!panel)return;
            var rect=new Rect(15,15,680,Mathf.Min(830,Screen.height-65));
            var oldColor=GUI.color;GUI.color=new Color(.035f,.045f,.055f,1);
            GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=oldColor;
            GUILayout.BeginArea(rect,GUI.skin.box);
            GUILayout.Label("DEEP SIGNAL / HARDWARE — F8 to close");
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("bHaptics: "+(Output?.Status??"TEST / no devices"));
            GUILayout.Label(Output?.DeviceSummary??"Recording only");
            GUILayout.Space(8);GUILayout.Label(notice);
            bool enabled=GUILayout.Toggle(tactileEnabled,"Automatic tactile feedback (connected bHaptics devices)");
            if(enabled!=tactileEnabled)SetTactileEnabled(enabled);
            GUI.enabled=true;
            GUILayout.Label("Intensity: "+Mathf.RoundToInt(Haptics.Gain*100)+"%");
            Haptics.Gain=GUILayout.HorizontalSlider(Haptics.Gain,0,1);
            GUILayout.Label("Gloves — automatic SDK layout; optional model override");
            int choice=Haptics.GloveMotors==6?1:Haptics.GloveMotors==8?2:0;
            int selected=GUILayout.Toolbar(choice,new[]{"Automatic","DK2 — 6 motors","DK3 — 8 motors"});
            Haptics.GloveMotors=selected==1?6:selected==2?8:0;
            if(GUILayout.Button("Reconnect bHaptics Player"))
            {Haptics.Arm(false);Output?.Dispose();Output?.Initialize();notice="Reconnecting. Paired devices will be enabled automatically.";}
            GUI.enabled=Haptics.Armed && !(session && session.IsRunning);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Test left recoil"))TestTactile("weapon_left");
            if(GUILayout.Button("Test right recoil"))TestTactile("weapon_right");
            if(GUILayout.Button("Test hull hit"))TestTactile("hull_impact");
            GUILayout.EndHorizontal();GUI.enabled=true;
            if(GUILayout.Button("Stop tactile feedback"))SetTactileEnabled(false);
            GUILayout.Label("Last cue: "+Haptics.LastCue+" / cues: "+Haptics.CueCount);
            GUILayout.Label("SDK requests accepted: "+(Output?.Accepted??0)+" / rejected: "+(Output?.Rejected??0));
            GUILayout.Label(Output?.LastRequest??"Recording only");
            GUILayout.Space(12);
            GUILayout.Label("FutuRift: "+Chair.Status);
            GUILayout.Label("Packets sent: "+Chair.Packets+" (not confirmation of chair movement)");
            GUILayout.Label("Only load a profile verified by the installation operator.\nStopping UDP is NOT an emergency stop; the bridge controls what happens next.");
            if(GUILayout.Button("Load documented installation profile (output stays OFF)"))Chair.LoadProfile();
            GUI.enabled=Chair.Configured && !TestWithoutDevices;
            if(GUILayout.Button("Operator checked installation — ENABLE MOTION FOR NEXT START"))Chair.Prepare();
            GUI.enabled=true;
            if(GUILayout.Button("Stop command stream / disarm"))Chair.Disarm();
            GUILayout.Label("Diagnostic report: "+DiagnosticPath);
            GUILayout.EndScrollView();
            if(GUILayout.Button("Close"))panel=false;
            GUILayout.EndArea();
        }
    }
}
