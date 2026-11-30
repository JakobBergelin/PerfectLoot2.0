using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds what transformation skills show and registers it on PlayerPrefabAuthoring (Scenes/Core/CoreEntities):
/// Bear Form's bear (CompanionModelBuilder.BuildForms) in FormModelsAuthoring, and Lightbringer's sword of light, the
/// Short Sword's mesh in glowing lightning materials, as an EquipmentVisual keyed "Lightbringer" (EquipmentVisualSystem).
/// Safe to run again.
/// </summary>
public static class TransformationVisualsBuilder
{
    const string RegistryPrefab = "Assets/Prefabs/PlayerPrefabAuthoring.prefab";
    const string SwordSource = "Assets/Data/Equipment/Parts/ShortSword__hand_R.prefab";
    const string SwordPart = "Assets/Data/Equipment/Parts/Lightbringer__hand_R.prefab";
    const string SwordVisual = "Assets/Data/Equipment/Visuals/Lightbringer.asset";
    const string MaterialsFolder = "Assets/Data/Equipment/Materials";
    const string GlowMask = "Assets/Data/Companions/Materials/CO_GlowMask.asset";
    const float SwordScale = 1.15f;     // A little bigger than the short sword, so it reads as conjured

    [MenuItem("Tools/Skills/Build Transformation Visuals")]
    public static void Build()
    {
        var bear = CompanionModelBuilder.BuildForms();
        var sword = BuildSword();
        Register(bear, sword);
        AssetDatabase.SaveAssets();
        Debug.Log("Transformation visuals built: Bear Form's bear and Lightbringer's sword.");
    }

    static EquipmentVisual BuildSword()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SwordSource);
        if (source == null) throw new FileNotFoundException(SwordSource);
        var mesh = source.GetComponent<MeshFilter>().sharedMesh;

        // Blade (the short sword's metal slot) white-hot lightning blue; hilt (leather) a softer glow
        var blade = Glow("EQ_LightbringerBlade", "#E6EEFF", "#7FA8FF", 1.8f, 0.3f);
        var hilt = Glow("EQ_LightbringerHilt", "#9DB6F0", "#4A7CFF", 0.8f, 0.3f);

        // The part's root gets the bone's identity transform (EquipmentVisualSystem), so the scale goes on a child
        var root = new GameObject(Path.GetFileNameWithoutExtension(SwordPart)) { layer = source.layer };
        var blades = new GameObject("Blade") { layer = source.layer };
        blades.transform.SetParent(root.transform, false);
        blades.transform.localScale = Vector3.one * SwordScale;
        blades.AddComponent<MeshFilter>().sharedMesh = mesh;
        blades.AddComponent<MeshRenderer>().sharedMaterials = new[] { blade, hilt };
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, SwordPart);
        Object.DestroyImmediate(root);

        var visual = AssetDatabase.LoadAssetAtPath<EquipmentVisual>(SwordVisual);
        if (visual == null)
        {
            visual = ScriptableObject.CreateInstance<EquipmentVisual>();
            AssetDatabase.CreateAsset(visual, SwordVisual);
        }
        visual.Item = null;
        visual.Key = EquipmentVisualSystem.LightbringerKey;
        visual.Parts.Clear();
        visual.Parts.Add(new EquipmentVisual.Part { Socket = "hand_R", Prefab = prefab });
        EditorUtility.SetDirty(visual);
        return visual;
    }

    // A copy of the player's metal material that glows all over (the emission mask is white); colours win on every build
    static Material Glow(string name, string color, string glow, float strength, float pulse)
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder("Assets/Data/Equipment", "Materials");
        string path = $"{MaterialsFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/ArtStyleTest/Materials/Comic/PL_Player_Metal.mat"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", Hex(color));
        material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GlowMask));
        material.SetColor("_EmissionColor", Hex(glow) * strength);
        material.SetFloat("_EmissionPulse", pulse);
        material.SetFloat("_PatternStrength", 0f);   // Glowing parts never get hatched
        EditorUtility.SetDirty(material);
        return material;
    }

    static void Register(GameObject bear, EquipmentVisual sword)
    {
        var root = PrefabUtility.LoadPrefabContents(RegistryPrefab);
        try
        {
            var forms = root.GetComponent<FormModelsAuthoring>();
            if (forms == null) forms = root.AddComponent<FormModelsAuthoring>();
            forms.Bear = bear;
            var visuals = root.GetComponent<EquipmentVisualsAuthoring>();
            if (visuals == null) throw new MissingComponentException($"{RegistryPrefab} has no EquipmentVisualsAuthoring");
            if (!visuals.Visuals.Contains(sword)) visuals.Visuals.Add(sword);
            PrefabUtility.SaveAsPrefabAsset(root, RegistryPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
}
