using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>A Play button on sound definitions: plays one of its clips (picked at random) in the editor.</summary>
[CustomEditor(typeof(SoundDefinition))]
public class SoundDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var sound = (SoundDefinition)target;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!sound.HasClips))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Play")) AudioPreview.Play(sound);
            if (GUILayout.Button("Stop")) AudioPreview.Stop();
        }
        if (!sound.HasClips) EditorGUILayout.HelpBox("No clips yet: the game plays nothing for this sound.", MessageType.Info);
    }
}

/// <summary>Plays clips in the editor through Unity's own preview player (internal AudioUtil, found by reflection).</summary>
static class AudioPreview
{
    static readonly Type Util = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");

    public static void Play(SoundDefinition sound)
    {
        var clips = Array.FindAll(sound.Clips, clip => clip != null);
        if (clips.Length == 0) return;
        Stop();
        var play = Util?.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        if (play == null)
        {
            Debug.LogWarning("AudioPreview: this Unity version has no AudioUtil.PlayPreviewClip.");
            return;
        }
        play.Invoke(null, new object[] { clips[UnityEngine.Random.Range(0, clips.Length)], 0, false });
    }

    public static void Stop() =>
        Util?.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null);
}

/// <summary>
/// Tools/Audio/Create missing sound definitions: a SoundDefinition in Assets/Audio/Sounds for each SoundId without one,
/// added to the SoundLibrary (made too when missing). Menu sounds start as Interface and not spatial; drops as Effects,
/// the rarer ones harder to drop for lack of voices.
/// </summary>
static class SoundAssetCreator
{
    public const string LibraryPath = "Assets/Audio/SoundLibrary.asset";
    const string SoundsFolder = "Assets/Audio/Sounds";

    [MenuItem("Tools/Audio/Create missing sound definitions")]
    public static void CreateMissing()
    {
        foreach (var folder in new[] { "Assets/Audio", "Assets/Audio/Clips", SoundsFolder, "Assets/Audio/Music" })
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));

        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<SoundLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        int made = 0;
        foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
        {
            if (id == SoundId.None) continue;
            var entry = library.Sounds.Find(e => e.Id == id);
            if (entry != null && entry.Sound != null) continue;

            string path = $"{SoundsFolder}/{id}.asset";
            var sound = AssetDatabase.LoadAssetAtPath<SoundDefinition>(path);
            if (sound == null)
            {
                sound = ScriptableObject.CreateInstance<SoundDefinition>();
                Setup(sound, id);
                AssetDatabase.CreateAsset(sound, path);
                made++;
            }
            if (entry == null) library.Sounds.Add(new SoundLibrary.Entry { Id = id, Sound = sound });
            else entry.Sound = sound;
        }
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        Debug.Log($"Audio: made {made} sound definitions; the library has {library.Sounds.Count} sounds.");
    }

    static void Setup(SoundDefinition sound, SoundId id)
    {
        string name = id.ToString();
        if (name.StartsWith("Ui"))
        {
            sound.Channel = SoundChannel.Interface;
            sound.Spatial = false;
            sound.PitchVariation = 0.5f;
            sound.MaxInstances = 2;
            sound.Priority = 8;
        }
        else if (name.StartsWith("Loot"))
        {
            sound.Channel = SoundChannel.Effects;
            sound.MaxInstances = 3;
            sound.Priority = id switch
            {
                SoundId.LootLegendary => 9,
                SoundId.LootUnique => 9,
                SoundId.LootRare => 7,
                _ => 5,
            };
        }
    }
}

/// <summary>
/// Import settings for Assets/Audio: music streams from disk; other sounds are Vorbis, decompressed when loaded so they
/// start at once. Only on a clip's first import, so a setting changed by hand stays.
/// </summary>
class AudioImportSettings : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Audio/") || !assetImporter.importSettingsMissing) return;
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        if (assetPath.StartsWith("Assets/Audio/Music/"))
        {
            settings.loadType = AudioClipLoadType.Streaming;
            settings.quality = 0.7f;
        }
        else
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.quality = 0.6f;
        }
        importer.defaultSampleSettings = settings;
    }
}
