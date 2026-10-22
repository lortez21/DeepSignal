using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;

namespace DeepSignal.Gameplay
{
    // Stages 5-6 preview starts on Play. Result panels, retry and pause UI await stage 7 approval.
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
        public bool ManualSimulation { get; set; }
        public float Elapsed { get; private set; }
        public int Hull { get; private set; }=100;
        public int Score { get; private set; }
        public int Kills { get; private set; }
        public int Spawned { get; private set; }
        public int PeakAttackers { get; private set; }
        public int HullImpacts { get; private set; }
        public bool Initialized { get; private set; }
        public bool IsRunning => Initialized && Hull>0 && Elapsed<DiveRoute.Duration && focused;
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
            new(52,false),new(70,false),new(90,false),new(108,false),
            new(126,false),new(128,false),new(151,false),new(154,false),new(178,false),new(181,false),
            new(237,true),new(249,true),new(268,false),new(271,true),new(294,false),new(321,true),new(324,false),
            new(342,false),new(344,true),new(347,true),new(363,false),new(365,false),new(368,true),
            new(386,false),new(388,true),new(391,true),new(410,false),new(412,true),new(415,false),
            new(436,false),new(438,true),new(440,true)};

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
            Initialized=true;SetAnimations(true);SetShip();RefreshHUD();
        }
        private void Update()
        {
            if(ManualSimulation || !Initialized)return;
            DesktopLook();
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
            if(!IsRunning){SetAnimations(false);leftGun.StopEffects();rightGun.StopEffects();RefreshHUD();return;}
            SetAnimations(true);Elapsed=Mathf.Min(DiveRoute.Duration,Elapsed+dt);SetShip();
            for(int i=enemies.Count-1;i>=0;i--)
            {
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
            if(!IsRunning){SetAnimations(false);leftGun.StopEffects();rightGun.StopEffects();}
            RefreshHUD();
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
        public void DamageHull(int damage)
        {
            if(!IsRunning || damage<=0)return;
            Hull=Mathf.Max(0,Hull-damage);HullImpacts++;damageTimer=.45f;
        }
        public void RegisterKill(EnemyKind kind){Kills++;Score+=kind==EnemyKind.Rammer?100:150;}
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
            if(!readout)return;
            readout.text=$"КОРПУС  {Hull:000}     ОЧКИ  {Score:0000}     {Mathf.FloorToInt(Elapsed/60):0}:{Mathf.FloorToInt(Elapsed%60):00} / 8:00\n{DiveRoute.Chapter(Elapsed)}  ·  МАРШРУТ {Progress*100:0}%";
            hullBar.rectTransform.anchorMax=new Vector2(.03f+.94f*Hull/100f,.34f);
            hullBar.color=Hull>35?new Color(.25f,.8f,.8f):new Color(1,.35f,.15f);
            readout.color=damageTimer>0?new Color(1,.4f,.2f):hitTimer>0?Color.white:new Color(.65f,.9f,.92f);
            instructions.text=Hull==0?"КОРПУС ПОВРЕЖДЁН · ПРОСМОТР ОСТАНОВЛЕН":Arrived?"АППАРАТ ДОСТИГ ДОКА":Elapsed<45?
                (XRSettings.isDeviceActive?"КУРКИ — ОГОНЬ · НАВЕДИ ПУШКИ НА МИШЕНИ":"МЫШЬ — ПРИЦЕЛ · ЛКМ / ПКМ — ПУШКИ · СКМ — ОБЗОР · R — ВПЕРЁД"):
                damageTimer>0?"УДАР ПО КОРПУСУ":hitTimer>0?"ПОПАДАНИЕ":"";
        }
        private void OnApplicationFocus(bool value){focused=value;if(!value){SetAnimations(false);leftGun?.StopEffects();rightGun?.StopEffects();}}
        private void OnApplicationPause(bool value){OnApplicationFocus(!value);}
        [Serializable] public struct RouteSection { public GameObject root;public float from,to; }
        public readonly struct Wave { public readonly float time;public readonly bool hunter;public Wave(float t,bool h){time=t;hunter=h;} }
    }
}
