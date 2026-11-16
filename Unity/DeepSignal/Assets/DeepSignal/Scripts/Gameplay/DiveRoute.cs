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
            // Course corrections stay within the existing corridor and fade before docking.
            float arch=Window(time,296,320,8);
            float course=Window(time,30,455,15)*(1-arch);
            float narrow=Mathf.Max(Window(time,200,230,6),arch);
            // Smaller, more frequent course corrections: each full left/right cycle takes
            // 16 seconds, while the narrower station passage reduces their displacement.
            p.x+=course*Mathf.Lerp(1f,.65f,narrow)*Mathf.Sin((time-30)*Mathf.PI*2/16);
            // Small rolling depth changes add regular climbs/descents between the large
            // authored shelves; they fade with the course envelope and inside the passage.
            p.y+=course*.35f*Mathf.Lerp(1f,.2f,narrow)*Mathf.Sin((time-30)*Mathf.PI*2/18);
            // Rise over seabed shelves, then descend back into the channel. Each arc has
            // zero end velocity; the arch and final docking approach stay at authored height.
            p.y+=DepthArc(time,38,86,3.5f)+DepthArc(time,90,130,3.2f)
                +DepthArc(time,155,190,2.8f)+DepthArc(time,224,254,2.8f)
                +DepthArc(time,260,297,3.5f)+DepthArc(time,328,374,3.8f)
                +DepthArc(time,380,426,3.8f)+DepthArc(time,432,462,1.8f);
            return p;
        }
        public static Vector3 Forward(float time) => (Position(Mathf.Min(Duration,time+.1f))-Position(Mathf.Max(0,time-.1f))).normalized;
        public static Quaternion Rotation(float time)
        {
            Vector3 forward=Forward(time); if(forward.sqrMagnitude<.1f) forward=Vector3.forward;
            // The corridor centreline is unchanged. Small curvature banking supports the
            // explicit evade/dive/recover sequences instead of defining a slow rocking cycle.
            Vector3 before=Vector3.ProjectOnPlane(Forward(Mathf.Max(.1f,time-.5f)),Vector3.up);
            Vector3 after=Vector3.ProjectOnPlane(Forward(Mathf.Min(Duration-.1f,time+.5f)),Vector3.up);
            float turn=Vector3.SignedAngle(before,after,Vector3.up);
            float station=Window(time,200,230,6),arch=Window(time,296,320,8);
            float narrow=Mathf.Max(station,arch);
            float gain=Window(time,6,459,6)*(1-arch)*Mathf.Lerp(1f,.2f,station);
            Vector2 maneuver=PlannedManeuver(time,out _)*gain;
            float bank=Mathf.Clamp(-turn*.6f,-2f,2f)*Mathf.Lerp(1f,.25f,narrow)+maneuver.y;
            float routePitch=-Mathf.Asin(Mathf.Clamp(forward.y,-1,1))*Mathf.Rad2Deg;
            float yaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
            // These remain visual/game envelopes, not physical installation limits.
            return Quaternion.Euler(Mathf.Clamp(routePitch+maneuver.x,-14f,14f),yaw,
                Mathf.Clamp(bank,-Mathf.Lerp(16f,3.5f,narrow),Mathf.Lerp(16f,3.5f,narrow)));
        }
        // Forty distinct actions, usually 10-10.5 seconds apart in open water.
        // Each 5.85-second action keeps a hold between its faster entry, counter-steer and recovery.
        // The gentle introduction, narrow station passage and quiet arch remain deliberate.
        const float EntrySeconds=1.2f,FirstHoldSeconds=.8f,CounterSeconds=1.85f;
        const float CounterHoldSeconds=.7f,RecoverySeconds=1.3f;
        const float CounterStart=EntrySeconds+FirstHoldSeconds;
        const float CounterEnd=CounterStart+CounterSeconds;
        const float RecoveryStart=CounterEnd+CounterHoldSeconds;
        const float ManeuverDuration=RecoveryStart+RecoverySeconds;
        readonly struct Maneuver
        {
            public readonly float start,side,pitch,strength;
            public Maneuver(float start,float side,float pitch,float strength)
            {this.start=start;this.side=side;this.pitch=pitch;this.strength=strength;}
        }
        static readonly Maneuver[] Maneuvers={
            new(12,1,3,.45f),new(25,-1,6,.55f),new(39,1,3,.8f),new(49,-1,-6,.8f),
            new(59,1,6,.9f),new(69,-1,3,.9f),new(79,1,-6,.95f),new(89,-1,6,1),
            new(99,1,3,1),new(109,-1,-6,1),new(119,1,6,1),new(129,-1,3,1),
            new(139,1,-6,1),new(149,-1,6,1),new(159,1,3,1),new(169,-1,-6,1),
            new(179,1,6,1),new(189,-1,3,1),new(199,1,3,.8f),new(213,-1,6,.8f),
            new(227,1,-6,.85f),new(241,-1,3,1),new(251,1,6,1),new(261,-1,-6,1),
            new(271,1,3,1),new(281,-1,6,1),new(291,1,-6,1),new(320,-1,6,.9f),
            new(330.5f,1,-6,1),new(341,-1,3,1),new(351.5f,1,6,1),new(362,-1,-6,1),
            new(372.5f,1,3,1),new(383,-1,6,1),new(393.5f,1,-6,1),new(404,-1,3,1),
            new(414.5f,1,6,1),new(425,-1,-6,1),new(435.5f,1,3,1),new(446,-1,-6,.8f)
        };
        static Vector2 PlannedManeuver(float time,out string name)
        {
            name=null;
            foreach(var plan in Maneuvers)
            {
                float age=time-plan.start;
                if(age<0)break;
                if(age>=ManeuverDuration)continue;
                name=plan.pitch>4?"Нырок и выход":plan.pitch<-4?"Подъём и выравнивание":"Обход и перекладка";
                Vector2 first=new(plan.pitch,14f*plan.side),counter=new(-plan.pitch*(2f/3f),-12f*plan.side);
                Vector2 pose=age<EntrySeconds?Vector2.Lerp(Vector2.zero,first,Mathf.SmoothStep(0,1,age/EntrySeconds)):
                    age<CounterStart?first:
                    age<CounterEnd?Vector2.Lerp(first,counter,Mathf.SmoothStep(0,1,(age-CounterStart)/CounterSeconds)):
                    age<RecoveryStart?counter:
                    Vector2.Lerp(counter,Vector2.zero,Mathf.SmoothStep(0,1,(age-RecoveryStart)/RecoverySeconds));
                return pose*plan.strength;
            }
            return Vector2.zero;
        }
        public static string ManeuverName(float time){PlannedManeuver(time,out string name);return name;}
        static float DepthArc(float t,float from,float to,float height)
        {if(t<=from||t>=to)return 0;float s=Mathf.Sin((t-from)/(to-from)*Mathf.PI);return height*s*s;}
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
