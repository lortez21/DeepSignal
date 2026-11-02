using DeepSignal.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DeepSignal.Hardware
{
    // One hardware service across menus/retries. No physical output is armed at startup.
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
        string notice="Enable tactile output separately on each launch.";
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
        void Transition(DiveState state)=>Haptics.SetPlaying(state==DiveState.Playing && session.HasFocus);
        void Update()
        {
            if(Keyboard.current!=null && Keyboard.current.f8Key.wasPressedThisFrame)panel=!panel;
            Chair?.Poll();
            if(Output!=null && Time.unscaledTime>=pollAt)
            {
                pollAt=Time.unscaledTime+1;
                bool lost=Output.Refresh();
                if(Haptics.Armed && (lost || !Output.Ready))
                {Haptics.Arm(false);notice="Connection/device lost. Reconnect and enable again.";}
            }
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
            if(!panel)return;
            var rect=new Rect(15,15,620,710);
            var oldColor=GUI.color;GUI.color=new Color(.035f,.045f,.055f,1);
            GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=oldColor;
            GUILayout.BeginArea(rect,GUI.skin.box);
            GUILayout.Label("DEEP SIGNAL / HARDWARE — F8 to close");
            GUILayout.Label("bHaptics: "+(Output?.Status??"TEST / no devices"));
            GUILayout.Label(Output?.DeviceSummary??"Recording only");
            GUILayout.Space(8);GUILayout.Label(notice);
            GUI.enabled=Output!=null && Output.Ready;
            bool armed=GUILayout.Toggle(Haptics.Armed,"Enable tactile feedback for this session");
            if(armed!=Haptics.Armed){Haptics.Arm(armed);notice=armed?"Enabled. Effects play during the dive.":"Tactile feedback disabled.";}
            GUI.enabled=true;
            GUILayout.Label("Intensity: "+Mathf.RoundToInt(Haptics.Gain*100)+"%");
            Haptics.Gain=GUILayout.HorizontalSlider(Haptics.Gain,0,1);
            GUILayout.Label("Gloves — choose the actual model (unknown = no glove output)");
            int choice=Haptics.GloveMotors==6?1:Haptics.GloveMotors==8?2:0;
            int selected=GUILayout.Toolbar(choice,new[]{"Unknown / off","DK2 — 6 motors","DK3 — 8 motors"});
            Haptics.GloveMotors=selected==1?6:selected==2?8:0;
            if(GUILayout.Button("Reconnect bHaptics Player"))
            {Haptics.Arm(false);Output?.Dispose();Output?.Initialize();notice="Reconnected. Enable feedback after checking the device list.";}
            if(GUILayout.Button("Stop tactile feedback"))Haptics.Arm(false);
            GUILayout.Label("Last cue: "+Haptics.LastCue+" / cues: "+Haptics.CueCount);
            GUILayout.Label("SDK requests accepted: "+(Output?.Accepted??0)+" / rejected: "+(Output?.Rejected??0));
            GUILayout.Space(12);
            GUILayout.Label("FutuRift: "+Chair.Status);
            GUILayout.Label("Packets sent: "+Chair.Packets+" (not confirmation of chair movement)");
            GUILayout.Label("Only load a profile verified by the installation operator.\nStopping UDP is NOT an emergency stop; the bridge controls what happens next.");
            if(GUILayout.Button("Load documented installation profile (output stays OFF)"))Chair.LoadProfile();
            GUI.enabled=Chair.Configured && session && session.IsRunning && !TestWithoutDevices;
            if(GUILayout.Button("Operator checked calibration / stop procedure — ENABLE CHAIR STREAM"))Chair.Arm();
            GUI.enabled=true;
            if(GUILayout.Button("Stop command stream / disarm"))Chair.Disarm();
            if(GUILayout.Button("Close"))panel=false;
            GUILayout.EndArea();
        }
    }
}
