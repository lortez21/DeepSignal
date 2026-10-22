using UnityEngine;
using UnityEngine.UI;

namespace DeepSignal.Gameplay
{
    public sealed class DiveWaterAtmosphere : MonoBehaviour
    {
        public DiveSession session;public ParticleSystem[] bubbles;public Renderer[] caustics;
        public Image leftWarning,rightWarning;public Text warning;public Light warningLight;
        float impactAt=-100,impactSide;MaterialPropertyBlock block;
        void OnEnable(){session.SimulationAdvanced+=Tick;session.HullDamaged+=Damage;session.StateTransition+=Transition;session.AttemptReset+=ResetEffects;}
        void OnDisable(){if(!session)return;session.SimulationAdvanced-=Tick;session.HullDamaged-=Damage;session.StateTransition-=Transition;session.AttemptReset-=ResetEffects;}
        void Start(){ResetEffects();Transition(session.State);}
        void Damage(int amount,Vector3 position){impactAt=session.Elapsed;impactSide=Mathf.Sign(session.ship.InverseTransformPoint(position).x);}
        void Transition(DiveState state)
        {
            bool running=state==DiveState.Playing;
            foreach(var p in bubbles)if(p){if(running)p.Play();else p.Pause();}
            if(!running){SetWarning(0,0,"");if(warningLight)warningLight.intensity=0;}
        }
        void ResetEffects(){impactAt=-100;foreach(var p in bubbles)if(p)p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);SetWarning(0,0,"");if(warningLight)warningLight.intensity=0;Tick(0);}
        void Tick(float dt)
        {
            block??=new MaterialPropertyBlock();block.SetFloat("_EffectTime",session.Elapsed);
            foreach(var r in caustics)if(r)r.SetPropertyBlock(block);
            if(!session.IsRunning)return;
            if(session.ManualSimulation){if(session.silt)session.silt.Simulate(dt,true,false,false);foreach(var p in bubbles)if(p)p.Simulate(dt,true,false,false);}
            float pulse=Mathf.Clamp01(1-(session.Elapsed-impactAt)/1.1f);bool critical=session.Hull<=35;
            SetWarning(impactSide<=0?pulse:0,impactSide>=0?pulse:0,pulse>.05f?(impactSide<0?"УДАР СЛЕВА":impactSide>0?"УДАР СПРАВА":"УДАР ПО КОРПУСУ"):critical?"КОРПУС КРИТИЧЕН":"");
            if(warningLight)warningLight.intensity=.75f*pulse+(critical?.15f+.12f*Mathf.Sin(session.Elapsed*3):0);
        }
        void SetWarning(float left,float right,string message)
        {if(leftWarning)leftWarning.color=new Color(1,.37f,.08f,left*.8f);if(rightWarning)rightWarning.color=new Color(1,.37f,.08f,right*.8f);if(warning){warning.text=message;warning.enabled=message.Length>0;}}
    }
}
