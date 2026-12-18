using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Build
{
    static Material Save(string name, string shader)
    {
        var m = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(m, $"Assets/Resources/{name}.mat");
        return m;
    }

    static void ImportModels()
    {
        foreach (var file in System.IO.Directory.GetFiles("Assets/Resources/Models"))
        {
            var importer = AssetImporter.GetAtPath(file.Replace('\\', '/'));
            if (importer is ModelImporter model)
            {
                bool fox = file.EndsWith("Fox.fbx");
                model.animationType = fox ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
                model.importAnimation = fox;
                model.animationCompression = ModelImporterAnimationCompression.Off;
                model.importCameras = model.importLights = false;
            }
            else if (importer is TextureImporter texture)
            {
                if (file.Contains("_Normal")) texture.textureType = TextureImporterType.NormalMap;
                texture.anisoLevel = 8;
            }
            else continue;
            importer.SaveAndReimport();
        }
    }

    public static void Run()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            throw new System.Exception("Needs -buildTarget StandaloneWindows64");
        Save("Lit", "Universal Render Pipeline/Lit").SetFloat("_Smoothness", 0.15f);
        ImportModels();
        // One saved material with a normal map keeps that shader variant in the build.
        var bumpy = Save("Bumpy", "Universal Render Pipeline/Lit");
        bumpy.SetFloat("_Smoothness", 0.25f);
        bumpy.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Models/Wall_Normal.png"));
        bumpy.EnableKeyword("_NORMALMAP");
        var glow = Save("Glow", "Universal Render Pipeline/Lit");
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor", Color.white);
        glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        var sky = Save("Sky", "Crystals/NightSky");
        sky.SetColor("_Horizon", Palette.Night);
        var spark = Save("Spark", "Universal Render Pipeline/Particles/Unlit");
        spark.SetFloat("_Surface", 1);
        spark.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        spark.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        spark.SetFloat("_ZWrite", 0);
        spark.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        spark.renderQueue = (int)RenderQueue.Transparent;

        // A bright arcade look, bloom lowered so twelve crystals do not wash out the frame.
        var look = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(look, "Assets/Resources/LookB.asset");
        look.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var bloom = look.Add<Bloom>();
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.6f);
        look.Add<Vignette>().intensity.Override(0.22f);
        var grade = look.Add<ColorAdjustments>();
        grade.saturation.Override(12f);
        grade.contrast.Override(10f);
        grade.postExposure.Override(0.3f);
        foreach (var effect in look.components) AssetDatabase.AddObjectToAsset(effect, look);
        EditorUtility.SetDirty(look);       // or the profile is saved with an empty list
        AssetDatabase.SaveAssets();
        if (!System.IO.File.ReadAllText("Assets/Resources/LookB.asset").Contains("components:\n  - {")) throw new System.Exception("LookB was saved without effects");

        // Fog is on in the saved scene so its shader code is kept in the build; each version sets its own.
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        EditorSceneManager.SaveScene(scene, "Assets/Main.unity");
        AssetDatabase.SaveAssets();

        PlayerSettings.productName = "Crystals";
        PlayerSettings.companyName = "Abdulloh";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        var report = BuildPipeline.BuildPlayer(new[] { "Assets/Main.unity" }, "Build/Crystals.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log("PLAYER_BUILD " + report.summary.result + " errors " + report.summary.totalErrors);
    }
}
