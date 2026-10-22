using UnityEngine;

namespace DeepSignal.Gameplay
{
    // Visual pool only: the existing cast, cadence and damage remain authoritative.
    public sealed class DiveWeaponEffects : MonoBehaviour
    {
        public Material glow;
        public ParticleSystem muzzleBubbles,impactParticles;
        LineRenderer[] bolts;Vector3[] starts,ends;float[] age;int cursor;
        public bool Visible { get {if(bolts!=null)foreach(var b in bolts)if(b.enabled)return true;return (muzzleBubbles&&muzzleBubbles.particleCount>0)||(impactParticles&&impactParticles.particleCount>0);}}
        void Ensure()
        {
            if(bolts!=null)return;bolts=new LineRenderer[8];starts=new Vector3[8];ends=new Vector3[8];age=new float[8];
            for(int i=0;i<8;i++){var g=new GameObject("Pooled pulse "+i);g.transform.SetParent(transform,false);var b=g.AddComponent<LineRenderer>();b.sharedMaterial=glow;b.useWorldSpace=true;b.positionCount=2;b.startWidth=.028f;b.endWidth=.009f;b.numCapVertices=3;b.startColor=new Color(.35f,1,1);b.endColor=new Color(.12f,.65f,.85f,0);b.enabled=false;bolts[i]=b;}
        }
        public void Fire(Vector3 start,Vector3 end,Vector3 normal,bool organic,bool hasHit)
        {
            Ensure();int i=cursor++%bolts.Length;starts[i]=start;ends[i]=end;age[i]=0;bolts[i].enabled=true;Draw(i);
            if(muzzleBubbles){muzzleBubbles.transform.position=start;muzzleBubbles.Play();muzzleBubbles.Emit(8);}
            if(hasHit&&impactParticles){impactParticles.transform.position=end+normal*.035f;var main=impactParticles.main;main.startColor=organic?new Color(.25f,1,.72f,.75f):new Color(1,.64f,.25f,.85f);impactParticles.Play();impactParticles.Emit(organic?17:11);}
        }
        void Draw(int i)
        {
            Vector3 d=ends[i]-starts[i];float len=d.magnitude,travel=age[i]*180;
            if(travel>len+1){bolts[i].enabled=false;return;}
            Vector3 dir=d.normalized;bolts[i].SetPosition(0,starts[i]+dir*Mathf.Clamp(travel,0,len));bolts[i].SetPosition(1,starts[i]+dir*Mathf.Clamp(travel-1.1f,0,len));
        }
        public void Tick(float dt,bool manual)
        {
            Ensure();for(int i=0;i<bolts.Length;i++)if(bolts[i].enabled){age[i]+=dt;Draw(i);}
            if(manual){if(muzzleBubbles)muzzleBubbles.Simulate(dt,true,false,false);if(impactParticles)impactParticles.Simulate(dt,true,false,false);}
        }
        public void Clear()
        {if(bolts!=null)foreach(var b in bolts)b.enabled=false;if(muzzleBubbles)muzzleBubbles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);if(impactParticles)impactParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
    }
}
