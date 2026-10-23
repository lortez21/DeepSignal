using System;
using UnityEngine;
using UnityEngine.Audio;

namespace DeepSignal.Audio
{
    public enum SoundCue
    {
        Engine=1, CountdownOriginal, MenuMusic, CombatMusic, Ocean, Underwater, Current,
        Maneuver, HullCreak, Gunshot, TurretServo, RammerApproach, RammerAttack, RammerHit,
        RammerDeath, HunterApproach, HunterAttack, HunterHit, HunterDeath, OrganicImpact,
        ArmorImpact, HullImpact, HullLow, HullCritical, UIHover, UIClick, UIBack, DiveStart,
        Pause, Resume, Victory, Defeat, VoiceThree, VoiceTwo, VoiceOne
    }
    public enum SoundBus { Music, Atmosphere, Combat, Interface, Voice }
    [CreateAssetMenu(menuName="Deep Signal/Audio bank")]
    public sealed class DiveAudioBank : ScriptableObject
    {
        [Serializable] public class Entry
        {
            public SoundCue cue;
            public AudioClip clip;
            public SoundBus bus;
            [Range(0,1)] public float gain=.5f;
            public bool spatial;
        }
        public Entry[] entries;
        public AudioMixer mixer;
        public AudioMixerGroup music,atmosphere,combat,ui,voice;
        public Entry Get(SoundCue cue) => Array.Find(entries,e=>e.cue==cue);
        public AudioMixerGroup Group(SoundBus bus) => bus switch
        { SoundBus.Music=>music, SoundBus.Atmosphere=>atmosphere, SoundBus.Combat=>combat, SoundBus.Voice=>voice, _=>ui };
    }
}
