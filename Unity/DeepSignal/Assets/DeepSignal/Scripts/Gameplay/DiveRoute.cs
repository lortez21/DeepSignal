using UnityEngine;

namespace DeepSignal.Gameplay
{
    // A time-authored, C1-continuous virtual route. No hardware axes or limits are implied.
    public sealed class DiveRoute : MonoBehaviour
    {
        public const float Duration = 480;
        public static readonly float[] Times = { 0,45,120,150,180,195,220,240,255,280,305,330,390,435,465,480 };
        public static readonly Vector3[] Points = {
            new(0,0,0),new(0,-3,55),new(0,-4,170),new(14,-4,210),new(-14,-5,250),new(-22,-5,278),
            new(-26,-5,315),new(-19,-5,345),new(-20,-5,370),new(-10,-2,405),new(6,-6,445),
            new(8,-6,485),new(8,-6,580),new(4,-4,650),new(0,-3,690),new(0,-3,700) };
        private float[] cumulative;
        public float Length { get { EnsureDistances(); return cumulative[^1]; } }

        private static Vector3 Velocity(int i)
        {
            if (i == 0 || i == Points.Length - 1) return Vector3.zero;
            return (Points[i+1]-Points[i-1])/(Times[i+1]-Times[i-1]);
        }
        public static Vector3 Position(float time)
        {
            time = Mathf.Clamp(time,0,Duration);
            int i=0; while(i<Times.Length-2 && time>Times[i+1]) i++;
            float span=Times[i+1]-Times[i], t=(time-Times[i])/span, t2=t*t,t3=t2*t;
            Vector3 p=(2*t3-3*t2+1)*Points[i]+(t3-2*t2+t)*span*Velocity(i)
                +(-2*t3+3*t2)*Points[i+1]+(t3-t2)*span*Velocity(i+1);
            if(time>200 && time<235)
            {
                float envelope=Mathf.Pow(Mathf.Sin((time-200)/35*Mathf.PI),2);
                p.x+=1.3f*envelope*Mathf.Sin((time-200)*Mathf.PI/12);
            }
            // Gentle course corrections remain inside the existing corridor and fade before docking.
            float course=Window(time,30,455,15);
            p.x+=course*1.1f*Mathf.Sin((time-30)*Mathf.PI*2/42);
            p.y+=course*.25f*Mathf.Sin((time-30)*Mathf.PI*2/59);
            return p;
        }
        public static Vector3 Forward(float time) => (Position(Mathf.Min(Duration,time+.1f))-Position(Mathf.Max(0,time-.1f))).normalized;
        public static Quaternion Rotation(float time)
        {
            Vector3 forward=Forward(time); if(forward.sqrMagnitude<.1f) forward=Vector3.forward;
            float turn=Vector3.SignedAngle(Forward(Mathf.Max(.1f,time-.5f)),Forward(Mathf.Min(Duration-.1f,time+.5f)),Vector3.up);
            return Quaternion.LookRotation(forward,Vector3.up)*Quaternion.Euler(0,0,Mathf.Clamp(-turn*1.25f,-3.5f,3.5f));
        }
        public static float Window(float t,float from,float to,float fade)
        {return Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,from+fade,t))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(to,to-fade,t));}
        public static float CurrentStrength(float time)=>Mathf.Max(Window(time,90,120,7),Window(time,200,235,8),Window(time,350,390,10));
        public float Distance(float time)
        {
            EnsureDistances(); float at=Mathf.Clamp(time,0,Duration)*4; int i=Mathf.Min((int)at,cumulative.Length-2);
            return Mathf.Lerp(cumulative[i],cumulative[i+1],at-i);
        }
        private void EnsureDistances()
        {
            if(cumulative!=null)return;
            cumulative=new float[1921];
            for(int i=1;i<cumulative.Length;i++) cumulative[i]=cumulative[i-1]+Vector3.Distance(Position(i*.25f),Position((i-1)*.25f));
        }
        public static string Chapter(float time) => time<30?"ОТПРАВЛЕНИЕ":time<120?"ПЕРВЫЕ КОНТАКТЫ":time<195?"ОПОРЫ СТАНЦИИ":time<255?"ПОПЕРЕЧНОЕ ТЕЧЕНИЕ":time<330?"ОБЛОМКИ И АРКА":time<435?"ОПАСНЫЙ КОРИДОР":"ЗАЩИЩЁННЫЙ ДОК";
    }
}
