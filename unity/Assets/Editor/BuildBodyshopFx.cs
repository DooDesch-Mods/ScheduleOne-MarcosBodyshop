using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the shaders, particle prefabs and wheel models of the bodyshop into one bundle, "bodyshopfx", which the mod
/// embeds. Particles are authored here because the game's build strips most ParticleSystem setters.
/// Output: unity/AssetBundlesOut/bodyshopfx, copied to Assets/fx/bodyshopfx.
/// </summary>
public static partial class BuildBodyshopFx
{
    private const string Gen = "Assets/Generated", BundleName = "bodyshopfx";

    public static void Go()
    {
        try
        {
            EnsurePipeline();
            AssetDatabase.DeleteAsset(Gen);
            AssetDatabase.CreateFolder("Assets", "Generated");

            var assets = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Shaders" }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            bool broken = false;
            foreach (string path in assets)
                foreach (var m in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(path)))
                {
                    Debug.Log("BS_SHADER " + m.severity + " " + path + ":" + m.line + " " + m.message);
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) broken = true;
                }
            if (broken) { Debug.LogError("BS_FAIL shader errors"); EditorApplication.Exit(2); return; }

            var mist = Mat("Mist", "Bodyshop/Mist", m => m.SetFloat("_Lift", 0.12f));
            var dust = Mat("Dust", "Bodyshop/Mist", m => m.SetFloat("_Lift", 0.02f));
            var spark = Mat("Spark", "Bodyshop/Hot", m => { m.SetFloat("_Shape", 0f); m.SetFloat("_Intensity", 5f); });
            var flash = Mat("Flash", "Bodyshop/Hot", m => { m.SetFloat("_Shape", 1f); m.SetFloat("_Intensity", 2.2f); });
            var flame = Mat("Flame", "Bodyshop/Hot", m => { m.SetFloat("_Shape", 2f); m.SetFloat("_Intensity", 3.2f); });

            // Out of a spray gun, for as long as it plays. The mod colours it.
            assets.Add(Prefab("SprayMist", root =>
            {
                Stream(Burst(root, mist, 0, 0.3f, 0.7f, 1.6f, 3.4f, 0.22f, 0.55f, A(Color.white, 0.40f), 0.02f, Cone(17f, 0.05f), 3.2f), 95f);
                Stream(Burst(Child(root), mist, 0, 0.9f, 1.9f, 0.3f, 1.0f, 0.6f, 1.2f, A(Color.white, 0.20f), -0.02f, Cone(45f, 0.12f), 2.4f), 26f);
            }));
            // An impact wrench on metal: streaks that fly and fall, a flash, a wisp of smoke.
            assets.Add(Prefab("WrenchSparks", root =>
            {
                Bounce(Streaks(Burst(root, spark, 26, 0.25f, 0.75f, 2.2f, 7.5f, 0.012f, 0.026f, new Color(1f, 0.72f, 0.3f), 1.1f, Cone(48f, 0.02f), 1f)));
                Streaks(Burst(Child(root), spark, 14, 0.12f, 0.3f, 4f, 10f, 0.012f, 0.022f, new Color(1f, 0.85f, 0.55f), 0.5f, Cone(70f, 0.02f), 1f));
                Still(Burst(Child(root), flash, 1, 0.07f, 0.11f, 0f, 0f, 0.4f, 0.6f, new Color(1f, 0.75f, 0.4f), 0f, Ball(0.001f), 1f));
                Burst(Child(root), dust, 3, 0.5f, 1.0f, 0.2f, 0.6f, 0.12f, 0.25f, A(new Color(0.6f, 0.6f, 0.62f), 0.2f), -0.06f, Cone(30f, 0.03f), 2.4f);
            }));
            // A tyre or the whole car coming down: dust that rolls out over the floor.
            assets.Add(Prefab("LandingDust", root =>
            {
                Burst(root, dust, 16, 0.6f, 1.3f, 1.0f, 2.8f, 0.3f, 0.6f, A(new Color(0.62f, 0.58f, 0.52f), 0.36f), -0.01f, Ring(0.2f), 2.4f);
                Burst(Child(root), dust, 7, 1.0f, 2.2f, 0.2f, 0.9f, 0.5f, 0.9f, A(new Color(0.62f, 0.58f, 0.52f), 0.17f), -0.02f, Ring(0.25f), 2.2f);
            }));
            // Nitro spat out of an exhaust.
            assets.Add(Prefab("FlameSpit", root =>
            {
                Burst(root, flame, 14, 0.10f, 0.26f, 2.4f, 5.6f, 0.12f, 0.26f, new Color(0.25f, 0.5f, 1f), 0f, Cone(9f, 0.025f), 1.6f);
                Streaks(Burst(Child(root), spark, 9, 0.2f, 0.5f, 3f, 7f, 0.01f, 0.02f, new Color(0.55f, 0.75f, 1f), 0.6f, Cone(22f, 0.02f), 1f));
                Burst(Child(root), dust, 4, 0.6f, 1.1f, 0.6f, 1.6f, 0.14f, 0.3f, A(new Color(0.5f, 0.52f, 0.56f), 0.22f), -0.04f, Cone(18f, 0.03f), 2.6f);
            }));
            // Cardboard, straps and dust when a load drops onto the roof.
            assets.Add(Prefab("LoadPuff", root =>
                Burst(root, dust, 14, 0.4f, 0.9f, 0.7f, 1.9f, 0.18f, 0.4f, A(new Color(0.72f, 0.66f, 0.56f), 0.34f), 0.02f, Ring(0.35f), 2.2f)));
            // Something lit up: a single soft flash with rays. The mod colours it.
            assets.Add(Prefab("Glint", root =>
                Still(Burst(root, flash, 1, 0.3f, 0.38f, 0f, 0f, 0.9f, 1.1f, Color.white, 0f, Ball(0.001f), 1f))));
            // Air out of a hydraulic valve.
            assets.Add(Prefab("AirHiss", root =>
                Burst(root, mist, 10, 0.25f, 0.55f, 1.2f, 3.0f, 0.08f, 0.18f, A(new Color(0.85f, 0.88f, 0.92f), 0.26f), 0f, Cone(16f, 0.02f), 3f)));

            assets.AddRange(Wheels());

            AssetDatabase.SaveAssets();
            const string outDir = "AssetBundlesOut";
            Directory.CreateDirectory(outDir);
            var build = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets.ToArray() };
            var manifest = BuildPipeline.BuildAssetBundles(outDir, new[] { build }, BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
            string bundle = Path.Combine(outDir, BundleName);
            bool ok = manifest != null && File.Exists(bundle);
            if (ok)
            {
                Directory.CreateDirectory("../Assets/fx");
                File.Copy(bundle, "../Assets/fx/" + BundleName, true);
            }
            Debug.Log("BS_" + (ok ? "OK" : "FAIL") + " assets=" + assets.Count + " bytes=" + (ok ? new FileInfo(bundle).Length : -1));
            EditorApplication.Exit(ok ? 0 : 3);
        }
        catch (System.Exception e)
        {
            Debug.LogError("BS_FAIL " + e);
            EditorApplication.Exit(4);
        }
    }

    // Without a pipeline asset URP strips every variant out of the bundle.
    private static void EnsurePipeline()
    {
        const string path = "Assets/Pipeline.asset";
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
        if (asset == null) throw new System.InvalidOperationException(path + " is missing");
        GraphicsSettings.defaultRenderPipeline = asset;
        QualitySettings.renderPipeline = asset;
        PlayerSettings.colorSpace = ColorSpace.Linear;
    }

    private static Color A(Color c, float a) { c.a = a; return c; }

    private static Material Mat(string name, string shader, System.Action<Material> setup)
    {
        var m = new Material(Shader.Find(shader));
        setup(m);
        AssetDatabase.CreateAsset(m, Gen + "/" + name + ".mat");
        return m;
    }

    private static string Prefab(string name, System.Action<GameObject> fill)
    {
        var go = new GameObject(name);
        fill(go);
        string path = Gen + "/" + name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return path;
    }

    private static GameObject Child(GameObject root)
    {
        var c = new GameObject("part" + root.transform.childCount);
        c.transform.SetParent(root.transform, false);
        return c;
    }

    private static System.Action<ParticleSystem.ShapeModule> Cone(float angle, float radius) => s =>
    {
        s.shapeType = ParticleSystemShapeType.Cone; s.angle = angle; s.radius = radius;
    };

    private static System.Action<ParticleSystem.ShapeModule> Ball(float radius) => s =>
    {
        s.shapeType = ParticleSystemShapeType.Sphere; s.radius = radius;
    };

    /// <summary>Outwards over the ground, from a ring that lies flat.</summary>
    private static System.Action<ParticleSystem.ShapeModule> Ring(float radius) => s =>
    {
        s.shapeType = ParticleSystemShapeType.Circle; s.radius = radius; s.rotation = new Vector3(90f, 0f, 0f);
    };

    private static ParticleSystem Streaks(ParticleSystem ps)
    {
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.028f;
        r.lengthScale = 1.5f;
        return ps;
    }

    /// <summary>Sparks jump once or twice on the floor.</summary>
    private static void Bounce(ParticleSystem ps)
    {
        var c = ps.collision;
        c.enabled = true;
        c.type = ParticleSystemCollisionType.World;
        c.mode = ParticleSystemCollisionMode.Collision3D;
        c.quality = ParticleSystemCollisionQuality.Medium;
        c.bounce = 0.45f;
        c.dampen = 0.35f;
        c.lifetimeLoss = 0.2f;
        c.collidesWith = 1; // Default
        c.maxCollisionShapes = 32;
    }

    private static void Still(ParticleSystem ps)
    {
        var s = ps.shape; s.enabled = false;
        var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.Local;
    }

    private static void Stream(ParticleSystem ps, float perSecond)
    {
        var e = ps.emission; e.rateOverTime = perSecond;
        var m = ps.main; m.loop = true; m.playOnAwake = true;
    }

    private static ParticleSystem Burst(GameObject go, Material mat, int count, float life0, float life1, float speed0, float speed1,
        float size0, float size1, Color colour, float gravity, System.Action<ParticleSystem.ShapeModule> shape, float grow)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed0, speed1);
        main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
        main.startColor = colour;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        var em = ps.emission;
        em.rateOverTime = 0;
        em.enabled = true;
        if (count > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        shape(ps.shape);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0, 1) });
        col.color = g;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1f / Mathf.Max(grow, 1f), 1, Mathf.Min(grow, 1f)));
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = grow > 1.5f;
        limit.limit = 0.3f;
        limit.dampen = 0.12f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.StableRandomXY, ParticleSystemVertexStream.AgePercent,
        });
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }
}
