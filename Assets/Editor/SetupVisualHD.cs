using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Upgrade HD: impor tekstur PBR prosedural (aniso 8, mipmap,
/// ASTC Android, normal map), buat material URP Lit di
/// Resources/HD/Mat_* (GPU Instancing), naikkan aset URP
/// (RenderScale 1.0, MSAA 4, shadow 2048 soft, cascade 2).
/// Batchmode: -executeMethod SetupVisualHD.Run
/// </summary>
public static class SetupVisualHD
{
    const string TexDir = "Assets/_Project/Materials/HD";
    const string MatDir = "Assets/Resources/HD";

    public static void Run()
    {
        AssetDatabase.Refresh();
        int tex = 0;
        foreach (string path in Directory.GetFiles(TexDir, "*.png"))
        {
            string p = path.Replace('\\', '/');
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) continue;
            bool normal = p.EndsWith("_N.png");
            imp.textureType = normal
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.sRGBTexture = !normal && !p.EndsWith("_MS.png");
            var android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.maxTextureSize = 1024;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            tex++;
        }
        Debug.Log("HD_TEX impor=" + tex + " aniso8 mipmap ASTC6x6");

        Directory.CreateDirectory(MatDir);
        // nama, tekstur, tiling, tint, transparan
        Make("Mat_Terrain", "HD_TerrainGurun", 80, 80, Color.white, false);
        Make("Mat_TerrainGround", "HD_TerrainGurun", 80, 80,
             new Color(1.22f, 1.06f, 0.86f), false);
        Make("Mat_Batu", "HD_BatuTebing", 12, 12,
             new Color(1.28f, 1.12f, 0.96f), false);
        Make("Mat_BatuGelap", "HD_BatuTebing", 10, 10,
             new Color(0.72f, 0.62f, 0.58f), false);
        Make("Mat_Aspal", "HD_Aspal", 1, 30, Color.white, false);
        Make("Mat_JalanTanah", "HD_JalanTanah", 1, 30, Color.white, false);
        Make("Mat_Stucco", "HD_Stucco", 2, 2, Color.white, false);
        Make("Mat_Adobe", "HD_Stucco", 2, 2,
             new Color(0.96f, 0.80f, 0.62f), false);
        Make("Mat_AdobeRosa", "HD_Stucco", 2, 2,
             new Color(0.98f, 0.72f, 0.66f), false);
        Make("Mat_Krem", "HD_Stucco", 2, 2,
             new Color(0.98f, 0.92f, 0.78f), false);
        Make("Mat_Bata", "HD_Stucco", 3, 3,
             new Color(0.78f, 0.42f, 0.34f), false);
        Make("Mat_Genteng", "HD_Genteng", 3, 3, Color.white, false);
        Make("Mat_Seng", "HD_Seng", 3, 3, Color.white, false);
        Make("Mat_Kayu", "HD_Kayu", 2, 2, Color.white, false);
        Make("Mat_KayuGelap", "HD_Kayu", 2, 2,
             new Color(0.55f, 0.44f, 0.36f), false);
        Make("Mat_Beton", "HD_Beton", 4, 4, Color.white, false);
        Make("Mat_Metal", "HD_Metal", 2, 2, Color.white, false);
        Make("Mat_MetalKarat", "HD_Metal", 2, 2,
             new Color(0.82f, 0.62f, 0.48f), false);
        Make("Mat_Kaca", "HD_Kaca", 1, 1, Color.white, false);
        Make("Mat_KacaHangat", "HD_Kaca", 1, 1,
             new Color(1.15f, 0.92f, 0.66f), false);
        Make("Mat_Air", "HD_Air", 26, 26,
             new Color(1f, 1f, 1f, 0.86f), true);
        Make("Mat_Rumput", "HD_RumputZaitun", 24, 24, Color.white, false);
        // Kontainer: seng bergelombang berwarna.
        Make("Mat_KontainerMerah", "HD_Seng", 4, 2,
             new Color(0.85f, 0.30f, 0.24f), false);
        Make("Mat_KontainerBiru", "HD_Seng", 4, 2,
             new Color(0.24f, 0.44f, 0.78f), false);
        Make("Mat_KontainerHijau", "HD_Seng", 4, 2,
             new Color(0.26f, 0.62f, 0.40f), false);
        Make("Mat_KontainerKuning", "HD_Seng", 4, 2,
             new Color(0.94f, 0.72f, 0.22f), false);
        // Busa pantai: transparan, tanpa normal/MS.
        MakeFoam();

        var urp = AssetDatabase.LoadAssetAtPath
            <UniversalRenderPipelineAsset>(
                "Assets/Settings/URP-Pipeline.asset");
        if (urp != null)
        {
            urp.renderScale = 1.0f;
            urp.msaaSampleCount = 4;
            urp.mainLightShadowmapResolution = 2048;
            urp.shadowDistance = 180f;
            urp.shadowCascadeCount = 2;
            // soft shadows: m_SoftShadowsSupported=1 di YAML aset (API read-only)
            EditorUtility.SetDirty(urp);
            Debug.Log("HD_URP renderScale=1.0 msaa=4 shadow=2048 " +
                      "dist=180 cascade=2");
        }
        AssetDatabase.SaveAssets();
        Debug.Log("HD_SETUP_DONE");
    }

    static Texture2D Tex(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>(
            TexDir + "/" + name + ".png");

    static void Make(string matName, string tex, float tx, float ty,
                     Color tint, bool transparent)
    {
        string path = MatDir + "/" + matName + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        var alb = Tex(tex);
        mat.SetTexture("_BaseMap", alb);
        mat.SetTextureScale("_BaseMap", new Vector2(tx, ty));
        var nrm = Tex(tex + "_N");
        if (nrm != null)
        {
            mat.SetTexture("_BumpMap", nrm);
            mat.SetTextureScale("_BumpMap", new Vector2(tx, ty));
            mat.EnableKeyword("_NORMALMAP");
        }
        var ms = Tex(tex + "_MS");
        if (ms != null)
        {
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.SetTextureScale("_MetallicGlossMap",
                                new Vector2(tx, ty));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic",
                tex.Contains("Metal") ? 0.45f :
                tex.Contains("Seng") ? 0.35f :
                tex.Contains("Kaca") ? 0.30f : 1f);
            if (tex == "HD_Air") mat.SetFloat("_BumpScale", 0.55f);
            mat.SetFloat("_Smoothness", 1f);
        }
        mat.SetColor("_BaseColor", tint);
        mat.enableInstancing = true;
        if (transparent)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
        }
        EditorUtility.SetDirty(mat);
        Debug.Log("HD_MAT " + matName + " <- " + tex +
                  " tile=" + tx + "x" + ty);
    }

    static void MakeFoam()
    {
        string path = MatDir + "/Mat_Busa.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        mat.SetTexture("_BaseMap", Tex("HD_Busa"));
        mat.SetTextureScale("_BaseMap", new Vector2(40, 40));
        mat.SetColor("_BaseColor", new Color(1, 1, 1, 0.75f));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Smoothness", 0.85f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3001;
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        Debug.Log("HD_MAT Mat_Busa transparan");
    }
}
