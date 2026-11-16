using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DeepSignal.Gameplay;
using UnityEngine;

namespace DeepSignal.Motion
{
    public enum PreviewState { Disabled, Armed, Running, Suspended, Fault }
    public readonly struct CueSample
    {
        public readonly float time;public readonly MotionCommand desired,limited;public readonly string cue;
        public CueSample(float time,MotionCommand desired,MotionCommand limited,string cue)
        {this.time=time;this.desired=desired;this.limited=limited;this.cue=cue;}
    }
    // Entirely in memory. This adapter deliberately has no socket, port or vendor sender.
    public sealed class RecordedMotionOutput : IMotionOutput
    {
        public bool IsRunning { get; private set; }
        public MotionCommand Current { get; private set; }
        public void Begin(){IsRunning=true;}
        public void Submit(MotionCommand command){if(!IsRunning)throw new InvalidOperationException("Preview sink disconnected");if(!command.IsFinite)throw new ArgumentException("Invalid preview sample");Current=command;}
        public void End(){IsRunning=false;}
    }
    public static class DiveCueMap
    {
        // Preview axes are Unity local rotations: +X nose down, +Z right side up.
        // They are NOT a calibrated hardware mapping or translation commands.
        public static Quaternion VesselRotation(float t,float impactAge,float impactSide)
        {
            // A single bounded hull response drives both the visible ship and motion source.
            // Continuous attack/recovery pulse; no instantaneous random jolt.
            float pulse=impactAge>=0 && impactAge<1.2f
                ? Mathf.Pow(Mathf.Sin(Mathf.PI*impactAge/1.2f),2):0;
            return DiveRoute.Rotation(t)*Quaternion.Euler(2f*pulse,0,Mathf.Clamp(impactSide,-1,1)*3.5f*pulse);
        }
        public static MotionCommand Evaluate(float t,float impactAge,float impactSide,out string cue)
        {
            var q=VesselRotation(t,impactAge,impactSide);
            // The chair follows the visible vessel attitude on both axes.
            float pitch=Mathf.DeltaAngle(0,q.eulerAngles.x);
            float roll=Mathf.DeltaAngle(0,q.eulerAngles.z);
            float speed0=Speed(Mathf.Max(0,t-.25f)),speed1=Speed(Mathf.Min(480,t+.25f));
            pitch-=(speed1-speed0)*1.5f;
            cue=t<12?"Разгон":t>465?"Торможение у базы":Mathf.Abs(roll)>.35f?"Манёвр":Mathf.Abs(pitch)>.3f?"Смена глубины":"Ровный ход";
            string maneuver=DiveRoute.ManeuverName(t);if(maneuver!=null)cue=maneuver;
            float current=DiveRoute.CurrentStrength(t);
            if(current>0)cue="Поперечное течение"; // already present in the vessel rotation
            if(impactAge>=0 && impactAge<1.2f)cue="Удар по корпусу";
            return new MotionCommand(pitch,roll);
        }
        static float Speed(float t){float a=Mathf.Max(0,t-.1f),b=Mathf.Min(480,t+.1f);return (DiveRoute.Position(b)-DiveRoute.Position(a)).magnitude/Mathf.Max(.001f,b-a);}
    }
    public sealed class DiveMotionPreview : MonoBehaviour
    {
        public DiveSession session;
        public PreviewState State { get; private set; }=PreviewState.Disabled;
        public string Reason { get; private set; }="Только просмотр. Физический вывод отсутствует.";
        public string Cue { get; private set; }="—";
        public MotionCommand Requested { get; private set; }
        public MotionCommand Current => limiter.Current;
        public IReadOnlyList<CueSample> Samples => samples;
        public bool EnabledByOperator { get; private set; }
        public bool HasPhysicalOutput => false;
        public int RejectedSamples { get; private set; }
        public double LastSampleRealtime { get; private set; }
        readonly RecordedMotionOutput output=new();
        readonly List<CueSample> samples=new(6000);
        PreviewLimiter limiter=new();
        float recordAccumulator,impactTime=-100,impactSide;
        void OnEnable(){if(!session)return;session.SimulationAdvanced+=Advance;session.StateTransition+=Transition;session.AttemptReset+=ResetPreview;session.HullDamaged+=Impact;}
        void OnDisable(){if(session){session.SimulationAdvanced-=Advance;session.StateTransition-=Transition;session.AttemptReset-=ResetPreview;session.HullDamaged-=Impact;}DisablePreview();}
        public bool EnablePreview()
        {
            if(!session || !session.Initialized || State==PreviewState.Fault)return false;
            EnabledByOperator=true;limiter=new PreviewLimiter();impactTime=-100;LastSampleRealtime=Time.realtimeSinceStartupAsDouble;
            Transition(session.State);return true;
        }
        public void DisablePreview(){EnabledByOperator=false;output.End();State=PreviewState.Disabled;Reason="Просмотр выключен. Данные никуда не передаются.";}
        public void AcknowledgeFault(){if(State!=PreviewState.Fault)return;DisablePreview();Reason="Ошибка сброшена. Требуется отдельное включение просмотра.";}
        void ResetPreview(){DisablePreview();samples.Clear();limiter=new PreviewLimiter();Requested=default;Cue="—";RejectedSamples=0;recordAccumulator=0;impactTime=-100;}
        void Impact(int damage,Vector3 worldPosition){impactTime=session.Elapsed;impactSide=Mathf.Sign(session.ship.InverseTransformPoint(worldPosition).x);}
        void Transition(DiveState state)
        {
            if(State==PreviewState.Fault)return;
            if(state==DiveState.Victory || state==DiveState.Defeat){DisablePreview();Reason="Попытка завершена; просмотр остановлен.";return;}
            if(!EnabledByOperator)return;
            if(state==DiveState.Playing && session.HasFocus)
            {output.Begin();State=PreviewState.Running;LastSampleRealtime=Time.realtimeSinceStartupAsDouble;Reason="Запись в памяти — без UDP и COM";}
            else
            {output.End();State=state==DiveState.Paused?PreviewState.Suspended:PreviewState.Armed;Reason=state==DiveState.Paused?"Пауза: образец удерживается только в просмотре":"Ожидание начала заплыва";}
        }
        void Advance(float dt)
        {
            if(!EnabledByOperator || State==PreviewState.Fault || !session.IsRunning)return;
            if(State!=PreviewState.Running)Transition(session.State);
            var sample=DiveCueMap.Evaluate(session.Elapsed,session.Elapsed-impactTime,impactSide,out string cue);Cue=cue;
            AcceptSample(sample,dt,Time.realtimeSinceStartupAsDouble);
        }
        public bool AcceptSample(MotionCommand requested,float dt,double now)
        {
            if(State!=PreviewState.Running)return false;
            if(!output.IsRunning){Fail("Потеря связи с локальным приёмником просмотра");return false;}
            if(now<LastSampleRealtime || (!session.ManualSimulation && now-LastSampleRealtime>.5))
            {Fail("Разрыв времени: просмотр требует повторного включения");return false;}
            if(!requested.IsFinite || !float.IsFinite(dt) || dt<=0 || dt>.25f || double.IsNaN(now) || double.IsInfinity(now))
            {RejectedSamples++;Fail("Некорректный либо устаревший образец");return false;}
            Requested=requested;
            if(!limiter.TryStep(requested,dt,out var limited)){RejectedSamples++;Fail("Ограничитель отклонил образец");return false;}
            try{output.Submit(limited);}catch(Exception e){Fail(e.Message);return false;}
            LastSampleRealtime=now;recordAccumulator+=dt;
            if(recordAccumulator>=.0999f){recordAccumulator=Mathf.Max(0,recordAccumulator-.1f);if(samples.Count==6000)samples.RemoveAt(0);samples.Add(new CueSample(session.Elapsed,requested,limited,Cue));}
            return true;
        }
        void LateUpdate(){if(session && !session.ManualSimulation)CheckFreshness(Time.realtimeSinceStartupAsDouble);}
        public void CheckFreshness(double now)
        {if(State==PreviewState.Running && (!session.HasFocus || now-LastSampleRealtime>.5 || now<LastSampleRealtime))Fail("Нет свежих игровых данных / потерян фокус");}
        public void SimulateSinkLoss(){output.End();if(State==PreviewState.Running)Fail("Имитирована потеря локального приёмника");}
        void Fail(string reason){output.End();EnabledByOperator=false;State=PreviewState.Fault;Reason=reason;}
        public void ExportCsv(string path)
        {
            var culture=CultureInfo.InvariantCulture;Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using var writer=new StreamWriter(path,false,System.Text.Encoding.UTF8);
            writer.WriteLine("# PREVIEW ONLY: Unity local degrees; NOT a calibrated FutuRift profile; no hardware output");
            writer.WriteLine("time_s,desired_pitch,desired_roll,limited_pitch,limited_roll,cue");
            foreach(var row in samples)writer.WriteLine(string.Join(",",row.time.ToString("F3",culture),row.desired.Pitch.ToString("F4",culture),row.desired.Roll.ToString("F4",culture),row.limited.Pitch.ToString("F4",culture),row.limited.Roll.ToString("F4",culture),row.cue));
        }
    }
}
