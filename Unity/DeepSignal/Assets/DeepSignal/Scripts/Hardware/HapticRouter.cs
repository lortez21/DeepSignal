using System;
using System.Collections.Generic;

namespace DeepSignal.Hardware
{
    // Game events use this boundary; only BhapticsOutput knows the vendor SDK.
    public enum HapticPosition { Vest, ForearmL, ForearmR, Head, HandL, HandR, FootL, FootR, GloveL, GloveR }
    public interface IHapticOutput
    {
        void Play(string eventId, float intensity, float angle);
        void Pulse(HapticPosition position, int[] motors, int milliseconds);
        void Stop();
    }
    public sealed class HapticRouter
    {
        readonly IHapticOutput output;
        public bool Armed { get; private set; }
        public bool Playing { get; private set; }
        public float Gain { get; set; } = .35f;
        // 0 means not identified; operator chooses DK2 (6) or DK3 (8).
        public int GloveMotors { get; set; }
        public int CueCount { get; private set; }
        public string LastCue { get; private set; } = "—";
        float engineAt, currentAt, leftAt, rightAt, hitAt;
        float clock;
        public HapticRouter(IHapticOutput output) { this.output = output; }
        public void Arm(bool value)
        {
            Armed = value;
            if (!value) output.Stop();
            leftAt=rightAt=hitAt=0;
        }
        public void SetPlaying(bool value)
        {
            Playing=value;
            if (!value) output.Stop();
        }
        public void Reset()
        {
            output.Stop(); Playing=false; clock=engineAt=currentAt=leftAt=rightAt=hitAt=0;
            CueCount=0; LastCue="—";
        }
        public void Advance(float dt, float elapsed)
        {
            if (!Playing || !float.IsFinite(dt) || dt<=0 || dt>.25f) return;
            clock+=dt;
            if (!Armed) return;
            if (clock>=engineAt)
            {
                engineAt=clock+4;
                Event("engine_pulse",.18f);
                Pulse(HapticPosition.FootL,3,18,180); Pulse(HapticPosition.FootR,3,18,180);
            }
            if (elapsed>=200 && elapsed<235 && clock>=currentAt)
            {
                currentAt=clock+6;
                Event("current_wave",.55f);
                Pulse(HapticPosition.FootL,3,24,250); Pulse(HapticPosition.FootR,3,14,250);
            }
        }
        public void Fire(bool left)
        {
            if (!Armed || !Playing || clock<(left?leftAt:rightAt)) return;
            if (left)leftAt=clock+.24f;else rightAt=clock+.24f;
            Event(left?"weapon_left":"weapon_right",.75f);
            Pulse(left?HapticPosition.HandL:HapticPosition.HandR,3,60,100);
            if (GloveMotors==6 || GloveMotors==8)
            {
                var motors=new int[GloveMotors];
                motors[1]=Scale(65); motors[5]=Scale(25); // Index fingertip and wrist, SDK layout.
                output.Pulse(left?HapticPosition.GloveL:HapticPosition.GloveR,motors,100);
            }
        }
        public void Impact(float angle)
        {
            if (!Armed || !Playing || clock<hitAt) return;
            hitAt=clock+.35f;
            Event("hull_impact",1,angle);
            Pulse(HapticPosition.Head,4,18,100);
            Pulse(HapticPosition.FootL,3,40,160); Pulse(HapticPosition.FootR,3,40,160);
        }
        void Event(string id,float strength,float angle=0)
        {
            float gain=float.IsFinite(Gain)?Math.Clamp(Gain,0,1):0;
            if (gain<=0)return;
            CueCount++; LastCue=id;
            output.Play(id,strength*gain,float.IsFinite(angle)?((angle%360)+360)%360:0);
        }
        int Scale(int value) => (int)Math.Round(value*(float.IsFinite(Gain)?Math.Clamp(Gain,0,1):0));
        void Pulse(HapticPosition position,int count,int strength,int duration)
        {
            int value=Scale(strength); if(value<=0)return;
            var motors=new int[count]; for(int i=0;i<count;i++)motors[i]=value;
            output.Pulse(position,motors,duration);
        }
    }
    // Useful for repeatable tests without any device, network or native library.
    public sealed class RecordingHapticOutput : IHapticOutput
    {
        public readonly List<string> Events=new();
        public readonly List<(HapticPosition position,int[] motors,int duration)> Pulses=new();
        public int Stops;
        public void Play(string id,float intensity,float angle){Events.Add(id);}
        public void Pulse(HapticPosition position,int[] motors,int milliseconds){Pulses.Add((position,(int[])motors.Clone(),milliseconds));}
        public void Stop(){Stops++;}
    }
}
