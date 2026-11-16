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
        bool recoverableTimeout;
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
            Disarm();output?.Dispose();output=next;Faulted=false;recoverableTimeout=false;
            Status="Standard plugin / 127.0.0.1:"+Port+"; waiting for Start";
        }
        public void Bind(DiveSession next)
        {
            Disarm(Configured?"Waiting for Start; controller application owns COM setup":Status);
            if(session){session.SimulationAdvanced-=Advance;session.HullDamaged-=Impact;session.StateTransition-=Transition;session.AttemptReset-=Reset;session.ResumeRequested-=PrepareResume;}
            session=next;
            if(session){session.SimulationAdvanced+=Advance;session.HullDamaged+=Impact;session.StateTransition+=Transition;session.AttemptReset+=Reset;session.ResumeRequested+=PrepareResume;}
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
            Faulted=false;recoverableTimeout=false;Status="Enabled; waiting for Start / Resume";
            if(session && session.IsRunning)Arm();
        }
        public void Disarm(string reason="Stream stopped; external controller application owns stopping")
        {
            // Focus loss or a manual pause can arrive before Poll sees the timer fault.
            // Preserve that fault instead of turning it into an ordinary pause.
            if(Armed && !Faulted && output!=null && !output.IsRunning && !string.IsNullOrEmpty(output.Fault))
            {Faulted=true;recoverableTimeout=output.SampleTimedOut;reason=FaultStatus(output.Fault);}
            Armed=false;output?.End();Status=reason;
        }
        void Reset()
        {
            impactTime=-100;Disarm();Faulted=false;recoverableTimeout=false;
            Status="New attempt; waiting for countdown";
        }
        void Impact(int damage,Vector3 point){impactTime=session.Elapsed;impactSide=Mathf.Sign(session.ship.InverseTransformPoint(point).x);}
        void Transition(DiveState state)
        {
            if(state==DiveState.Playing){Arm();return;}
            if(Faulted){Disarm(Status);return;}
            Disarm(state==DiveState.Paused?"Paused; Resume restarts after countdown":"Waiting / ended; no game motion packets");
        }
        void Advance(float dt)
        {
            if(!Armed)return;
            if(!session.IsRunning){Disarm();return;}
            if(!output.IsRunning){Fail(output.Fault,output.SampleTimedOut);return;}
            try{output.Submit(DiveCueMap.Evaluate(session.Elapsed,session.Elapsed-impactTime,impactSide,out _),dt);}
            catch(Exception){Fail("Invalid game sample; stream stopped");}
        }
        void Fail(string reason,bool timeout=false)
        {
            Faulted=true;recoverableTimeout=timeout;
            Disarm(FaultStatus(reason));
        }
        string FaultStatus(string reason)=>reason+(recoverableTimeout?"; paused — check controller, then Resume":"; restart attempt or explicitly enable after checking");
        string FaultNotice=>recoverableTimeout?
            "Motion paused after a delay.\nCheck the controller app, then press Resume.":
            "Motion stopped. Check the controller app.\nRestore motion in F8 or restart the run.";
        bool PrepareResume()
        {
            if(!Enabled || !Faulted)return true;
            if(string.IsNullOrEmpty(session.PauseNotice))session.PauseForHardware(FaultNotice);
            // Only an explicit Continue/X request can clear a sample timeout.
            // Transport/packet faults keep their existing operator recovery path.
            if(!recoverableTimeout)return false;
            Faulted=false;recoverableTimeout=false;
            Disarm("Recovery requested; waiting for a fresh resume countdown");
            return true;
        }
        public void Poll()
        {
            if(Armed && !output.IsRunning)Fail(output.Fault,output.SampleTimedOut);
            if(Faulted && Enabled && session && (session.State==DiveState.Playing || session.State==DiveState.Countdown ||
                (session.State==DiveState.Paused && string.IsNullOrEmpty(session.PauseNotice))))
                session.PauseForHardware(FaultNotice);
        }
        public void Dispose(){Bind(null);output?.Dispose();output=null;}
    }
}
