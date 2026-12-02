using System;
using UnityEngine;

/// <summary>
/// The volume sliders (0 to 1) and background mute, saved per machine in PlayerPrefs like the key bindings. Changed
/// from the Options window's Audio tab; AudioManager applies them.
/// </summary>
public static class AudioOptions
{
    public enum Slider { Master, Music, Effects, Interface, Ambience }

    public static readonly string[] Names = { "Master", "Music", "Effects", "Interface", "Ambience" };
    const string Prefix = "Audio.";
    const string MuteKey = Prefix + "MuteInBackground";
    const float DefaultVolume = 0.8f;

    static readonly float[] _volumes = new float[Names.Length];
    static bool _loaded, _muteInBackground;

    /// <summary>Raised when a slider or the background mute changes.</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _loaded = false;
        Changed = null;
    }

    static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        for (int i = 0; i < Names.Length; i++) _volumes[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + Names[i], DefaultVolume));
        _muteInBackground = PlayerPrefs.GetInt(MuteKey, 1) != 0;
    }

    public static float Get(Slider slider)
    {
        Load();
        return _volumes[(int)slider];
    }

    public static void Set(Slider slider, float volume)
    {
        Load();
        volume = Mathf.Clamp01(volume);
        if (Mathf.Approximately(_volumes[(int)slider], volume)) return;
        _volumes[(int)slider] = volume;
        PlayerPrefs.SetFloat(Prefix + Names[(int)slider], volume);
        Changed?.Invoke();
    }

    /// <summary>Silent while the game window isn't focused.</summary>
    public static bool MuteInBackground
    {
        get { Load(); return _muteInBackground; }
        set
        {
            Load();
            if (_muteInBackground == value) return;
            _muteInBackground = value;
            PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
            Changed?.Invoke();
        }
    }

    /// <summary>A channel's volume with Master applied.</summary>
    public static float Of(SoundChannel channel) => Get(Slider.Master) * Get(channel switch
    {
        SoundChannel.Interface => Slider.Interface,
        SoundChannel.Ambience => Slider.Ambience,
        _ => Slider.Effects,
    });

    public static float MusicVolume => Get(Slider.Master) * Get(Slider.Music);

    public static void ResetAll()
    {
        for (int i = 0; i < Names.Length; i++) Set((Slider)i, DefaultVolume);
        MuteInBackground = true;
    }
}
