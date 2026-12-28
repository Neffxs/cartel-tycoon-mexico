using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Prompt12: impor tekstur CC0 ambientCG/Poly Haven 1K
/// (mipmap, aniso ringan 4, ASTC 6x6 Android, normal map),
/// buat material di Resources/Prompt12: terrain splat
/// 6 layer (shader kustom), air URP kustom, aspal abu
/// kusam, jalan tanah krem, plaster/stucco/terracotta,
/// foliage alpha-cutout. Batchmode:
/// -executeMethod SetupPrompt12.Run
/// </summary>
public static class SetupPrompt12
{
    const string TexRoot =
        "Assets/_Project/ExternalAssets/Prompt12_CC0";
    const string MatDir = "Assets/Resources/Prompt12";

    public static void Run()
    {
        AssetDatabase.Refresh();
        int tex = 0;
        foreach (string path in Directory.GetFiles(
                     TexRoot, "*.*", SearchOption.AllDirectories))
        {
            string p = path.Replace('\\', '/');
            if (!p.EndsWith(".jpg") && !p.EndsWith(".png"))
                continue;
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) continue;
            var existing = imp.GetPlatformTextureSettings("Android");
            if (existing.overridden &&
                existing.format == TextureImporterFormat.ASTC_6x6 &&
                imp.anisoLevel == 4 && imp.mipmapEnabled)
            { tex++; continue; }
            bool normal = p.Contains("_NormalGL_");
            bool roughness = p.Contains("_Roughness_");
            bool foliage = p.Contains("FoliageCombined");
            imp.textureType = normal
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.wrapMode = foliage
                ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.sRGBTexture = !normal && !roughness;
            imp.alphaIsTransparency = foliage;
            imp.maxTextureSize = 1024;
            var android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.maxTextureSize = 1024;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            tex++;
        }
        Debug.Log("P12_TEX impor=" + tex +
                  " aniso4 mipmap ASTC6x6 maks1024");

        Directory.CreateDirectory(MatDir);
        MakeTerrain();
        MakeWater();
        // Aspal abu kusam berdebu, roughness tinggi (smooth rendah).
        MakeLit("Mat_P12_Asphalt",
            "Textures/07_AsphaltDustyGrey/Asphalt_Color_1K.jpg",
            "Textures/07_AsphaltDustyGrey/Asphalt_NormalGL_1K.jpg",
            new Color(0.92f, 0.90f, 0.86f), 0.10f);
        // Jalan tanah/kerikil krem pemain.
        MakeLit("Mat_P12_DirtRoad",
            "Textures/03_BeachSand/BeachSand_Color_1K.jpg",
            "Textures/02_Dirt/Dirt_NormalGL_1K.jpg",
            new Color(1.02f, 0.90f, 0.70f), 0.06f);
        MakeLit("Mat_P12_PlasterWorn",
            "Textures/08_WornCrackedPlaster/WornCrackedPlaster_Color_1K.jpg",
            "Textures/08_WornCrackedPlaster/WornCrackedPlaster_NormalGL_1K.jpg",
            new Color(0.96f, 0.92f, 0.86f), 0.12f);
        MakeLit("Mat_P12_ClayPlaster",
            "Textures/09_ClayPlaster/ClayPlaster_Color_1K.jpg",
            "Textures/09_ClayPlaster/ClayPlaster_NormalGL_1K.jpg",
            new Color(0.98f, 0.90f, 0.82f), 0.12f);
        MakeLit("Mat_P12_Stucco",
            "Textures/10_WhiteStucco/WhiteStucco_Color_1K.jpg",
            "Textures/10_WhiteStucco/WhiteStucco_NormalGL_1K.jpg",
            new Color(0.97f, 0.94f, 0.88f), 0.14f);
        // Terracotta diturunkan saturasinya (tint kusam).
        MakeLit("Mat_P12_Terracotta",
            "Textures/11_TerracottaRoofTiles/TerracottaRoofTiles_Color_1K.jpg",
            "Textures/11_TerracottaRoofTiles/TerracottaRoofTiles_NormalGL_1K.jpg",
            new Color(0.82f, 0.72f, 0.66f), 0.16f);
        MakeLit("Mat_P12_BeachSand",
            "Textures/03_BeachSand/BeachSand_Color_1K.jpg",
            "Textures/03_BeachSand/BeachSand_NormalGL_1K.jpg",
            Color.white, 0.08f);
        MakeLit("Mat_P12_Dirt",
            "Textures/02_Dirt/Dirt_Color_1K.jpg",
            "Textures/02_Dirt/Dirt_NormalGL_1K.jpg",
            new Color(0.95f, 0.88f, 0.78f), 0.08f);
        MakeLit("Mat_P12_CliffRock",
            "Textures/06_CliffRock/CliffRock_Color_1K.jpg",
            "Textures/06_CliffRock/CliffRock_NormalGL_1K.jpg",
            new Color(0.94f, 0.86f, 0.78f), 0.10f);

        MakeFoliage("Mat_P12_FoliageIsland",
            "FoliageCombined/IslandLeaves_RGBA_1K.png",
            new Color(0.90f, 1.0f, 0.82f));
        MakeFoliage("Mat_P12_FoliageJacaranda",
            "FoliageCombined/JacarandaLeaves_RGBA_1K.png",
            new Color(0.88f, 0.98f, 0.80f));
        MakeFoliage("Mat_P12_FoliagePine",
            "FoliageCombined/PineTwig_RGBA_1K.png",
            new Color(0.72f, 0.88f, 0.70f));

        AssetDatabase.SaveAssets();
        Debug.Log("P12_SETUP_DONE");
    }

    static Texture2D Tex(string rel) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>(
            TexRoot + "/" + rel);

    static Material LoadOrCreate(string name, Shader shader)
    {
        string path = MatDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader) mat.shader = shader;
        mat.enableInstancing = true;
        return mat;
    }

    static void MakeTerrain()
    {
        var shader = Shader.Find("GameTycoon/Prompt12Terrain");
        if (shader == null)
        { Debug.LogError("P12 shader terrain tidak ketemu"); return; }
        var m = LoadOrCreate("Mat_P12_Terrain", shader);
        m.SetTexture("_GrassMap",
            Tex("Textures/01_Grass/Grass_Color_1K.jpg"));
        m.SetTexture("_GrassNormal",
            Tex("Textures/01_Grass/Grass_NormalGL_1K.jpg"));
        m.SetTexture("_DirtMap",
            Tex("Textures/02_Dirt/Dirt_Color_1K.jpg"));
        m.SetTexture("_DirtNormal",
            Tex("Textures/02_Dirt/Dirt_NormalGL_1K.jpg"));
        m.SetTexture("_BeachMap",
            Tex("Textures/03_BeachSand/BeachSand_Color_1K.jpg"));
        m.SetTexture("_BeachNormal",
            Tex("Textures/03_BeachSand/BeachSand_NormalGL_1K.jpg"));
        m.SetTexture("_DesertMap",
            Tex("Textures/04_DesertSand/DesertSand_Color_1K.jpg"));
        m.SetTexture("_DesertNormal",
            Tex("Textures/04_DesertSand/DesertSand_NormalGL_1K.jpg"));
        m.SetTexture("_GravelMap",
            Tex("Textures/05_Gravel/Gravel_Color_1K.jpg"));
        m.SetTexture("_GravelNormal",
            Tex("Textures/05_Gravel/Gravel_NormalGL_1K.jpg"));
        m.SetTexture("_CliffMap",
            Tex("Textures/06_CliffRock/CliffRock_Color_1K.jpg"));
        m.SetTexture("_CliffNormal",
            Tex("Textures/06_CliffRock/CliffRock_NormalGL_1K.jpg"));
        m.SetFloat("_Smoothness", 0.08f);
        m.SetFloat("_NormalScale", 0.75f);
        m.SetFloat("_Tile", 19f);
        EditorUtility.SetDirty(m);
    }

    static void MakeWater()
    {
        var shader = Shader.Find("GameTycoon/Prompt12Water");
        if (shader == null)
        { Debug.LogError("P12 shader air tidak ketemu"); return; }
        var m = LoadOrCreate("Mat_P12_Water", shader);
        m.SetTexture("_NormalMap",
            Tex("Textures/03_BeachSand/BeachSand_NormalGL_1K.jpg"));
        m.SetColor("_DeepColor",
            new Color(0.015f, 0.16f, 0.19f, 0.92f));
        m.SetColor("_ShallowColor",
            new Color(0.10f, 0.42f, 0.44f, 0.55f));
        m.SetFloat("_Smoothness", 0.88f);
        EditorUtility.SetDirty(m);
    }

    static void MakeLit(string name, string colorRel,
                        string normalRel, Color tint, float smooth)
    {
        var shader = Shader.Find(
            "Universal Render Pipeline/Lit");
        var m = LoadOrCreate(name, shader);
        m.SetTexture("_BaseMap", Tex(colorRel));
        m.SetTexture("_BumpMap", Tex(normalRel));
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_BumpScale", 0.8f);
        // Tile jalan pemain memakai Quad rotasi 90 derajat:
        // dua sisi agar permukaan tidak hilang dari atas.
        if (name == "Mat_P12_DirtRoad" ||
            name == "Mat_P12_Asphalt")
            m.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(m);
    }

    static void MakeFoliage(string name, string rel, Color tint)
    {
        var shader = Shader.Find(
            "Universal Render Pipeline/Lit");
        var m = LoadOrCreate(name, shader);
        m.SetTexture("_BaseMap", Tex(rel));
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", 0.08f);
        m.SetFloat("_Metallic", 0f);
        // Alpha-cutout dua sisi.
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.42f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
    }
}
