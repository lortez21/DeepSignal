using System;
using DeepSignal.Gameplay;
using DeepSignal.Motion;
using UnityEngine;

namespace DeepSignal.Hardware
{
    // Start/Resume explicitly start the attempt. No external game profile or F8 arm step.
    public sealed class DiveChair:IDisposable
    {
        FutuRiftOutput output;
        DiveSession session;
        float impactTime=-100,impactSide;
        public bool Armed{get;private set;}
        public bool Enabled{get;private set;}=true;
        public bool Faulted{get;private set;}
        public bool Configured=>output!=null;
        public long Packets=>output?.Packets??0;
        public MotionCommand Current=>output?.Current??default;
        public int Port=>output?.Port??FutuRiftOutput.DefaultPort;
        public string Status{get;private set;}="Recording test — no UDP output";
        public void UseStandardBridge()=>SetOutput(new FutuRiftOutput());
#if UNITY_EDITOR
        public void UseIsolatedReceiver(int port)=>SetOutput(FutuRiftOutput.CreateIsolatedReceiver(port));
        public void UseIsolatedEmulator()=>UseIsolatedReceiver(6066);
#endif
        void SetOutput(FutuRiftOutput next)
        {
            Disarm();output?.Dispose();output=next;Faulted=false;
            Status="Standard plugin / 127.0.0.1:"+Port+"; waiting for Start";
        }
        public void Bind(DiveSession next)
        {
            Disarm(Configured?"Waiting for Start; controller application owns COM setup":Status);
            if(session){session.SimulationAdvanced-=Advance;session.HullDamaged-=Impact;session.StateTransition-=Transition;session.AttemptReset-=Reset;}
            session=next;
            if(session){session.SimulationAdvanced+=Advance;session.HullDamaged+=Impact;session.StateTransition+=Transition;session.AttemptReset+=Reset;}
        }
        public bool Arm()
        {
            if(!Enabled||Faulted||!Configured||!session||!session.IsRunning)return false;
            try{output.Begin();Armed=true;Status="Sending to 127.0.0.1:"+Port+" — no physical-chair acknowledgement";return true;}
            catch(Exception e){Fail("Could not start stream ("+e.GetType().Name+")");return false;}
        }
        public void SetEnabled(bool value)
        {
            Enabled=value;
            if(!value){Disarm("Motion switched OFF by operator");return;}
            Faulted=false;Status="Enabled; waiting for Start / Resume";
            if(session && session.IsRunning)Arm();
        }
        public void Disarm(string reason="Stream stopped; external controller application owns stopping")
        {Armed=false;output?.End();Status=reason;}
        void Reset(){impactTime=-100;Faulted=false;Disarm("New attempt; waiting for countdown");}
        void Impact(int damage,Vector3 point){impactTime=session.Elapsed;impactSide=Mathf.Sign(session.ship.InverseTransformPoint(point).x);}
        void Transition(DiveState state)
        {
            if(state==DiveState.Playing){Arm();return;}
            Disarm(state==DiveState.Paused?"Paused; Resume restarts after countdown":"Waiting / ended; no game motion packets");
        }
        void Advance(float dt)
        {
            if(!Armed)return;
            if(!session.IsRunning){Disarm();return;}
            if(!output.IsRunning){Fail(output.Fault);return;}
            try{output.Submit(DiveCueMap.Evaluate(session.Elapsed,session.Elapsed-impactTime,impactSide,out _),dt);}
            catch(Exception){Fail("Invalid game sample; stream stopped");}
        }
        void Fail(string reason){Faulted=true;Disarm(reason+"; restart attempt or explicitly enable after checking");}
        public void Poll(){if(Armed && !output.IsRunning)Fail(output.Fault);}
        public void Dispose(){Bind(null);output?.Dispose();output=null;}
    }
}
