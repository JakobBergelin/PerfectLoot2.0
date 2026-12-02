using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What AudioManager plays: a SoundDefinition for each SoundId, sounds that go with visual effects (a one-shot effect
/// plays its sound once; an effect that follows something loops its sound until the effect is released), and a music
/// track for each scene.
/// </summary>
[CreateAssetMenu(fileName = "SoundLibrary", menuName = "Audio/Sound Library")]
public class SoundLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public SoundId Id;
        public SoundDefinition Sound;
    }

    [Serializable]
    public class EffectSound
    {
        public VfxType Effect;
        public SoundDefinition Sound;
    }

    [Serializable]
    public class SceneMusic
    {
        [Tooltip("The scene's name, as in Build Settings")]
        public string Scene;
        public AudioClip Clip;
        [Range(0f, 1f)] public float Volume = 0.8f;
    }

    public List<Entry> Sounds = new List<Entry>();
    [Tooltip("Played where the effect plays, on every machine that shows it")]
    public List<EffectSound> EffectSounds = new List<EffectSound>();
    [Tooltip("A scene without a track keeps the one already playing")]
    public List<SceneMusic> Music = new List<SceneMusic>();
    [Tooltip("Seconds one track fades into the next")]
    [Min(0f)] public float MusicCrossfade = 1.5f;
}
