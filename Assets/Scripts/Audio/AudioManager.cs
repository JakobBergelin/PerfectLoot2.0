using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays every sound: one-shots by SoundId (Play) or for a visual effect (PlayEffect, from VfxManager), loops that
/// follow something until stopped (StartEffectLoop / Stop), menu sounds, and a music track per scene that crossfades
/// into the next. Lives all session (GameBootstrap's Services).
///
/// Sounds share a pool of Voices audio sources. SoundDefinition limits each sound (copies at once, time between
/// starts); when every voice is busy, a sound takes the voice of a lower priority one, else it's skipped. The one
/// AudioListener sits where the camera looks at the ground, so on the shared couch co-op camera sounds are placed
/// around the players rather than the camera high above them. In-game sounds follow the time scale in pitch; menu sounds
/// and music don't. Volumes come from AudioOptions.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    public SoundLibrary Library;
    [Tooltip("Audio sources shared by all sounds (music has its own two)")]
    [Min(4)] public int Voices = 48;
    [Tooltip("Height of the ground plane the listener is placed on, where the camera looks")]
    public float ListenerGroundHeight = 0f;

    class Voice
    {
        public AudioSource Source;
        public SoundDefinition Sound;
        public int Handle;
        public float StartedAt;
        public float Volume;        // Before the channel volume
        public float Pitch;         // Before the time scale
        public Transform Follow;
        public bool Busy;
    }

    readonly List<Voice> _voices = new List<Voice>();
    readonly Dictionary<SoundId, SoundDefinition> _sounds = new Dictionary<SoundId, SoundDefinition>();
    readonly Dictionary<VfxType, SoundDefinition> _effectSounds = new Dictionary<VfxType, SoundDefinition>();
    readonly Dictionary<SoundDefinition, float> _lastStart = new Dictionary<SoundDefinition, float>();
    readonly Dictionary<SoundDefinition, int> _lastClip = new Dictionary<SoundDefinition, int>();
    int _nextHandle = 1;
    Transform _listener;

    // Music: two sources so one can fade out while the other fades in
    AudioSource[] _music;
    int _musicCurrent;
    float _musicVolume;     // The current track's own volume (SceneMusic.Volume)
    float _fade = 1f;       // 0 to 1 through a crossfade

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (Library != null)
        {
            foreach (var entry in Library.Sounds)
                if (entry.Sound != null) _sounds[entry.Id] = entry.Sound;
            foreach (var entry in Library.EffectSounds)
                if (entry.Sound != null) _effectSounds[entry.Effect] = entry.Sound;
        }

        for (int i = 0; i < Voices; i++)
        {
            var go = new GameObject($"Voice {i}");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            _voices.Add(new Voice { Source = source });
        }

        _music = new AudioSource[2];
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject($"Music {i}");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            _music[i] = source;
        }

        var listener = new GameObject("Listener");
        listener.transform.SetParent(transform, false);
        listener.AddComponent<AudioListener>();
        _listener = listener.transform;
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < 2; i++) MenuPanels.For(i).OpenChanged += OnMenuChanged;
        AudioOptions.Changed += ApplyMute;
        ApplyMute();
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        for (int i = 0; i < 2; i++) MenuPanels.For(i).OpenChanged -= OnMenuChanged;
        AudioOptions.Changed -= ApplyMute;
    }

    void Start() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnApplicationFocus(bool focused) => ApplyMute();

    void ApplyMute() => AudioListener.volume = AudioOptions.MuteInBackground && !Application.isFocused ? 0f : 1f;

    // ---------- Playing ----------

    /// <summary>Plays a sound once: where given (spatial sounds), or everywhere (menu sounds). Returns its handle, 0 when it didn't play.</summary>
    public int Play(SoundId id, Vector3? position = null) =>
        _sounds.TryGetValue(id, out var sound) ? Begin(sound, position ?? _listener.position, null, false) : 0;

    /// <summary>A menu sound (hover, click, ...): heard the same everywhere.</summary>
    public static void PlayUi(SoundId id)
    {
        if (Instance != null) Instance.Play(id);
    }

    /// <summary>The sound of a one-shot visual effect, where it plays.</summary>
    public void PlayEffect(VfxType effect, Vector3 position)
    {
        if (_effectSounds.TryGetValue(effect, out var sound)) Begin(sound, position, null, false);
    }

    /// <summary>The sound of an effect that follows something: loops (if its definition does) and follows target until Stop.</summary>
    public int StartEffectLoop(VfxType effect, Transform target) =>
        _effectSounds.TryGetValue(effect, out var sound) ? Begin(sound, target.position, target, sound.Loop) : 0;

    /// <summary>Stops a sound by its handle (a loop, usually); nothing when it already ended.</summary>
    public void Stop(int handle)
    {
        if (handle == 0) return;
        foreach (var voice in _voices)
            if (voice.Busy && voice.Handle == handle) Free(voice);
    }

    int Begin(SoundDefinition sound, Vector3 position, Transform follow, bool loop)
    {
        if (sound == null || !sound.HasClips) return 0;
        float now = Time.unscaledTime;
        if (_lastStart.TryGetValue(sound, out float last) && now - last < sound.MinInterval) return 0;
        if (sound.Spatial && !loop && Vector3.Distance(position, _listener.position) > sound.MaxDistance) return 0;

        int copies = 0;
        Voice free = null, weakest = null;
        foreach (var voice in _voices)
        {
            if (!voice.Busy) { free ??= voice; continue; }
            if (voice.Sound == sound) copies++;
            if (weakest == null || voice.Sound.Priority < weakest.Sound.Priority
                || (voice.Sound.Priority == weakest.Sound.Priority && voice.StartedAt < weakest.StartedAt))
                weakest = voice;
        }
        if (copies >= sound.MaxInstances) return 0;
        if (free == null)
        {
            if (weakest == null || weakest.Sound.Priority > sound.Priority) return 0;
            Free(weakest);
            free = weakest;
        }

        var source = free.Source;
        source.clip = PickClip(sound);
        source.loop = loop;
        source.spatialBlend = sound.Spatial ? 1f : 0f;
        source.minDistance = sound.MinDistance;
        source.maxDistance = Mathf.Max(sound.MinDistance + 0.1f, sound.MaxDistance);
        source.priority = 256 - sound.Priority * 25;
        source.transform.position = position;
        free.Sound = sound;
        free.Handle = _nextHandle++;
        free.StartedAt = now;
        free.Follow = follow;
        free.Busy = true;
        free.Volume = sound.Volume * (1f - Random.value * sound.VolumeVariation);
        free.Pitch = Mathf.Pow(2f, Random.Range(-sound.PitchVariation, sound.PitchVariation) / 12f);
        Apply(free);
        source.Play();
        _lastStart[sound] = now;
        return free.Handle;
    }

    // Random, but not the same clip twice in a row when there's a choice
    AudioClip PickClip(SoundDefinition sound)
    {
        var clips = new List<int>();
        for (int i = 0; i < sound.Clips.Length; i++)
            if (sound.Clips[i] != null) clips.Add(i);
        _lastClip.TryGetValue(sound, out int last);
        if (clips.Count > 1) clips.Remove(last);
        int pick = clips[Random.Range(0, clips.Count)];
        _lastClip[sound] = pick;
        return sound.Clips[pick];
    }

    void Free(Voice voice)
    {
        voice.Source.Stop();
        voice.Source.clip = null;
        voice.Busy = false;
        voice.Follow = null;
        voice.Sound = null;
    }

    // Channel volume, and in-game sounds slow down with the game
    void Apply(Voice voice)
    {
        voice.Source.volume = voice.Volume * AudioOptions.Of(voice.Sound.Channel);
        float time = voice.Sound.Channel == SoundChannel.Interface ? 1f : Mathf.Max(0.05f, Time.timeScale);
        voice.Source.pitch = voice.Pitch * time;
    }

    void Update()
    {
        foreach (var voice in _voices)
        {
            if (!voice.Busy) continue;
            if (!voice.Source.isPlaying) { Free(voice); continue; }
            if (voice.Follow != null) voice.Source.transform.position = voice.Follow.position;
            Apply(voice);
        }
        UpdateMusic();
    }

    // Where the camera looks at the ground, turned like the camera so left and right match the screen
    void LateUpdate()
    {
        var camera = Camera.main;
        if (camera == null) return;
        var view = camera.transform;
        var position = view.position;
        if (view.forward.y < -0.01f)
            position += view.forward * ((ListenerGroundHeight - position.y) / view.forward.y);
        _listener.SetPositionAndRotation(position, Quaternion.Euler(0f, view.eulerAngles.y, 0f));
    }

    void OnMenuChanged(object panel) => PlayUi(panel != null ? SoundId.UiOpen : SoundId.UiClose);

    // ---------- Music ----------

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || Library == null) return;
        foreach (var music in Library.Music)
            if (music.Scene == scene.name)
            {
                PlayMusic(music.Clip, music.Volume);
                return;
            }
    }

    /// <summary>Crossfades to a track (null fades to silence); the same track already playing carries on.</summary>
    public void PlayMusic(AudioClip clip, float volume = 0.8f)
    {
        var current = _music[_musicCurrent];
        if (clip != null && current.clip == clip && current.isPlaying)
        {
            _musicVolume = volume;
            return;
        }
        _musicCurrent = 1 - _musicCurrent;
        var next = _music[_musicCurrent];
        next.Stop();
        next.clip = clip;
        next.volume = 0f;
        if (clip != null) next.Play();
        _musicVolume = volume;
        _fade = Library != null && Library.MusicCrossfade > 0f ? 0f : 1f;
        UpdateMusic();
    }

    void UpdateMusic()
    {
        // A step of at most 0.1 s, so a long frame (a scene loading) doesn't skip the fade
        if (_fade < 1f && Library != null)
            _fade = Mathf.Min(1f, _fade + Mathf.Min(0.1f, Time.unscaledDeltaTime) / Mathf.Max(0.01f, Library.MusicCrossfade));
        var current = _music[_musicCurrent];
        var previous = _music[1 - _musicCurrent];
        float volume = AudioOptions.MusicVolume;
        current.volume = _musicVolume * volume * _fade;
        // The old track keeps the volume it had when it was current, fading out
        previous.volume = Mathf.Min(previous.volume, volume * (1f - _fade));
        if (_fade >= 1f && previous.isPlaying) previous.Stop();
    }

    // ---------- Testing ----------

    /// <summary>What plays now, for tests: each busy voice's sound, clip, volume and position, and the music.</summary>
    public string Describe()
    {
        var text = new StringBuilder();
        int busy = 0;
        foreach (var voice in _voices)
        {
            if (!voice.Busy) continue;
            busy++;
            text.Append($"[{voice.Sound.name} {voice.Source.clip?.name} vol {voice.Source.volume:0.00} pitch {voice.Source.pitch:0.00}{(voice.Source.loop ? " loop" : "")} @{voice.Source.transform.position}] ");
        }
        var music = _music[_musicCurrent];
        return $"voices {busy}/{_voices.Count}, listener {_listener.position}, music {(music.clip != null ? music.clip.name : "none")} vol {music.volume:0.00} fade {_fade:0.00} | {text}";
    }
}
