using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MarcosBodyshop.Fx
{
    /// <summary>
    /// The embedded shaders, particle prefabs and wheel models (built by <c>unity/build.ps1</c>). Only the native bundle
    /// loader works in this game. Something missing is logged once and its caller goes without that effect.
    /// </summary>
    internal static class FxBundle
    {
        private const string Resource = "MarcosBodyshop.Assets.fx.bodyshopfx";

        // Kept, as a bundle that is collected takes its assets with it.
        private static Il2CppAssetBundle _bundle;
        private static bool _tried;
        private static readonly Dictionary<string, Shader> _shaders = new Dictionary<string, Shader>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly HashSet<string> _missing = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>A new material with a shader of the bundle, or null. The caller destroys it.</summary>
        internal static Material Material(string shader)
        {
            Load();
            if (_shaders.TryGetValue(shader, out var s) && s != null) return new Material(s) { hideFlags = HideFlags.HideAndDontSave };
            if (_missing.Add(shader)) Core.Log.Error("[Fx] shader '" + shader + "' is not in the bundle - that effect is left out.");
            return null;
        }

        internal static GameObject Prefab(string name)
        {
            Load();
            if (_prefabs.TryGetValue(name, out var p) && p != null) return p;
            if (_missing.Add(name)) Core.Log.Error("[Fx] prefab '" + name + "' is not in the bundle - that effect is left out.");
            return null;
        }

        internal static void Load()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                byte[] bytes;
                using (Stream s = typeof(FxBundle).Assembly.GetManifestResourceStream(Resource))
                {
                    if (s == null) { Core.Log.Error("[Fx] the embedded bundle '" + Resource + "' is missing - purchases show no effects."); return; }
                    using (var ms = new MemoryStream()) { s.CopyTo(ms); bytes = ms.ToArray(); }
                }
                _bundle = Il2CppAssetBundleManager.LoadFromMemory(bytes);
                if (_bundle == null) { Core.Log.Error("[Fx] the effect bundle did not load - purchases show no effects."); return; }
                foreach (var s in _bundle.LoadAllAssets<Shader>())
                {
                    if (s == null) continue;
                    // UnloadUnusedAssets would otherwise take a shader no material uses at that moment.
                    s.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    _shaders[s.name] = s;
                    if (!s.isSupported) Core.Log.Warning("[Fx] shader " + s.name + " is not supported on this graphics card.");
                }
                foreach (var p in _bundle.LoadAllAssets<GameObject>())
                {
                    if (p == null) continue;
                    p.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    _prefabs[p.name] = p;
                }
                Core.Log.Msg("[Fx] bundle loaded: " + _shaders.Count + " shaders, " + _prefabs.Count + " prefabs.");
            }
            catch (Exception e) { Core.Log.Error("[Fx] loading the effect bundle failed - purchases show no effects: " + e); }
        }
    }

    /// <summary>One-shot and running particle effects from the bundle.</summary>
    internal static class Puffs
    {
        /// <summary>
        /// Plays a prefab at a point, its +Z along <paramref name="towards"/>. It removes itself after
        /// <paramref name="seconds"/>; null when the bundle has no such prefab.
        /// </summary>
        internal static GameObject Play(string prefab, Vector3 at, Vector3 towards, float seconds, Color? tint = null, float size = 1f, Transform follow = null)
        {
            var p = FxBundle.Prefab(prefab);
            if (p == null) return null;
            try
            {
                var rot = towards.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(towards) : Quaternion.identity;
                var go = UnityEngine.Object.Instantiate(p, at, rot);
                go.name = "bodyshop_fx_" + prefab;
                if (size != 1f) go.transform.localScale = Vector3.one * size;
                if (follow != null) go.transform.SetParent(follow, true);
                if (tint.HasValue) Tint(go, tint.Value);
                if (seconds > 0f) Remove(go, seconds);
                return go;
            }
            catch (Exception e) { Core.Log.Warning("[Fx] playing '" + prefab + "' failed: " + e.Message); return null; }
        }

        /// <summary>Destroys the effect and the tinted copies of its materials after a while.</summary>
        internal static void Remove(GameObject go, float seconds)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name == TintedName) UnityEngine.Object.Destroy(r.sharedMaterial, seconds);
            UnityEngine.Object.Destroy(go, seconds);
        }

        /// <summary>Stops the emission; what is in the air fades, then the object goes.</summary>
        internal static void Stop(GameObject go, float linger)
        {
            if (go == null) return;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop();
            Remove(go, linger);
        }

        private const string TintedName = "bodyshop_fx_tinted";

        internal static void Tint(GameObject go, Color colour)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                if (m == null) continue;
                if (m.name != TintedName) { m = new Material(m) { name = TintedName, hideFlags = HideFlags.HideAndDontSave }; r.sharedMaterial = m; }
                m.SetColor("_Tint", colour);
            }
        }
    }
}
