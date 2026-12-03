using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Tools/Input/Build input icons: turns Kenney's Input Prompts sheets (Assets/Data/Images/InputIcons, CC0) into the text
/// sprite asset UI Toolkit labels draw inline (InputIcons.Glyph's &lt;sprite name=...&gt;). The Xbox and PlayStation sheets
/// are put side by side in one texture (a panel has one default sprite asset), sliced by their XMLs into one sprite per
/// icon, made into a sprite asset, and set on the game's PanelSettings through a PanelTextSettings. Run it again after
/// changing the sheets.
/// </summary>
public static class InputIconTools
{
    const string Folder = "Assets/Data/Images/InputIcons";
    static readonly string[] Sheets = { "xbox-series_sheet_double", "playstation-series_sheet_double" };
    const string TexturePath = Folder + "/InputIcons.png";
    const string SpriteAssetPath = Folder + "/InputIcons.asset";
    const string TextSettingsPath = "Assets/UI/PanelTextSettings.asset";
    const string PanelSettingsPath = "Assets/UI/PanelSettings.asset";
    // How much of an icon is above the baseline
    const float BaselineShare = 0.8f;
    // Icon size against the text (1: as tall as the font's capitals; button icons need more to be read)
    const float IconScale = 1.6f;

    [MenuItem("Tools/Input/Build input icons")]
    public static void Build()
    {
        var sprites = Combine();
        Slice(sprites);
        var spriteAsset = MakeSpriteAsset();

        var textSettings = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(TextSettingsPath);
        if (textSettings == null)
        {
            textSettings = ScriptableObject.CreateInstance<PanelTextSettings>();
            AssetDatabase.CreateAsset(textSettings, TextSettingsPath);
        }
        textSettings.defaultSpriteAsset = spriteAsset;
        EditorUtility.SetDirty(textSettings);

        var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
        panelSettings.textSettings = textSettings;
        EditorUtility.SetDirty(panelSettings);
        AssetDatabase.SaveAssets();
        Debug.Log($"InputIconTools: {sprites.Count} input icons in {SpriteAssetPath}, set on {PanelSettingsPath}.");
    }

    // The sheets side by side, from the bottom left; the sprites by Kenney's XMLs, whose y matches the loaded texture's
    // rows as it is (checked against the icons)
    static List<SpriteMetaData> Combine()
    {
        var textures = new List<Texture2D>();
        int width = 0, height = 0;
        foreach (var sheet in Sheets)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(Path.GetFullPath($"{Folder}/{sheet}.png")));
            textures.Add(texture);
            width += texture.width;
            height = Mathf.Max(height, texture.height);
        }

        var combined = new Texture2D(width, height, TextureFormat.RGBA32, false);
        combined.SetPixels32(new Color32[width * height]);
        var sprites = new List<SpriteMetaData>();
        int left = 0;
        for (int i = 0; i < Sheets.Length; i++)
        {
            var texture = textures[i];
            combined.SetPixels(left, 0, texture.width, texture.height, texture.GetPixels());
            var xml = new XmlDocument();
            xml.Load(Path.GetFullPath($"{Folder}/{Sheets[i]}.xml"));
            foreach (XmlElement node in xml.GetElementsByTagName("SubTexture"))
            {
                int x = int.Parse(node.GetAttribute("x")), y = int.Parse(node.GetAttribute("y"));
                int w = int.Parse(node.GetAttribute("width")), h = int.Parse(node.GetAttribute("height"));
                sprites.Add(new SpriteMetaData
                {
                    name = node.GetAttribute("name"),
                    rect = new Rect(left + x, y, w, h),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                });
            }
            left += texture.width;
            Object.DestroyImmediate(texture);
        }
        File.WriteAllBytes(Path.GetFullPath(TexturePath), combined.EncodeToPNG());
        Object.DestroyImmediate(combined);
        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);
        return sprites;
    }

    static void Slice(List<SpriteMetaData> sprites)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.filterMode = FilterMode.Bilinear;
#pragma warning disable CS0618 // The sprite editor data provider needs the 2D Sprite package, which the project doesn't have
        importer.spritesheet = sprites.ToArray();
#pragma warning restore CS0618
        importer.SaveAndReimport();
    }

    // With UI Toolkit's own menu (Create > UI Toolkit > Text > Sprite Asset), which makes it next to the texture
    static UnityEngine.TextCore.Text.SpriteAsset MakeSpriteAsset()
    {
        AssetDatabase.DeleteAsset(SpriteAssetPath);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        EditorApplication.ExecuteMenuItem("Assets/Create/UI Toolkit/Text/Sprite Asset");
        AssetDatabase.Refresh();
        var spriteAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.SpriteAsset>(SpriteAssetPath);
        // On the text line like a capital letter (the menu centers them on the baseline), with a little space after
        foreach (var glyph in spriteAsset.spriteGlyphTable)
        {
            var rect = glyph.glyphRect;
            glyph.metrics = new UnityEngine.TextCore.GlyphMetrics(rect.width, rect.height, 0f, rect.height * BaselineShare, rect.width * 1.1f);
            glyph.scale = IconScale;
        }
        EditorUtility.SetDirty(spriteAsset);
        return spriteAsset;
    }
}
