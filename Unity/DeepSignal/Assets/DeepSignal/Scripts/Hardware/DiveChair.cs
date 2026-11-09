using System;
using System.IO;
using DeepSignal.Gameplay;
using DeepSignal.Motion;
using UnityEngine;

namespace DeepSignal.Hardware
{
    // Prepared adapter; no default/auto-enabled physical mode.
    public sealed class DiveChair:IDisposable
    {
        FutuRiftProfile profile;
        FutuRiftOutput output;
        DiveSession session;
        float impactTime=-100,impactSide;
        public bool Armed{get;private set;}
        public bool Prepared{get;private set;}
        public bool Configured=>output!=null;
        public long Packets=>output?.Packets??0;
        public string Status{get;private set;}="Disabled — no commissioned installation profile";
        public static string ProfilePath=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"DeepSignal.futurift.json");
        public void Bind(DiveSession next)
        {
            bool prepared=Prepared && session==null && next;
            Disarm(Configured?"Scene changed; motion is OFF":Status);Prepared=prepared;
            if(session){session.SimulationAdvanced-=Advance;session.HullDamaged-=Impact;session.StateTransition-=Transition;session.AttemptReset-=Reset;}
            session=next;
            if(session){session.SimulationAdvanced+=Advance;session.HullDamaged+=Impact;session.StateTransition+=Transition;session.AttemptReset+=Reset;}
        }
        public bool LoadProfile(string path=null)
        {
            Disarm("Loading installation profile");output?.Dispose();output=null;profile=null;
            try
            {
                if(!File.Exists(path??ProfilePath)){Status="Installation profile not found: "+(path??ProfilePath);return false;}
                var candidate=JsonUtility.FromJson<FutuRiftProfile>(File.ReadAllText(path??ProfilePath));
                if(candidate==null){Status="Empty installation profile; output blocked";return false;}
                if(!candidate.Validate(out string reason)){Status=reason+"; output blocked";return false;}
                output=new FutuRiftOutput(candidate);profile=candidate;
                Status="Profile loaded for "+profile.installation+"; output is OFF";return true;
            }
            catch(Exception e){Status="Profile unavailable ("+e.GetType().Name+"); output blocked";return false;}
        }
#if UNITY_EDITOR
        public void UseIsolatedEmulator()
        {
            Disarm();output?.Dispose();profile=null;output=FutuRiftOutput.CreateIsolatedEmulator();
            Status="EDITOR TEST / isolated NO_SERIAL emulator on 127.0.0.1:6066";
        }
#endif
        public bool Arm()
        {
            if(!Configured||output==null||!session||!session.IsRunning){Status="Start the dive first, then enable after the operator's check";return false;}
            try{output.Begin();Prepared=false;Armed=true;Status="Streaming — UDP has NO chair/COM acknowledgement";return true;}
            catch(Exception e){Disarm("Could not start stream ("+e.GetType().Name+")");return false;}
        }
        // Explicit operator consent can be given in the menu, before the headset user presses Start.
        public bool Prepare()
        {
            if(!Configured){Status="Missing installation profile: "+ProfilePath;return false;}
            if(session && session.IsRunning)return Arm();
            Prepared=true;Status="Enabled by operator; waiting for the next dive countdown";return true;
        }
        public void Disarm(string reason="Stream stopped; use the installation's stop procedure")
        {Armed=Prepared=false;output?.End();Status=reason;}
        void Reset(){impactTime=-100;bool prepared=Prepared;Disarm("Attempt reset; motion is OFF");Prepared=prepared;}
        void Impact(int damage,Vector3 point){impactTime=session.Elapsed;impactSide=Mathf.Sign(session.ship.InverseTransformPoint(point).x);}
        void Transition(DiveState state)
        {
            if(state==DiveState.Playing && Prepared){Prepared=false;Arm();}
            else if(state!=DiveState.Playing && state!=DiveState.Countdown && state!=DiveState.Preparing)
                Disarm("Pause/end: stream stopped; operator re-enable required");
        }
        void Advance(float dt)
        {
            if(!Armed)return;
            if(!session.IsRunning){Disarm();return;}
            if(!output.IsRunning){Disarm(output.Fault);return;}
            try{output.Submit(DiveCueMap.Evaluate(session.Elapsed,session.Elapsed-impactTime,impactSide,out _),dt);}
            catch(Exception){Disarm("Invalid game sample; stream stopped");}
        }
        public void Poll()
        {if(Armed && !output.IsRunning)Disarm(output.Fault);}
        public void Dispose(){Bind(null);output?.Dispose();}
    }
}
