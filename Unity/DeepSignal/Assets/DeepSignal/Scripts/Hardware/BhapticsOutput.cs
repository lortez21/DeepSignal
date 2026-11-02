using System;
using System.Collections.Generic;
using Bhaptics.SDK2;
using UnityEngine;

namespace DeepSignal.Hardware
{
    public sealed class BhapticsOutput : IHapticOutput, IDisposable
    {
        public bool Ready { get; private set; }
        public string Status { get; private set; }="Not initialized";
        public int ConnectedCount { get; private set; }
        public string DeviceSummary { get; private set; }="No connected devices";
        public int Accepted { get; private set; }
        public int Rejected { get; private set; }
        bool initialized;
        readonly HashSet<HapticPosition> positions=new();
        public bool Has(HapticPosition position)=>positions.Contains(position);
        public void Initialize()
        {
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
                initialized=true;
                BhapticsLibrary.Initialize(settings.AppId,settings.ApiKey,settings.DefaultDeploy,false);
                Refresh();
            }
            catch(Exception e){Fault(e);}
        }
        public bool Refresh()
        {
            var previous=new HashSet<HapticPosition>(positions);
            positions.Clear(); ConnectedCount=0; Ready=false;
            if(!initialized)return previous.Count>0;
            try
            {
                BhapticsLibrary.IsBhapticsAvailableForce(false);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                if(!bhaptics_library.isPlayerRunning() || !bhaptics_library.wsIsConnected())
                {Status="Start bHaptics Player, then reconnect";DeviceSummary="No Player connection";return previous.Count>0;}
#endif
                var lines=new List<string>();
                foreach(var device in BhapticsLibrary.GetDevices())
                    if(device.IsConnected)
                    {positions.Add((HapticPosition)(int)device.Position);ConnectedCount++;lines.Add(device.Position+" — "+device.DeviceName+" ("+device.Battery+"%)");}
                DeviceSummary=lines.Count>0?string.Join("\n",lines):"Pair and assign devices in bHaptics Player";
                Ready=ConnectedCount>0;
                Status=Ready?"Player connected; devices detected":"Player connected; no devices";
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
                Track(BhapticsLibrary.PlayParam(id,Mathf.Clamp01(intensity),1,angle,0,request));
            }
            catch(Exception e){Fault(e);}
        }
        public void Pulse(HapticPosition position,int[] motors,int milliseconds)
        {
            if(!Ready || !positions.Contains(position))return;
            try{Track(BhapticsLibrary.PlayMotors((int)position,motors,milliseconds));}
            catch(Exception e){Fault(e);}
        }
        void Track(int request){if(request<0)Rejected++;else Accepted++;}
        public void Stop()
        {
            if(!initialized)return;
            try{BhapticsLibrary.StopAll();}catch(Exception e){Fault(e);}
        }
        void Fault(Exception e)
        {
            Ready=false; Status="bHaptics unavailable ("+e.GetType().Name+")";
            // Exception text/native logs can contain credentials; do not copy them to our logs.
        }
        public void Dispose()
        {
            Stop();
            if(initialized){try{BhapticsLibrary.Destroy();}catch{}}
            initialized=false;Ready=false;positions.Clear();ConnectedCount=0;
        }
    }
}
