using UnityEngine;
using DeepSignal.Audio;

namespace DeepSignal.Gameplay
{
    public sealed class DiveTurret : MonoBehaviour
    {
        public event System.Action Fired;
        public Transform yawPivot,pitchPivot,recoil,muzzle;
        public LineRenderer tracer;
        public Transform reticle,impact,flash;
        public DiveWeaponEffects waterEffects;
        public int Shots { get; private set; }
        public float AimActivity { get; private set; }
        public int Hits { get; private set; }
        public bool EffectsVisible => tracer.enabled || flash.gameObject.activeSelf || impact.gameObject.activeSelf || (waterEffects && waterEffects.Visible);
        private Quaternion yawRest,pitchRest;
        private Vector3 recoilRest;
        private float yaw,pitch,cooldown,effectTime,recoilValue;
        private bool armed;
        private DiveSession session;
        public void Initialize(DiveSession owner)
        {
            session=owner;yawRest=yawPivot.localRotation;pitchRest=pitchPivot.localRotation;recoilRest=recoil.localPosition;
            armed=false;StopEffects();
        }
        public void ResetForAttempt()
        {
            Shots=Hits=0;yaw=pitch=cooldown=effectTime=recoilValue=0;
            yawPivot.localRotation=yawRest;pitchPivot.localRotation=pitchRest;recoil.localPosition=recoilRest;
            StopEffects();
        }
        public void Tick(float dt, Vector3 point, bool held, bool allowInput)
        {
            if(waterEffects)waterEffects.Tick(dt,session.ManualSimulation);
            cooldown=Mathf.Max(0,cooldown-dt);effectTime-=dt;recoilValue=Mathf.MoveTowards(recoilValue,0,dt*9);
            if(!held)armed=true;
            if(allowInput)
            {
                Aim(point,dt);
                reticle.gameObject.SetActive(true);
                Vector3 aimEnd=muzzle.position+muzzle.forward*45;
                if(Physics.Raycast(muzzle.position,muzzle.forward,out var aimHit,45,~0,QueryTriggerInteraction.Ignore))aimEnd=aimHit.point;
                reticle.position=aimEnd;
                reticle.localScale=Vector3.one*Mathf.Clamp(Vector3.Distance(muzzle.position,aimEnd)*.003f,.035f,.14f);
                if(held && armed)TryFire();
            }
            else { armed=false;reticle.gameObject.SetActive(false); }
            recoil.localPosition=recoilRest+recoil.parent.InverseTransformVector(-muzzle.forward*.09f*recoilValue);
            if(effectTime<=0){tracer.enabled=false;flash.gameObject.SetActive(false);impact.gameObject.SetActive(false);}
        }
        public void Aim(Vector3 point,float dt)
        {
            Vector3 local=session.ship.InverseTransformDirection(point-yawPivot.position);
            float desiredYaw=Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-48,48);
            float desiredPitch=Mathf.Clamp(-Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg,-30,28);
            float oldYaw=yaw,oldPitch=pitch;
            yaw=Mathf.MoveTowardsAngle(yaw,desiredYaw,dt*125);pitch=Mathf.MoveTowardsAngle(pitch,desiredPitch,dt*100);
            AimActivity=Mathf.Clamp01((Mathf.Abs(Mathf.DeltaAngle(oldYaw,yaw))+Mathf.Abs(Mathf.DeltaAngle(oldPitch,pitch)))/Mathf.Max(.001f,dt)/55f);
            yawPivot.localRotation=yawRest;pitchPivot.localRotation=pitchRest;
            yawPivot.Rotate(session.ship.up,yaw,Space.World);
            pitchPivot.Rotate(session.ship.TransformDirection(Quaternion.Euler(0,yaw,0)*Vector3.right),pitch,Space.World);
        }
        public bool TryFire()
        {
            if(!session.IsRunning || cooldown>.0001f)return false;
            cooldown=.25f;Shots++;recoilValue=1;effectTime=.075f;
            Fired?.Invoke();
            DiveAudioDirector.Current?.Play(SoundCue.Gunshot,muzzle.position,muzzle);
            Vector3 end=muzzle.position+muzzle.forward*45;
            Vector3 normal=-muzzle.forward;bool organic=false,hasHit=false;
            if(Physics.SphereCast(muzzle.position,.055f,muzzle.forward,out var hit,45,~0,QueryTriggerInteraction.Ignore))
            {
                end=hit.point;
                var target=hit.collider.GetComponentInParent<CombatTarget>();
                normal=hit.normal;hasHit=true;organic=target is DiveEnemy;
                if(target && target.CanBeHit){target.TakeHit(10);Hits++;session.ConfirmHit();}
                DiveAudioDirector.Current?.Play(organic?SoundCue.OrganicImpact:SoundCue.ArmorImpact,hit.point);
                impact.position=hit.point;impact.gameObject.SetActive(true);
            }
            tracer.SetPosition(0,muzzle.position);tracer.SetPosition(1,end);tracer.enabled=true;
            flash.gameObject.SetActive(true);
            if(waterEffects){waterEffects.Fire(muzzle.position,end,normal,organic,hasHit);tracer.enabled=false;flash.gameObject.SetActive(false);impact.gameObject.SetActive(false);}
            return true;
        }
        public void StopEffects()
        {
            armed=false;AimActivity=0;
            if(waterEffects)waterEffects.Clear();
            if(tracer)tracer.enabled=false;
            if(flash)flash.gameObject.SetActive(false);
            if(impact)impact.gameObject.SetActive(false);
            if(reticle)reticle.gameObject.SetActive(false);
        }
    }
}
