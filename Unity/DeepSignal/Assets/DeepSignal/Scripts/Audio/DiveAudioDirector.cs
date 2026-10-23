using System.Collections.Generic;
using DeepSignal.Gameplay;
using UnityEngine;

namespace DeepSignal.Audio
{
    // Scene-owned sources, bounded polyphony, no hardware dependencies or persistent audio objects.
    public sealed class DiveAudioDirector : MonoBehaviour
    {
        public static DiveAudioDirector Current { get; private set; }
        public DiveAudioBank bank;
        public DiveSession session;
        public DiveSceneGateway gateway;
        public bool IsMenu => !session;
        public bool Focused { get; private set; }=true;
        public int ActiveGameplayVoices { get { int n=0;foreach(var v in gameVoices)if(v.source.isPlaying)n++;return n; } }
        public int CountdownNumber { get; private set; }
        public readonly Dictionary<SoundCue,int> CueCounts=new();
        public float MusicLevel => music.source.volume;
        public float EngineLevel => engine==null?0:engine.source.volume;
        public AudioSource VoiceSource => spoken.source;
        public int SourceCount => all.Count;
        class Voice
        {
            public AudioSource source;
            public DiveAudioBank.Entry entry;
            public Transform follow;
            public float end,level;
            public bool busy;
        }
        readonly List<Voice> all=new();
        readonly List<Voice> gameVoices=new(),uiVoices=new();
        Voice music,ambience,engine,current,leftServo,rightServo,spoken;
        bool ready,transitioning,resuming;
        float simTime,nextWarning=12,nextCreak=24,nextManeuver=8,nextHover;
        float musicEnvelope;
        DiveState previousState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){Current=null;}
        void Awake()
        {
            if(Current && Current!=this){Debug.LogError("Duplicate Deep Signal audio director.");enabled=false;return;}
            Current=this;
            if(!bank){Debug.LogError("Deep Signal audio bank is missing.");enabled=false;return;}
            for(int i=0;i<16;i++)gameVoices.Add(NewVoice("Combat voice "+i));
            for(int i=0;i<4;i++)uiVoices.Add(NewVoice("UI voice "+i));
            spoken=NewVoice("Countdown voice");
            music=Loop(IsMenu?SoundCue.MenuMusic:SoundCue.CombatMusic);
            ambience=Loop(IsMenu?SoundCue.Ocean:SoundCue.Underwater);
            if(session)
            {
                engine=Loop(SoundCue.Engine);current=Loop(SoundCue.Current);
                leftServo=Loop(SoundCue.TurretServo);rightServo=Loop(SoundCue.TurretServo);
                leftServo.follow=session.leftGun.transform;rightServo.follow=session.rightGun.transform;
                session.StateTransition+=Transition;session.AttemptReset+=ResetAttempt;
                session.SimulationAdvanced+=Simulation;session.HullDamaged+=HullDamage;
                session.CountdownChanged+=Countdown;
                previousState=session.State;
            }
            ready=true;
        }
        Voice NewVoice(string label)
        {
            var go=new GameObject(label);go.transform.SetParent(transform,false);
            var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.dopplerLevel=0;
            source.minDistance=3;source.maxDistance=48;source.rolloffMode=AudioRolloffMode.Linear;
            var voice=new Voice{source=source};all.Add(voice);return voice;
        }
        Voice Loop(SoundCue cue)
        {var v=NewVoice(cue.ToString()+" loop");Configure(v,bank.Get(cue));v.source.loop=true;v.source.volume=0;return v;}
        void Configure(Voice v,DiveAudioBank.Entry entry)
        {
            v.entry=entry;v.source.clip=entry.clip;v.source.outputAudioMixerGroup=bank.Group(entry.bus);
            v.source.spatialBlend=entry.spatial?1:0;v.source.spread=entry.spatial?35:0;
            v.source.priority=entry.bus==SoundBus.Voice?32:entry.bus==SoundBus.Interface?64:128;
        }
        float UserGain(Voice v)=>v.entry.bus==SoundBus.Music?MainMenuPanel.Music:MainMenuPanel.Effects;
        float Fade=>gateway?1-gateway.FadeAlpha:1;
        void Count(SoundCue cue){CueCounts.TryGetValue(cue,out int value);CueCounts[cue]=value+1;}
        public void Play(SoundCue cue,Vector3 position=default,Transform follow=null)
        {
            if(!ready||!Focused||transitioning)return;
            var entry=bank.Get(cue);if(entry==null||!entry.clip)return;
            bool gameplay=entry.bus==SoundBus.Combat || entry.bus==SoundBus.Atmosphere;
            if(gameplay && (!session||!session.IsRunning))return;
            var pool=gameplay?gameVoices:uiVoices;
            Voice choice=null;
            foreach(var voice in pool)if(!voice.busy||Time.unscaledTime>=voice.end){choice=voice;break;}
            // Prefer dropping an excess effect over unbounded sources or cutting important UI/voice.
            if(choice==null)return;
            Configure(choice,entry);choice.follow=follow;choice.source.transform.position=follow?follow.position:position;
            choice.source.pitch=cue==SoundCue.Gunshot?Random.Range(.97f,1.03f):1;
            choice.source.volume=entry.gain*UserGain(choice)*Fade;
            choice.end=Time.unscaledTime+entry.clip.length/choice.source.pitch;choice.busy=true;
            choice.source.Play();Count(cue);
        }
        public void Hover()
        {if(Time.unscaledTime<nextHover)return;nextHover=Time.unscaledTime+.12f;Play(SoundCue.UIHover);}
        public void Click(bool back=false)=>Play(back?SoundCue.UIBack:SoundCue.UIClick);
        public void BeginTransition(){transitioning=true;StopGameVoices();spoken.source.Stop();}
        public void Countdown(int number)
        {
            CountdownNumber=number;
            if(number<1||number>3||!Focused||transitioning)return;
            var cue=number==3?SoundCue.VoiceThree:number==2?SoundCue.VoiceTwo:SoundCue.VoiceOne;
            Configure(spoken,bank.Get(cue));spoken.source.volume=spoken.entry.gain*UserGain(spoken)*Fade;
            spoken.source.Play();Count(cue);
        }
        void Transition(DiveState state)
        {
            var old=previousState;previousState=state;
            if(state!=DiveState.Playing)StopGameVoices();
            if(state!=DiveState.Countdown){spoken.source.Stop();CountdownNumber=0;}
            if(state==DiveState.Paused){Play(SoundCue.Pause);resuming=true;}
            if(state==DiveState.Countdown && old==DiveState.Paused)Play(SoundCue.Resume);
            if(state==DiveState.Playing){if(!resuming)Play(SoundCue.DiveStart);resuming=false;}
            if(state==DiveState.Victory||state==DiveState.Defeat)
            {
                StopList(uiVoices);Play(state==DiveState.Victory?SoundCue.Victory:SoundCue.Defeat);
            }
        }
        void ResetAttempt()
        {
            StopGameVoices();StopList(uiVoices);spoken.source.Stop();music.source.Stop();
            simTime=0;nextWarning=12;nextCreak=24;nextManeuver=8;CountdownNumber=0;resuming=false;
        }
        void HullDamage(int amount,Vector3 position)
        {Play(SoundCue.HullImpact,position);if(session.Hull<=35)nextWarning=Mathf.Min(nextWarning,simTime+.7f);}
        void Simulation(float dt)
        {
            if(!session.IsRunning)return;simTime+=dt;
            if(session.Hull<=35 && simTime>=nextWarning)
            {Play(session.Hull<=15?SoundCue.HullCritical:SoundCue.HullLow);nextWarning=simTime+(session.Hull<=15?7:12);}
            if(simTime>=nextCreak){Play(SoundCue.HullCreak,session.ship.position,session.ship);nextCreak=simTime+28;}
            float t=session.Elapsed;
            float turn=Quaternion.Angle(DiveRoute.Rotation(Mathf.Max(0,t-.5f)),DiveRoute.Rotation(t));
            if(turn>.7f && simTime>=nextManeuver){Play(SoundCue.Maneuver,session.ship.position,session.ship);nextManeuver=simTime+8;}
        }
        void Update()
        {
            if(!ready)return;
            TickAudio(Mathf.Min(Time.unscaledDeltaTime,.1f));
        }
        public void TickAudio(float dt)
        {
            bool running=session && session.IsRunning;
            float audible=Focused?Fade:0;
            float musicTarget=IsMenu?1:running?(session.Elapsed<45?.35f:1):session && session.State==DiveState.Countdown?.25f:0;
            if(spoken.source.isPlaying)musicTarget*=.3f;
            musicEnvelope=Mathf.MoveTowards(musicEnvelope,musicTarget,dt*.7f);
            UpdateLoop(music,musicEnvelope*audible,dt);
            UpdateLoop(ambience,(IsMenu?1:running?1:session.State==DiveState.Preparing?.4f:0)*audible,dt);
            if(session)
            {
                UpdateLoop(engine,(running?1:0)*audible,dt);
                float t=session.Elapsed;float flow=running&&t>200&&t<235?Mathf.Sin((t-200)/35*Mathf.PI):0;
                UpdateLoop(current,flow*audible,dt);
                UpdateLoop(leftServo,(running?session.leftGun.AimActivity:0)*audible,dt);
                UpdateLoop(rightServo,(running?session.rightGun.AimActivity:0)*audible,dt);
            }
            foreach(var v in gameVoices)UpdateVoice(v,audible);
            foreach(var v in uiVoices)UpdateVoice(v,audible);
            if(spoken.entry!=null)spoken.source.volume=spoken.entry.gain*UserGain(spoken)*audible;
        }
        void UpdateVoice(Voice v,float audible)
        {if(v.entry==null)return;if(v.follow)v.source.transform.position=v.follow.position;v.source.volume=v.entry.gain*UserGain(v)*audible;if(Time.unscaledTime>=v.end)v.busy=false;}
        void UpdateLoop(Voice v,float target,float dt)
        {
            if(v.follow)v.source.transform.position=v.follow.position;
            v.level=Mathf.MoveTowards(v.level,target,dt*2);v.source.volume=v.level*v.entry.gain*UserGain(v);
            if(v.level>.001f && Focused){if(!v.source.isPlaying){v.source.UnPause();if(!v.source.isPlaying)v.source.Play();}}
            else if(v.source.isPlaying)v.source.Pause();
        }
        static void StopList(List<Voice> voices){foreach(var v in voices){v.source.Stop();v.busy=false;v.follow=null;}}
        void StopGameVoices()=>StopList(gameVoices);
        void OnApplicationFocus(bool value)
        {
            Focused=value;
            if(!value)foreach(var v in all){v.source.Stop();v.busy=false;v.level=0;}
        }
        void OnApplicationPause(bool value)=>OnApplicationFocus(!value);
        void OnDestroy()
        {
            if(session){session.StateTransition-=Transition;session.AttemptReset-=ResetAttempt;session.SimulationAdvanced-=Simulation;session.HullDamaged-=HullDamage;session.CountdownChanged-=Countdown;}
            if(Current==this)Current=null;
        }
    }
}
