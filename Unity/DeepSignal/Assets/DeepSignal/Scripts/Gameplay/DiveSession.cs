using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;

namespace DeepSignal.Gameplay
{
    public enum DiveState { Preparing, Countdown, Playing, Paused, Victory, Defeat }
    public readonly struct DiveResult
    {
        public readonly bool won; public readonly float time,progress; public readonly int score,kills,hull,bonus;
        public DiveResult(bool won,float time,float progress,int score,int kills,int hull,int bonus)
        {this.won=won;this.time=time;this.progress=progress;this.score=score;this.kills=kills;this.hull=hull;this.bonus=bonus;}
    }
    public sealed class DiveSession : MonoBehaviour
    {
        public Transform ship,view,leftPose,rightPose;
        public Camera playerCamera;
        public InputActionAsset controls;
        public DiveRoute route;
        public DiveTurret leftGun,rightGun;
        public DiveEnemy rammerPrefab,hunterPrefab;
        public Transform runtimeCreatures;
        public Text readout,instructions;
        public Image hullBar;
        public RouteSection[] sections;
        public ParticleSystem silt;
        public DiveInterface ui;
        public event Action<float> SimulationAdvanced;
        public event Action<int> CountdownChanged;
        public event Action<DiveState> StateTransition;
        public event Action AttemptReset;
        public event Action<int,Vector3> HullDamaged;
        public DiveState State { get; private set; }=DiveState.Playing;
        public DiveResult Result { get; private set; }
        public float Countdown { get; private set; }
        public bool HasFocus => focused;
        private TrainingBeacon[] training;
        private InputAction pauseAction;
        public bool ManualSimulation { get; set; }
        public float Elapsed { get; private set; }
        public int Hull { get; private set; }=100;
        public int Score { get; private set; }
        public int Kills { get; private set; }
        public int Spawned { get; private set; }
        public int PeakAttackers { get; private set; }
        public int HullImpacts { get; private set; }
        public bool Initialized { get; private set; }
        public bool IsRunning => Initialized && State==DiveState.Playing && Hull>0 && Elapsed<DiveRoute.Duration && focused;
        public bool Arrived => Elapsed>=DiveRoute.Duration && Hull>0;
        public float Progress => route.Distance(Elapsed)/route.Length;
        public IReadOnlyList<DiveEnemy> Enemies => enemies;
        private readonly List<DiveEnemy> enemies=new();
        private InputAction leftFire,rightFire,leftTracked,rightTracked;
        private bool focused=true;
        private int nextWave;
        private float lookYaw,lookPitch,hitTimer,damageTimer;
        private Animation[] mechanisms;
        private bool animationRunning;
        public static readonly Wave[] Waves={
            // Four singles after the tutorial, nine pairs, then twelve mixed triples.
            new(38,false),new(54,false),new(70,false),new(86,false),
            new(104,false),new(107,false),new(123,false),new(126,false),
            new(142,true),new(145,false),new(161,false),new(164,true),new(180,false),new(183,false),
            new(199,true),new(202,false),new(218,false),new(221,true),new(237,true),new(240,false),new(256,false),new(259,true),
            new(274,false),new(276,false),new(279,true),new(290,false),new(292,true),new(295,true),
            new(306,false),new(308,true),new(311,false),new(322,false),new(324,true),new(327,true),
            new(338,false),new(340,false),new(343,true),new(354,false),new(356,true),new(359,true),
            new(370,false),new(372,false),new(375,true),new(386,false),new(388,true),new(391,true),
            new(402,false),new(404,true),new(407,false),new(418,false),new(420,true),new(423,true),
            new(434,false),new(436,true),new(439,true),new(450,false),new(452,true),new(455,true)};

        private void OnEnable(){controls?.Enable();}
        private void OnDisable(){controls?.Disable();SetAnimations(false);leftGun?.StopEffects();rightGun?.StopEffects();}
        private void Start()
        {
            leftFire=controls.FindAction("Bench/LeftFire",true);rightFire=controls.FindAction("Bench/RightFire",true);
            leftTracked=controls.FindAction("Tracking/LeftTracked",true);rightTracked=controls.FindAction("Tracking/RightTracked",true);
            leftGun.Initialize(this);rightGun.Initialize(this);
            mechanisms=ship.GetComponentsInChildren<Animation>();
            foreach(var a in mechanisms)if(a.transform.IsChildOf(leftGun.transform)||a.transform.IsChildOf(rightGun.transform))a.enabled=false;
                else if(a.clip){a.clip.wrapMode=WrapMode.Loop;a.Play();}
            training=FindObjectsByType<TrainingBeacon>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            pauseAction=controls.FindAction("Bench/Pause",true);
            Initialized=true;SetShip();
            if(ui){animationRunning=true;ui.Initialize(this);SetState(DiveState.Preparing);}else SetAnimations(true);
            RefreshHUD();
        }
        private void Update()
        {
            if(ManualSimulation || !Initialized)return;
            if(ui && focused && (pauseAction.WasPressedThisFrame() || (Keyboard.current!=null && Keyboard.current.xKey.wasPressedThisFrame)))TogglePause();
            if(!ui || State==DiveState.Playing)DesktopLook();
            Advance(Mathf.Min(Time.unscaledDeltaTime,.1f));
            if(IsRunning)
            {
                Physics.SyncTransforms();
                bool xr=XRSettings.isDeviceActive;
                Ray desktop=playerCamera.ScreenPointToRay(Mouse.current!=null?(Vector3)Mouse.current.position.ReadValue():new Vector3(Screen.width/2,Screen.height/2));
                TickGun(leftGun,leftPose,leftFire,leftTracked,xr,desktop,true,Time.unscaledDeltaTime);
                TickGun(rightGun,rightPose,rightFire,rightTracked,xr,desktop,false,Time.unscaledDeltaTime);
            }
        }
        private void TickGun(DiveTurret gun,Transform pose,InputAction fire,InputAction tracked,bool xr,Ray desktop,bool left,float dt)
        {
            bool valid=!xr||tracked.ReadValue<float>()>.5f;
            Ray ray=xr?new Ray(pose.position,pose.forward):desktop;
            Vector3 point=ray.GetPoint(40);
            if(Physics.Raycast(ray,out var hit,45,~0,QueryTriggerInteraction.Ignore))point=hit.point;
            bool held=xr?fire.ReadValue<float>()>.5f:Mouse.current!=null&&(left?Mouse.current.leftButton.isPressed:Mouse.current.rightButton.isPressed);
            gun.Tick(dt,point,held,valid);
        }
        public void Advance(float dt)
        {
            if(!Initialized || dt<=0)return;
            if(ui && State==DiveState.Countdown && focused)
            {
                int oldNumber=Mathf.CeilToInt(Countdown);
                Countdown=Mathf.Max(0,Countdown-dt);
                int number=Mathf.CeilToInt(Countdown);
                if(number!=oldNumber && number>0)CountdownChanged?.Invoke(number);
                if(Countdown<=.0001f)SetState(DiveState.Playing);
                RefreshHUD();return;
            }
            if(!IsRunning){SetAnimations(false);leftGun.StopEffects();rightGun.StopEffects();RefreshHUD();return;}
            SetAnimations(true);Elapsed=Mathf.Min(DiveRoute.Duration,Elapsed+dt);SetShip();
            for(int i=enemies.Count-1;i>=0;i--)
            {
                if(!IsRunning)break;
                var enemy=enemies[i];enemy.Tick(dt);
                if(enemy.Phase==EnemyPhase.Finished){enemies.RemoveAt(i);Destroy(enemy.gameObject);}
            }
            int attackers=0;foreach(var e in enemies)if(e.IsAttacker)attackers++;
            while(nextWave<Waves.Length && Waves[nextWave].time<=Elapsed && IsRunning && attackers<3)
            {
                var wave=Waves[nextWave++];var enemy=Instantiate(wave.hunter?hunterPrefab:rammerPrefab,runtimeCreatures);
                enemy.Initialize(this,Spawned++);enemies.Add(enemy);attackers++;
            }
            PeakAttackers=Mathf.Max(PeakAttackers,attackers);
            hitTimer=Mathf.Max(0,hitTimer-dt);damageTimer=Mathf.Max(0,damageTimer-dt);
            if(ui && State==DiveState.Playing && (Hull<=0 || Arrived))Finish();
            if(!IsRunning){SetAnimations(false);leftGun.StopEffects();rightGun.StopEffects();}
            RefreshHUD();
            SimulationAdvanced?.Invoke(dt);
        }
        private void SetShip()
        {
            ship.SetPositionAndRotation(DiveRoute.Position(Elapsed),DiveRoute.Rotation(Elapsed));
            if(sections!=null)foreach(var section in sections)
            {
                bool active=Elapsed>=section.from-55 && Elapsed<=section.to+40;
                if(section.root.activeSelf!=active)section.root.SetActive(active);
            }
        }
        public void DamageHull(int damage, Vector3? impactPosition=null)
        {
            if(!IsRunning || damage<=0)return;
            Hull=Mathf.Max(0,Hull-damage);HullImpacts++;damageTimer=.45f;
            HullDamaged?.Invoke(damage,impactPosition??ship.position);
            if(ui && Hull==0)Finish();
        }
        public void RegisterKill(EnemyKind kind){if(!IsRunning)return;Kills++;Score+=kind==EnemyKind.Rammer?100:150;}
        public void ConfirmHit(){hitTimer=.16f;}
        private void SetAnimations(bool active)
        {
            if(animationRunning==active)return;animationRunning=active;
            foreach(var e in enemies)if(e)e.SetAnimationRunning(active);
            if(mechanisms!=null)foreach(var a in mechanisms)if(a && a.enabled)foreach(AnimationState state in a)state.speed=active?1:0;
            if(silt){if(active)silt.Play();else silt.Pause();}
        }
        private void DesktopLook()
        {
            if(XRSettings.isDeviceActive || !focused)return;
            if(Mouse.current!=null && Mouse.current.middleButton.isPressed)
            {
                var delta=Mouse.current.delta.ReadValue();lookYaw=Mathf.Clamp(lookYaw+delta.x*.08f,-95,95);lookPitch=Mathf.Clamp(lookPitch-delta.y*.08f,-50,50);
                view.localRotation=Quaternion.Euler(lookPitch,lookYaw,0);
            }
            if(Keyboard.current!=null&&Keyboard.current.rKey.wasPressedThisFrame){lookYaw=lookPitch=0;view.localRotation=Quaternion.identity;}
        }
        private void RefreshHUD()
        {
            if(ui){ui.Refresh();return;}
            if(!readout)return;
            readout.text=$"КОРПУС  {Hull:000}     ОЧКИ  {Score:0000}     {Mathf.FloorToInt(Elapsed/60):0}:{Mathf.FloorToInt(Elapsed%60):00} / 8:00\n{DiveRoute.Chapter(Elapsed)}  ·  МАРШРУТ {Progress*100:0}%";
            hullBar.rectTransform.anchorMax=new Vector2(.03f+.94f*Hull/100f,.34f);
            hullBar.color=Hull>35?new Color(.25f,.8f,.8f):new Color(1,.35f,.15f);
            readout.color=damageTimer>0?new Color(1,.4f,.2f):hitTimer>0?Color.white:new Color(.65f,.9f,.92f);
            instructions.text=Hull==0?"КОРПУС ПОВРЕЖДЁН · ПРОСМОТР ОСТАНОВЛЕН":Arrived?"АППАРАТ ДОСТИГ ДОКА":Elapsed<30?
                (XRSettings.isDeviceActive?"КУРКИ — ОГОНЬ · НАВЕДИ ПУШКИ НА МИШЕНИ":"МЫШЬ — ПРИЦЕЛ · ЛКМ / ПКМ — ПУШКИ · СКМ — ОБЗОР · R — ВПЕРЁД"):
                damageTimer>0?"УДАР ПО КОРПУСУ":hitTimer>0?"ПОПАДАНИЕ":"";
        }
        private void OnApplicationFocus(bool value)
        {
            focused=value;
            if(!value){if(ui && Initialized && (State==DiveState.Playing || State==DiveState.Countdown))SetState(DiveState.Paused);
                SetAnimations(false);leftGun?.StopEffects();rightGun?.StopEffects();ui?.CancelPointer();}
        }
        public void BeginAttempt()
        {
            if(!ui || !Initialized || !focused || (State!=DiveState.Preparing && State!=DiveState.Victory && State!=DiveState.Defeat))return;
            ResetAttempt();Countdown=3;SetState(DiveState.Countdown);
        }
        public void ReturnToPreparation()
        {if(!ui || !Initialized)return;ResetAttempt();SetState(DiveState.Preparing);}
        public void TogglePause()
        {
            if(!ui || !focused)return;
            if(State==DiveState.Playing || State==DiveState.Countdown)SetState(DiveState.Paused);
            else if(State==DiveState.Paused)Resume();
        }
        public void Resume()
        {if(State!=DiveState.Paused || !focused)return;Countdown=3;SetState(DiveState.Countdown);}
        private void Finish()
        {
            if(State!=DiveState.Playing)return;
            bool won=Arrived;int bonus=won?500+Hull*5:0;Score+=bonus;
            Result=new DiveResult(won,Elapsed,Progress,Score,Kills,Hull,bonus);
            SetState(won?DiveState.Victory:DiveState.Defeat);
        }
        private void SetState(DiveState state)
        {
            State=state;SetAnimations(IsRunning);
            leftGun.StopEffects();rightGun.StopEffects();
            if(ui)ui.StateChanged();
            StateTransition?.Invoke(state);
            if(state==DiveState.Countdown)CountdownChanged?.Invoke(Mathf.CeilToInt(Countdown));
        }
        private void ResetAttempt()
        {
            SetAnimations(false);
            foreach(Transform child in runtimeCreatures){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            enemies.Clear();Elapsed=0;Hull=100;Score=Kills=Spawned=PeakAttackers=HullImpacts=nextWave=0;
            hitTimer=damageTimer=Countdown=0;Result=default;
            foreach(var target in training)if(target)target.ResetTarget();
            leftGun.ResetForAttempt();rightGun.ResetForAttempt();
            if(!XRSettings.isDeviceActive){lookYaw=lookPitch=0;view.localRotation=Quaternion.identity;}
            if(silt){silt.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);silt.Simulate(0,true,true);}
            if(mechanisms!=null)foreach(var a in mechanisms)if(a && a.enabled && a.clip)
            {a.Rewind();a.Play();foreach(AnimationState clip in a)clip.speed=0;}
            SetShip();Physics.SyncTransforms();
            AttemptReset?.Invoke();
        }
        private void OnApplicationPause(bool value){OnApplicationFocus(!value);}
        [Serializable] public struct RouteSection { public GameObject root;public float from,to; }
        public readonly struct Wave { public readonly float time;public readonly bool hunter;public Wave(float t,bool h){time=t;hunter=h;} }
    }
}
