using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using DeepSignal.Motion;
using FutuRIFT;

namespace DeepSignal.Hardware
{
    [Serializable]
    public sealed class FutuRiftProfile
    {
        public string installation="", documentation="", calibration="";
        public bool manufacturerLimitsConfirmed, axisMappingConfirmed, calibrationConfirmed;
        // This transport only implements stopping the stream. The installation must explicitly support it.
        public bool stopStreamBehaviorConfirmed, bridgeTimeoutAndComLossConfirmed, independentEmergencyStopConfirmed;
        public string units="", stopPolicy="";
        public string host="127.0.0.1";
        public int port=6065;
        public float pitchSign,rollSign,restPitch,restRoll,minPitch,maxPitch,minRoll,maxRoll,maxDegreesPerSecond;
        public bool Validate(out string reason)
        {
            reason="Installation profile is incomplete; motion remains disabled.";
            if(string.IsNullOrWhiteSpace(installation)||string.IsNullOrWhiteSpace(documentation)||string.IsNullOrWhiteSpace(calibration))
            {reason="Missing installation name, documentation or calibration reference";return false;}
            if(!manufacturerLimitsConfirmed||!axisMappingConfirmed||!calibrationConfirmed||!stopStreamBehaviorConfirmed||!bridgeTimeoutAndComLossConfirmed||!independentEmergencyStopConfirmed)
            {reason="Operator confirmation missing for limits, axes, calibration, stream/COM loss or emergency stop";return false;}
            if(units!="degrees"||stopPolicy!="stop-stream")
            {reason="This adapter requires documented degrees and stop-stream behavior";return false;}
            if(!IPAddress.TryParse(host,out var ip)||!IPAddress.IsLoopback(ip)||ip.AddressFamily!=AddressFamily.InterNetwork||port<1024||port>65535)return false;
            float[] values={pitchSign,rollSign,restPitch,restRoll,minPitch,maxPitch,minRoll,maxRoll,maxDegreesPerSecond};
            foreach(float f in values)if(!float.IsFinite(f))return false;
            if(Math.Abs(pitchSign)!=1||Math.Abs(rollSign)!=1||maxDegreesPerSecond<=0)
            {reason="Set verified pitch/roll signs (+1/-1) and a positive slew limit";return false;}
            // Encoder bounds are an additional software ceiling, not a manufacturer's safety rating.
            if(minPitch< -15||maxPitch>21||minRoll< -18||maxRoll>18||minPitch>=maxPitch||minRoll>=maxRoll)return false;
            if(restPitch<minPitch||restPitch>maxPitch||restRoll<minRoll||restRoll>maxRoll)return false;
            reason="Profile accepted; physical suitability still depends on the operator's verified installation data.";return true;
        }
    }

    // Uses the supplied vendor encoder. No device discovery or COM access occurs here.
    public sealed class FutuRiftOutput : IMotionOutput, IDisposable
    {
        readonly FutuRiftProfile profile;
        readonly GuardedSender sender;
        readonly FutuRIFTController controller;
        public bool IsRunning=>sender.IsConnected;
        public long Packets=>sender.Packets;
        public string Fault=>sender.Fault;
        public MotionCommand Current{get;private set;}
        public FutuRiftOutput(FutuRiftProfile profile):this(profile,false){}
        FutuRiftOutput(FutuRiftProfile profile,bool isolatedEditorEmulator)
        {
            if(!isolatedEditorEmulator && (profile==null||!profile.Validate(out _)))throw new ArgumentException("A documented, calibrated installation profile is required");
            // Snapshot config so a UI/file edit cannot change limits during a run.
            this.profile=UnityEngine.JsonUtility.FromJson<FutuRiftProfile>(UnityEngine.JsonUtility.ToJson(profile));
            sender=new GuardedSender(new IPEndPoint(IPAddress.Parse(profile.host),profile.port));
            controller=new FutuRIFTController(sender);
        }
#if UNITY_EDITOR
        // Editor-only path for the separately verified NO_SERIAL emulator copy. Never included in a player.
        public static FutuRiftOutput CreateIsolatedEmulator()
        {
            return new FutuRiftOutput(new FutuRiftProfile{host="127.0.0.1",port=6066,
                pitchSign=1,rollSign=1,minPitch=-5,maxPitch=5,minRoll=-6,maxRoll=6,maxDegreesPerSecond=5},true);
        }
#endif
        public void Begin()
        {
            if(IsRunning)return;
            Current=new MotionCommand(profile.restPitch,profile.restRoll);
            controller.Pitch=Current.Pitch;controller.Roll=Current.Roll;
            sender.Connect();controller.Start();
        }
        public void Submit(MotionCommand command)=>Submit(command,.1f);
        public void Submit(MotionCommand command,float dt)
        {
            if(!IsRunning)return;
            if(!command.IsFinite||!float.IsFinite(dt)||dt<=0||dt>.25f){End();throw new ArgumentException("Invalid or stale game sample");}
            float targetPitch=Math.Clamp(profile.restPitch+command.Pitch*profile.pitchSign,profile.minPitch,profile.maxPitch);
            float targetRoll=Math.Clamp(profile.restRoll+command.Roll*profile.rollSign,profile.minRoll,profile.maxRoll);
            float step=profile.maxDegreesPerSecond*dt;
            Current=new MotionCommand(Move(Current.Pitch,targetPitch,step),Move(Current.Roll,targetRoll,step));
            controller.Pitch=Current.Pitch;controller.Roll=Current.Roll;sender.FreshSample();
        }
        static float Move(float current,float target,float max)=>current+Math.Clamp(target-current,-max,max);
        public void End()
        {
            // The confirmed profile explicitly delegates the resulting stop behavior to the installation.
            // This does not send a made-up neutral angle and is not a hardware emergency stop.
            sender.Disconnect();controller.Stop();
        }
        public void Dispose(){End();sender.Dispose();}
        sealed class GuardedSender:ISender,IDisposable
        {
            readonly object gate=new();readonly IPEndPoint endpoint;
            UdpClient udp;bool connected;long fresh;
            public long Packets{get;private set;}
            public string Fault{get;private set;}="";
            public bool IsConnected{get{lock(gate)return connected;}}
            public GuardedSender(IPEndPoint endpoint){this.endpoint=endpoint;}
            public void Connect()
            {lock(gate){udp?.Dispose();udp=new UdpClient(AddressFamily.InterNetwork);connected=true;fresh=Stopwatch.GetTimestamp();Fault="";}}
            public void FreshSample(){lock(gate)fresh=Stopwatch.GetTimestamp();}
            public void Disconnect(){lock(gate){connected=false;udp?.Dispose();udp=null;}}
            public void Send(byte[] bytes)
            {
                lock(gate)
                {
                    if(!connected)return;
                    if((Stopwatch.GetTimestamp()-fresh)/(double)Stopwatch.Frequency>.5)
                    {Fault="No fresh game samples for 0.5 s; stream stopped";Disconnect();return;}
                    if(!MemoryPacketSink.TryDecode(bytes,out _,out _))
                    {Fault="Encoder packet invalid; stream stopped";Disconnect();return;}
                    try{udp.Send(bytes,bytes.Length,endpoint);Packets++;}
                    catch(SocketException){Fault="UDP send failed; stream stopped";Disconnect();}
                    catch(ObjectDisposedException){connected=false;}
                }
            }
            public void Dispose()=>Disconnect();
        }
    }
}
