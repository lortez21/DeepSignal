using UnityEngine;
using DeepSignal.Audio;

namespace DeepSignal.Gameplay
{
    public enum EnemyKind { Rammer, Hunter }
    public enum EnemyPhase { Approach, Telegraph, Strike, Retreat, Defeated, Finished }
    public sealed class DiveEnemy : CombatTarget
    {
        public EnemyKind kind;
        public bool smoothRetreat;
        public Animator animator;
        public LineRenderer warning;
        public Collider hitShape;
        public int Health { get; private set; }
        public EnemyPhase Phase { get; private set; }
        public bool AttackConsumed { get; private set; }
        public override bool CanBeHit => Health>0 && Phase!=EnemyPhase.Finished;
        public bool IsAttacker => CanBeHit && Phase!=EnemyPhase.Retreat;
        public Vector3 AimPoint => transform.TransformPoint(new Vector3(0,.1f,.65f));
        private DiveSession session;
        private float clock, stagger, side, height;
        private Vector3 start, hold;
        private Renderer[] renderers;
        private MaterialPropertyBlock flash;

        public void Initialize(DiveSession owner, int serial)
        {
            session=owner;Health=kind==EnemyKind.Rammer?60:30;
            side=serial%2==0?-1:1; height=1.2f+(serial%3)*.65f;
            start=new Vector3(side*(4+serial%3),height,31+serial%3*2);
            hold=new Vector3(side*(3.0f+serial%2),height,12);
            clock=0;stagger=0;AttackConsumed=false;hitShape.enabled=true;
            renderers=GetComponentsInChildren<Renderer>();flash=new MaterialPropertyBlock();
            SetPhase(EnemyPhase.Approach); Place(start);
        }
        private void SetPhase(EnemyPhase phase)
        {
            Phase=phase;clock=0;
            string clip=phase==EnemyPhase.Telegraph?"Telegraph":phase==EnemyPhase.Strike?"Attack":phase==EnemyPhase.Defeated?"Defeat":"Swim";
            animator.CrossFadeInFixedTime(clip,.14f);
            warning.enabled=phase==EnemyPhase.Telegraph;
            if(phase==EnemyPhase.Approach)DiveAudioDirector.Current?.Play(kind==EnemyKind.Rammer?SoundCue.RammerApproach:SoundCue.HunterApproach,transform.position,transform);
            if(phase==EnemyPhase.Telegraph)DiveAudioDirector.Current?.Play(kind==EnemyKind.Rammer?SoundCue.RammerAttack:SoundCue.HunterAttack,transform.position,transform);
            if(phase==EnemyPhase.Defeated)DiveAudioDirector.Current?.Play(kind==EnemyKind.Rammer?SoundCue.RammerDeath:SoundCue.HunterDeath,transform.position);
        }
        private void Place(Vector3 local)
        {
            transform.position=session.ship.TransformPoint(local);
            Vector3 toward=session.ship.TransformPoint(new Vector3(side*2.8f,.2f,3.5f))-transform.position;
            if(toward.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(toward,session.ship.up);
        }
        public void Tick(float dt)
        {
            if(Phase==EnemyPhase.Finished)return;
            if(stagger>0)
            {
                stagger-=dt;
                if(stagger<=0)
                {
                    foreach(var r in renderers)r.SetPropertyBlock(null);
                    animator.CrossFadeInFixedTime(Phase==EnemyPhase.Telegraph?"Telegraph":Phase==EnemyPhase.Strike?"Attack":"Swim",.1f);
                }
                // Hit feedback does not freeze the approach or permit permanent stun-lock.
            }
            clock+=dt;
            switch(Phase)
            {
                case EnemyPhase.Approach:
                    float pressure=Mathf.Lerp(1,.85f,Mathf.InverseLerp(90,400,session.Elapsed));
                    float duration=(kind==EnemyKind.Rammer?5.6f:3.8f)*pressure;
                    float t=Mathf.Clamp01(clock/duration);
                    Vector3 local=Vector3.Lerp(start,hold,t);
                    if(kind==EnemyKind.Hunter)local.x+=side*2*Mathf.Sin(t*Mathf.PI);
                    Place(local);
                    if(t>=1)SetPhase(EnemyPhase.Telegraph);
                    break;
                case EnemyPhase.Telegraph:
                    Place(hold);
                    warning.startWidth=warning.endWidth=.025f+.012f*Mathf.Sin(clock*8);
                    if(clock>=(kind==EnemyKind.Rammer?1.15f:.75f))SetPhase(EnemyPhase.Strike);
                    break;
                case EnemyPhase.Strike:
                    float attackDuration=kind==EnemyKind.Rammer?1.1f:.8f;
                    Vector3 impact=new Vector3(side*2.8f,.2f,4.6f);
                    Place(Vector3.Lerp(hold,impact,Mathf.Clamp01(clock/attackDuration)));
                    if(clock>=attackDuration)
                    {
                        if(!AttackConsumed){AttackConsumed=true;session.DamageHull(kind==EnemyKind.Rammer?20:12,transform.position);}
                        start=session.ship.InverseTransformPoint(transform.position);
                        SetPhase(EnemyPhase.Retreat);
                    }
                    break;
                case EnemyPhase.Retreat:
                    Vector3 retreat=Vector3.Lerp(start,new Vector3(side*9,-2,-6),Mathf.Clamp01(clock/2.3f));
                    transform.position=session.ship.TransformPoint(retreat);
                    var retreatRotation=Quaternion.LookRotation(session.ship.TransformDirection(new Vector3(side,0,-1)),session.ship.up);
                    transform.rotation=smoothRetreat?Quaternion.RotateTowards(transform.rotation,retreatRotation,dt*130):retreatRotation;
                    if(clock>=2.3f)Finish();
                    break;
                case EnemyPhase.Defeated:
                    transform.position+=Vector3.down*dt*.9f;
                    if(clock>=2.3f)Finish();
                    break;
            }
        }
        public override void TakeHit(int damage)
        {
            if(!CanBeHit || damage<=0 || !session.IsRunning)return;
            DiveAudioDirector.Current?.Play(kind==EnemyKind.Rammer?SoundCue.RammerHit:SoundCue.HunterHit,transform.position,transform);
            Health=Mathf.Max(0,Health-damage);
            if(Health==0)
            {
                stagger=0; hitShape.enabled=false;warning.enabled=false;
                foreach(var r in renderers)r.SetPropertyBlock(null);
                SetPhase(EnemyPhase.Defeated);session.RegisterKill(kind);return;
            }
            animator.CrossFadeInFixedTime("Hit",.05f);stagger=.22f;
            flash.SetColor("_EmissionColor",new Color(.12f,.30f,.32f));
            foreach(var r in renderers)if(r!=warning)r.SetPropertyBlock(flash);
        }
        private void Finish(){Phase=EnemyPhase.Finished;hitShape.enabled=false;gameObject.SetActive(false);}
        public void SetAnimationRunning(bool active){if(animator)animator.speed=active?1:0;}
    }
}
