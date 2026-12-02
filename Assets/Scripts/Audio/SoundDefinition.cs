using UnityEngine;

/// <summary>
/// One sound: a clip picked at random from Clips, with a little random volume and pitch so repeats don't sound the
/// same, in a channel with its own volume slider. AudioManager limits how many play at once (MaxInstances) and how often
/// (MinInterval); when every voice is busy, the lowest Priority makes room. Without clips it's silent.
/// </summary>
[CreateAssetMenu(fileName = "Sound", menuName = "Audio/Sound Definition")]
public class SoundDefinition : ScriptableObject
{
    [Tooltip("One is picked at random each time, never the same one twice in a row when there are more")]
    public AudioClip[] Clips = new AudioClip[0];
    public SoundChannel Channel = SoundChannel.Effects;

    [Header("Variation")]
    [Range(0f, 1f)] public float Volume = 1f;
    [Tooltip("Up to this much quieter at random (0.1 = up to 10% quieter)")]
    [Range(0f, 0.5f)] public float VolumeVariation = 0.1f;
    [Tooltip("Up to this much higher or lower at random, in semitones")]
    [Range(0f, 6f)] public float PitchVariation = 1f;

    [Header("Space")]
    [Tooltip("Heard from where it plays, quieter further from the listener (the camera's view of the ground). Off: heard the same everywhere (menus, music-like sounds).")]
    public bool Spatial = true;
    [Tooltip("Meters from the listener it's at full volume")]
    [Min(0f)] public float MinDistance = 10f;
    [Tooltip("Meters from the listener it's silent; further away it isn't played at all")]
    [Min(0.1f)] public float MaxDistance = 40f;

    [Header("Limits")]
    [Tooltip("Plays until it is stopped (AudioManager.Stop): a channel, a burning unit")]
    public bool Loop;
    [Tooltip("Copies that can play at once; another is skipped")]
    [Min(1)] public int MaxInstances = 4;
    [Tooltip("Seconds before it can start again; sooner is skipped")]
    [Min(0f)] public float MinInterval = 0.05f;
    [Tooltip("When every voice is busy, a sound with a higher priority takes the voice of the lowest, oldest one")]
    [Range(0, 10)] public int Priority = 5;

    public bool HasClips
    {
        get
        {
            foreach (var clip in Clips)
                if (clip != null) return true;
            return false;
        }
    }
}
