using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using DeepSignal.Motion;
using FutuRIFT;

namespace DeepSignal.Hardware
{
    // Endpoint follows the lecture (6065); output signs follow the working CapsuleController reference.
    // The standard RTU-TVP plugin encodes frames; the external application owns COM setup.
    // These are game cue ceilings, not a calibration or manufacturer safety rating.
    public sealed class FutuRiftOutput : IMotionOutput, IDisposable
    {
        public const int DefaultPort=6065;
        public const float PitchLimit=MotionCueLimits.Pitch,RollLimit=MotionCueLimits.Roll,DegreesPerSecond=MotionCueLimits.DegreesPerSecond;
        readonly GuardedSender sender;
        readonly FutuRIFTController controller;
        public bool IsRunning=>sender.IsConnected;
        public long Packets=>sender.Packets;
        public string Fault=>sender.Fault;
        public bool SampleTimedOut=>sender.SampleTimedOut;
        public int Port{get;}
        public MotionCommand Current{get;private set;}
        public FutuRiftOutput():this(DefaultPort){}
        FutuRiftOutput(int port)
        {
            if(port<1024||port>65535)throw new ArgumentOutOfRangeException(nameof(port));
            Port=port;
            sender=new GuardedSender(new IPEndPoint(IPAddress.Loopback,port));
            controller=new FutuRIFTController(sender);
        }
#if UNITY_EDITOR
        // Caller must own the receiver or use the separately verified NO_SERIAL emulator.
        public static FutuRiftOutput CreateIsolatedReceiver(int port)
        {
            if(port==DefaultPort||port==50505)throw new ArgumentException("Editor test must not target production or legacy receiver ports");
            return new FutuRiftOutput(port);
        }
#endif
        public void Begin()
        {
            if(IsRunning)return;
            // Retain the last command rather than introducing an extra step to zero on resume.
            controller.Pitch=Current.Pitch;controller.Roll=Current.Roll;
            sender.Connect();controller.Start();
        }
        public void Submit(MotionCommand command)=>Submit(command,.1f);
        public void Submit(MotionCommand command,float dt)
        {
            if(!IsRunning)return;
            if(!command.IsFinite||!float.IsFinite(dt)||dt<=0||dt>.25f){End();throw new ArgumentException("Invalid or stale game sample");}
            // Match CapsuleController: invert both visible vessel axes before the vendor encoder.
            // Do not modify the bridge or apply an additional inversion elsewhere.
            float targetPitch=-Math.Clamp(command.Pitch,-PitchLimit,PitchLimit);
            float targetRoll=-Math.Clamp(command.Roll,-RollLimit,RollLimit);
            float step=DegreesPerSecond*dt;
            Current=new MotionCommand(Move(Current.Pitch,targetPitch,step),Move(Current.Roll,targetRoll,step));
            controller.Pitch=Current.Pitch;controller.Roll=Current.Roll;sender.FreshSample();
        }
        static float Move(float current,float target,float max)=>current+Math.Clamp(target-current,-max,max);
        public void End()
        {
            // Matches plugin Stop: cease packets, no invented park command.
            // The controller application determines the resulting physical behaviour.
            sender.Disconnect();controller.Stop();
        }
        public void Dispose(){End();sender.Dispose();}
        sealed class GuardedSender:ISender,IDisposable
        {
            readonly object gate=new();readonly IPEndPoint endpoint;
            UdpClient udp;bool connected;long fresh;
            public long Packets{get;private set;}
            public string Fault{get;private set;}="";
            public bool SampleTimedOut{get;private set;}
            public bool IsConnected{get{lock(gate)return connected;}}
            public GuardedSender(IPEndPoint endpoint){this.endpoint=endpoint;}
            public void Connect()
            {lock(gate){udp?.Dispose();udp=new UdpClient(AddressFamily.InterNetwork);connected=true;fresh=Stopwatch.GetTimestamp();Fault="";SampleTimedOut=false;}}
            public void FreshSample(){lock(gate)fresh=Stopwatch.GetTimestamp();}
            public void Disconnect(){lock(gate){connected=false;udp?.Dispose();udp=null;}}
            public void Send(byte[] bytes)
            {
                lock(gate)
                {
                    if(!connected)return;
                    if((Stopwatch.GetTimestamp()-fresh)/(double)Stopwatch.Frequency>.5)
                    {SampleTimedOut=true;Fault="No fresh game samples for 0.5 s; stream stopped";Disconnect();return;}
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
