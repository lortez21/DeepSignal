using DeepSignal.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DeepSignal.Hardware
{
    // Live tactile events follow Player (physical devices or its Haptic Visualizer).
    // Chair streaming follows Start/Resume through the standard plugin.
    public sealed class DiveHardware : MonoBehaviour
    {
        public static DiveHardware Current { get; private set; }
        public static bool TestWithoutDevices;
        public HapticRouter Haptics { get; private set; }
        public BhapticsOutput Output { get; private set; }
        public RecordingHapticOutput Recording { get; private set; }
        public DiveChair Chair { get; private set; }
#if UNITY_EDITOR
        IsolatedVisualizerOutput isolatedVisualizer;
        public bool PlayerVisualizerReviewReady=>isolatedVisualizer!=null && isolatedVisualizer.Ready;
        public string PlayerVisualizerReviewStatus=>isolatedVisualizer?.Status??"Isolated Player review disabled";
        public int PlayerVisualizerReviewAccepted=>isolatedVisualizer?.Native.Accepted??0;
        public int PlayerVisualizerReviewRejected=>isolatedVisualizer?.Native.Rejected??0;

        // Explicit Editor-only opt-in. Recording and the isolated chair path remain intact.
        // No production build can enable this review bridge.
        public bool UsePlayerVisualizerForIsolatedReview()
        {
            if(!TestWithoutDevices || Recording==null || Output!=null)
                throw new System.InvalidOperationException("Player review requires TestWithoutDevices and Recording output");
            bool armed=Haptics.Armed,playing=Haptics.Playing;
            float gain=Haptics.Gain;int gloveMotors=Haptics.GloveMotors;
            isolatedVisualizer?.Dispose();
            isolatedVisualizer=new IsolatedVisualizerOutput(Recording);
            Haptics=new HapticRouter(isolatedVisualizer){Gain=gain,GloveMotors=gloveMotors};
            Haptics.Arm(armed);Haptics.SetPlaying(playing);
            isolatedVisualizer.Poll();
            return !isolatedVisualizer.Blocked;
        }

        sealed class IsolatedVisualizerOutput : IHapticOutput,System.IDisposable
        {
            readonly RecordingHapticOutput recording;
            public readonly BhapticsOutput Native=new();
            public bool Blocked { get; private set; }
            public bool Ready=>!Blocked && Native.Ready && !Native.HasPhysicalDevices;
            public string Status=>Blocked?"REVIEW STOPPED: physical haptic device detected":Native.Status;
            float retryAt;
            public IsolatedVisualizerOutput(RecordingHapticOutput recording)
            {this.recording=recording;Native.Initialize();retryAt=Time.unscaledTime+5;}
            public void Poll()
            {
                if(Blocked)return;
                Native.Refresh();
                if(Native.HasPhysicalDevices)
                {Blocked=true;Native.Stop();return;}
                if(!Native.Ready && Time.unscaledTime>=retryAt)
                {
                    retryAt=Time.unscaledTime+5;Native.Dispose();Native.Initialize();
                    if(Native.HasPhysicalDevices){Blocked=true;Native.Stop();}
                }
            }
            bool CanSend()
            {
                // Re-check immediately before each request. A detected device latches
                // this bridge off; removing it alone never re-enables the native path.
                Poll();return Ready;
            }
            public void Play(string id,float intensity,float angle)
            {recording.Play(id,intensity,angle);if(CanSend())Native.Play(id,intensity,angle);}
            public void Pulse(HapticPosition position,int[] motors,int milliseconds)
            {recording.Pulse(position,motors,milliseconds);if(CanSend())Native.Pulse(position,motors,milliseconds);}
            public void Stop(){recording.Stop();Native.Stop();}
            public void Dispose(){Native.Dispose();}
        }
#endif
        DiveSession session;
        bool panel;
        public bool OperatorPanelVisible=>panel;
        float pollAt;
        float retryAt,diagnosticsAt,testAt;
        bool tactileEnabled=true;
        Vector2 scroll;
        string notice="Connect devices in their applications. Start / Resume controls game motion.";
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
            if(!TestWithoutDevices)Chair.UseStandardBridge();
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
            notice=value?"Live haptics enabled for bHaptics Player and its visualizer":"Tactile feedback switched off";
        }
        void Update()
        {
#if UNITY_EDITOR
            isolatedVisualizer?.Poll();
#endif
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
            string tactileStatus=Recording!=null?"программная запись без устройств":
                !tactileEnabled?"выключена":Output==null||!Output.Ready?"нет связи с bHaptics Player":
                Output.HasPhysicalDevices?"Player подключён; устройств: "+Output.ConnectedCount:
                "визуализатор Player; физических устройств нет";
            ReadinessSummary="Тактильность: "+tactileStatus+
                "\nFutuRift: "+(Chair.Faulted?"ошибка — поток остановлен":!Chair.Enabled?"выключен":Chair.Armed?"команды отправляются":Chair.Configured?"Start запустит передачу через приложение":"только программная проверка");
            try
            {
                var report=new HardwareReport{utc=System.DateTime.UtcNow.ToString("O"),gameState=session?session.State.ToString():"MainMenu",
                    elapsed=session?session.Elapsed:0,tactileEnabled=tactileEnabled,tactileArmed=Haptics.Armed,
                    tactilePlaying=Haptics.Playing,bhapticsStatus=Output?.Status??"Recording only",devices=Output?.DeviceSummary??"No physical devices",
                    lastRequest=Output?.LastRequest??Haptics.LastCue,accepted=Output?.Accepted??0,rejected=Output?.Rejected??0,
                    bhapticsPlayerConnected=Output?.PlayerConnected??false,physicalDeviceCount=Output?.ConnectedCount??0,
                    hapticVisualizerOnly=Output?.PreviewOnly??false,
                    chairConfigured=Chair.Configured,chairEnabled=Chair.Enabled,chairFaulted=Chair.Faulted,chairArmed=Chair.Armed,chairStatus=Chair.Status,packets=Chair.Packets,chairUdpPort=Chair.Port};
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
            public bool tactileEnabled,tactileArmed,tactilePlaying,bhapticsPlayerConnected,hapticVisualizerOnly,chairConfigured,chairEnabled,chairFaulted,chairArmed;
            public float elapsed;public int accepted,rejected,physicalDeviceCount,chairUdpPort;public long packets;
        }
        void OnApplicationFocus(bool focus){if(!focus){Haptics?.SetPlaying(false);Chair?.Disarm("Focus lost; stream stopped");}}
        void OnApplicationPause(bool pause){if(pause){Haptics?.SetPlaying(false);Chair?.Disarm("Application paused; stream stopped");}}
        void OnDisable(){Haptics?.Arm(false);Chair?.Disarm();}
        void OnDestroy()
        {
            if(Current!=this)return;
            SceneManager.sceneLoaded-=SceneLoaded;Bind(null);Output?.Dispose();Chair?.Dispose();Current=null;
#if UNITY_EDITOR
            isolatedVisualizer?.Dispose();isolatedVisualizer=null;
#endif
        }
        void OnGUI()
        {
            if(Haptics==null || Chair==null)return;
            if(GUI.Button(new Rect(12,Screen.height-38,Mathf.Min(760,Screen.width-24),28),
                "HARDWARE / F8   |   Tactile: "+(Haptics.Armed?(Output?.PreviewOnly==true?"PLAYER PREVIEW / NO DEVICES":"ON"):Output?.Status??"TEST")+"   |   Chair: "+(Chair.Faulted?"FAULT":!Chair.Enabled?"OFF":Chair.Armed?"SENDING":Chair.Configured?"AUTO / WAITING":"TEST")))panel=!panel;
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
            bool enabled=GUILayout.Toggle(tactileEnabled,"Live haptics to bHaptics Player (devices / Haptic Visualizer)");
            if(enabled!=tactileEnabled)SetTactileEnabled(enabled);
            GUI.enabled=true;
            GUILayout.Label("Intensity: "+Mathf.RoundToInt(Haptics.Gain*100)+"%");
            Haptics.Gain=GUILayout.HorizontalSlider(Haptics.Gain,0,1);
            GUILayout.Label("Gloves — automatic SDK layout; optional model override");
            int choice=Haptics.GloveMotors==6?1:Haptics.GloveMotors==8?2:0;
            int selected=GUILayout.Toolbar(choice,new[]{"Automatic","DK2 — 6 motors","DK3 — 8 motors"});
            Haptics.GloveMotors=selected==1?6:selected==2?8:0;
            if(GUILayout.Button("Reconnect bHaptics Player"))
            {Haptics.Arm(false);Output?.Dispose();Output?.Initialize();notice="Reconnecting Player. Live events resume automatically; device presence is shown separately.";}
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
            GUILayout.Label("Standard controller application: localhost UDP "+Chair.Port+". Choose the chair COM port in that application.\nNo DeepSignal JSON profile required. Start / Resume sends motion after countdown.\nStopping UDP is NOT an emergency stop; the bridge controls what happens next.");
            GUI.enabled=Chair.Configured && !TestWithoutDevices;
            bool motion=GUILayout.Toggle(Chair.Enabled,"Motion with Start / Resume (normally ON)");
            if(motion!=Chair.Enabled)Chair.SetEnabled(motion);
            if(Chair.Faulted && GUILayout.Button("Checked fault — restore motion"))Chair.SetEnabled(true);
            GUI.enabled=true;
            if(GUILayout.Button("Stop command stream / switch motion OFF"))Chair.SetEnabled(false);
            GUILayout.Label("Diagnostic report: "+DiagnosticPath);
            GUILayout.EndScrollView();
            if(GUILayout.Button("Close"))panel=false;
            GUILayout.EndArea();
        }
    }
}
