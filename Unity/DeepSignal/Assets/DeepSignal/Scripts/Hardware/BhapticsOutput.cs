using System;
using System.Collections.Generic;
using Bhaptics.SDK2;
using UnityEngine;

namespace DeepSignal.Hardware
{
    public sealed class BhapticsOutput : IHapticOutput, IDisposable
    {
        // A connected Player can render live events in its official Haptic Visualizer
        // even when no physical devices are paired. Device presence is reported separately.
        public bool Ready => initialized && PlayerConnected;
        public bool HasPhysicalDevices => ConnectedCount > 0;
        public bool PreviewOnly => Ready && !HasPhysicalDevices;
        public string Status { get; private set; }="Not initialized";
        public int ConnectedCount { get; private set; }
        public string DeviceSummary { get; private set; }="No connected devices";
        public int Accepted { get; private set; }
        public int Rejected { get; private set; }
        public string LastRequest { get; private set; }="None";
        public bool Initialized=>initialized;
        public bool PlayerConnected { get; private set; }
        readonly Dictionary<HapticPosition,int> gloveSizes=new();
        bool initialized;
        readonly HashSet<HapticPosition> positions=new();
#if UNITY_EDITOR
        // Local diagnostics only: native calls are synchronous on the Unity thread.
        // Log each slow operation once and never include credentials or SDK payloads.
        readonly struct EditorNativeTiming : IDisposable
        {
            static readonly HashSet<string> reported=new();
            readonly string operation;
            readonly long started;
            public EditorNativeTiming(string operation)
            {this.operation=operation;started=System.Diagnostics.Stopwatch.GetTimestamp();}
            public void Dispose()
            {
                double ms=(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                if(ms>=100 && reported.Add(operation))
                    Debug.LogWarning(FormattableString.Invariant($"[DeepSignal/HapticTiming] {operation} took {ms:F1} ms synchronously (first >=100 ms sample for this operation)."));
            }
        }
#endif
        public bool Has(HapticPosition position)=>positions.Contains(position);
        public void Initialize()
        {
            if(initialized)return;
#if UNITY_EDITOR
            using var timing=new EditorNativeTiming("Initialize total");
#endif
            try
            {
                var settings=BhapticsSettings.Instance;
                if(string.IsNullOrWhiteSpace(settings.AppId) || string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.DefaultDeploy))
                {Status="Local bHaptics configuration missing";return;}
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                // One native Windows connection; avoid also starting the SDK universal bridge in Editor.
                BhapticsLibrary.enableUniversal=false;
                if(!bhaptics_library.isPlayerInstalled()){Status="Install bHaptics Player on this PC";return;}
#endif
                initialized=BhapticsLibrary.Initialize(settings.AppId,settings.ApiKey,settings.DefaultDeploy,false);
                if(!initialized){Status="SDK initialization rejected; waiting to retry";BhapticsLibrary.Destroy();return;}
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                // The SDK caches availability separately from its native connection.
                // Refresh it once after EVERY initialization (Destroy does not reset it).
                // This API enumerates Player processes even with autoRun=false: never
                // call it from polling or per-shot device guards on the gameplay thread.
                bool available;
#if UNITY_EDITOR
                using(new EditorNativeTiming("Initialize SDK availability"))available=BhapticsLibrary.IsBhapticsAvailableForce(false);
#else
                available=BhapticsLibrary.IsBhapticsAvailableForce(false);
#endif
                if(!available)
                {Status="bHaptics Player availability check failed";BhapticsLibrary.Destroy();initialized=false;return;}
#endif
                Refresh();
            }
            catch(Exception e){Fault(e);}
        }
        public bool Refresh()
        {
#if UNITY_EDITOR
            using var timing=new EditorNativeTiming("Refresh total");
#endif
            var previous=new HashSet<HapticPosition>(positions);
            positions.Clear(); gloveSizes.Clear(); ConnectedCount=0; PlayerConnected=false;
            if(!initialized)return previous.Count>0;
            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                // The live socket is the transport signal. Process enumeration is slow
                // and adds no useful readiness information to this per-request check.
                bool connected;
#if UNITY_EDITOR
                using(new EditorNativeTiming("Refresh wsIsConnected"))connected=bhaptics_library.wsIsConnected();
#else
                connected=bhaptics_library.wsIsConnected();
#endif
                if(!connected)
                {Status="Waiting for bHaptics Player; reconnecting automatically";DeviceSummary="No Player connection";return previous.Count>0;}
#else
#if UNITY_EDITOR
                using(new EditorNativeTiming("Refresh availability"))BhapticsLibrary.IsBhapticsAvailableForce(false);
#else
                BhapticsLibrary.IsBhapticsAvailableForce(false);
#endif
#endif
                PlayerConnected=true;
                var lines=new List<string>();
                List<HapticDevice> devices;
#if UNITY_EDITOR
                using(new EditorNativeTiming("Refresh GetDevices"))devices=BhapticsLibrary.GetDevices();
#else
                devices=BhapticsLibrary.GetDevices();
#endif
                foreach(var device in devices)
                    if(device.IsConnected)
                    {
                        var position=(HapticPosition)(int)device.Position;positions.Add(position);ConnectedCount++;
                        string name=device.DeviceName??"";
                        if(position==HapticPosition.GloveL || position==HapticPosition.GloveR)
                            gloveSizes[position]=name.IndexOf("DK2",StringComparison.OrdinalIgnoreCase)>=0?6:8;
                        lines.Add(device.Position+" — "+name+" ("+device.Battery+"%)");
                    }
                DeviceSummary=lines.Count>0?string.Join("\n",lines):"No physical devices connected; live events are available in Player Haptic Visualizer";
                Status=HasPhysicalDevices?"Player connected; physical devices detected":"Player connected; visualizer only (0 physical devices)";
            }
            catch(Exception e){Fault(e);}
            return !previous.IsSubsetOf(positions);
        }
        public void Play(string id,float intensity,float angle)
        {
            if(!Ready)return;
            try
            {
                // Stable request IDs prevent repeatedly stacking the same event.
                int request=id switch {"weapon_left"=>101,"weapon_right"=>102,"hull_impact"=>103,"engine_pulse"=>104,"current_wave"=>105,_=>106};
#if UNITY_EDITOR
                using var timing=new EditorNativeTiming("PlayParam request "+request);
#endif
                Track(BhapticsLibrary.PlayParam(id,Mathf.Clamp01(intensity),1,angle,0,request),id);
            }
            catch(Exception e){Fault(e);}
        }
        public void Pulse(HapticPosition position,int[] motors,int milliseconds)
        {
            // Do not suppress absent positions: the Player also displays these motor
            // commands in Haptic Visualizer. This does not mark an absent device connected.
            if(!Ready)return;
            try
            {
                // SDK PlayMotors accepts 8 glove slots; old named DK2 devices use their 6-slot layout.
                if(motors.Length==8 && gloveSizes.TryGetValue(position,out int size) && size==6)
                {var six=new int[6];Array.Copy(motors,six,6);motors=six;}
#if UNITY_EDITOR
                using var timing=new EditorNativeTiming("PlayMotors "+position);
#endif
                Track(BhapticsLibrary.PlayMotors((int)position,motors,milliseconds),position.ToString());
            }
            catch(Exception e){Fault(e);}
        }
        void Track(int request,string cue)
        {
            LastRequest=cue+(request<0?" rejected by SDK":" accepted by SDK");
            if(request<0)Rejected++;else Accepted++;
        }
        public void Stop()
        {
            if(!initialized)return;
#if UNITY_EDITOR
            using var timing=new EditorNativeTiming("StopAll");
#endif
            try{BhapticsLibrary.StopAll();}catch(Exception e){Fault(e);}
        }
        void Fault(Exception e)
        {
            PlayerConnected=false;ConnectedCount=0;positions.Clear();gloveSizes.Clear();
            DeviceSummary="Physical device state unavailable";
            Status="bHaptics unavailable ("+e.GetType().Name+")";
            // Exception text/native logs can contain credentials; do not copy them to our logs.
        }
        public void Dispose()
        {
            Stop();
            if(initialized){try{BhapticsLibrary.Destroy();}catch{}}
            initialized=false;PlayerConnected=false;positions.Clear();gloveSizes.Clear();ConnectedCount=0;
        }
    }
}
