using System;
using System.Collections.Generic;
using Chassis.Api;
using Il2CppScheduleOne.Vehicles;
using UnityEngine;

namespace MarcosBodyshop.Fx
{
    /// <summary>
    /// The old paint as a skin over a car that already wears the new one, and the light on the fresh paint. The skin gives
    /// way from the front to the rear (<c>PaintWave.shader</c>). How a car looked before is noted when its menu opens and
    /// after every effect, because the preview shows the new paint before it is bought.
    /// </summary>
    internal static class Paintwork
    {
        private sealed class Look
        {
            internal IntPtr Renderer;
            internal int Index;
            internal Texture Map, MetalMap;
            internal Vector4 MapST;
            internal Color Colour;
            internal float Metallic, Smoothness;
            internal bool HasMetalMap;
        }

        private static readonly Dictionary<int, List<Look>> _notes = new Dictionary<int, List<Look>>();

        /// <summary>Notes how the car's paint looks now.</summary>
        internal static void Note(LandVehicle v)
        {
            if (v == null) return;
            try
            {
                var list = new List<Look>();
                foreach (var t in ChassisApi.PaintTargetsOf(v))
                {
                    var l = Read(t.Renderer, t.MaterialIndex);
                    if (l != null) list.Add(l);
                }
                _notes[v.GetInstanceID()] = list;
            }
            catch (Exception e) { Core.Log.Warning("[Fx] noting the paint of " + v.VehicleName + " failed - a repaint shows no wave: " + e.Message); }
        }

        internal static void Forget() => _notes.Clear();

        private static Look Read(Renderer r, int index)
        {
            if (r == null) return null;
            var mats = r.sharedMaterials;
            if (index < 0 || index >= mats.Length || mats[index] == null) return null;
            var m = mats[index];
            var l = new Look { Renderer = r.Pointer, Index = index, Colour = Color.white, MapST = new Vector4(1f, 1f, 0f, 0f), Smoothness = 0.5f };
            if (m.HasProperty("_BaseMap")) { l.Map = m.GetTexture("_BaseMap"); l.MapST = m.GetVector("_BaseMap_ST"); }
            if (m.HasProperty("_BaseColor")) l.Colour = m.GetColor("_BaseColor");
            if (m.HasProperty("_Metallic")) l.Metallic = m.GetFloat("_Metallic");
            if (m.HasProperty("_Smoothness")) l.Smoothness = m.GetFloat("_Smoothness");
            if (m.HasProperty("_MetallicGlossMap") && m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) { l.MetalMap = m.GetTexture("_MetallicGlossMap"); l.HasMetalMap = l.MetalMap != null; }
            return l;
        }

        /// <summary>The skins on one car while it is sprayed.</summary>
        internal sealed class Skin
        {
            private readonly List<GameObject> _made = new List<GameObject>();
            private readonly List<Material> _old = new List<Material>();
            private readonly List<(Renderer r, int index, Material m)> _slots = new List<(Renderer, int, Material)>();
            private readonly List<LODGroup> _forced = new List<LODGroup>();
            private Material _gloss, _none;

            /// <summary>The colour that goes on, once <see cref="ReadNew"/> ran.</summary>
            internal Color Colour = Color.white;
            /// <summary>Whether any slot has an old look to show.</summary>
            internal bool HasOld => _old.Count > 0;

            /// <summary>Lays the old look and a gloss layer on the body. False when nothing of the car can carry them.</summary>
            internal static Skin On(LandVehicle v, bool withOld)
            {
                var s = new Skin();
                try { s.Build(v, withOld); }
                catch (Exception e)
                {
                    Core.Log.Warning("[Fx] the paint skin for " + v.VehicleName + " failed - only spray is shown: " + e.Message);
                    s.Remove();
                    return s;
                }
                return s;
            }

            private void Build(LandVehicle v, bool withOld)
            {
                _gloss = FxBundle.Material("Bodyshop/Gloss");
                _none = withOld ? FxBundle.Material("Bodyshop/PaintWave") : null;
                if (_none != null) _none.SetFloat("_In", 0f);
                _notes.TryGetValue(v.GetInstanceID(), out var notes);

                var byRenderer = new Dictionary<IntPtr, List<PaintTarget>>();
                foreach (var t in ChassisApi.PaintTargetsOf(v))
                {
                    var r = t.Renderer;
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.isPartOfStaticBatch) continue;
                    if (!byRenderer.TryGetValue(r.Pointer, out var l)) byRenderer[r.Pointer] = l = new List<PaintTarget>();
                    l.Add(t);
                }
                var far = FarLods(v);
                foreach (var kv in byRenderer)
                {
                    var r = kv.Value[0].Renderer;
                    var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh == null || far.Contains(kv.Key)) continue;
                    int n = mesh.subMeshCount;
                    if (_none != null && notes != null)
                    {
                        var mats = new Material[n];
                        for (int i = 0; i < n; i++) mats[i] = _none;
                        bool any = false;
                        foreach (var t in kv.Value)
                        {
                            var was = notes.Find(x => x.Renderer == kv.Key && x.Index == t.MaterialIndex);
                            if (was == null || t.MaterialIndex >= n) continue;
                            var m = Old(was);
                            if (m == null) continue;
                            mats[t.MaterialIndex] = m;
                            _slots.Add((r, t.MaterialIndex, m));
                            any = true;
                        }
                        if (any) Layer(r, mesh, mats, "bodyshop_oldpaint");
                    }
                    if (_gloss != null)
                    {
                        var mats = new Material[n];
                        for (int i = 0; i < n; i++) mats[i] = _gloss;
                        Layer(r, mesh, mats, "bodyshop_gloss");
                    }
                }
            }

            /// <summary>Renderers a detail group shows only from afar; the group is held on its first level meanwhile.</summary>
            private HashSet<IntPtr> FarLods(LandVehicle v)
            {
                var far = new HashSet<IntPtr>();
                foreach (var g in v.GetComponentsInChildren<LODGroup>())
                {
                    if (g == null) continue;
                    var lods = g.GetLODs();
                    var near = new HashSet<IntPtr>();
                    for (int i = 0; i < lods.Length; i++)
                        foreach (var r in lods[i].renderers)
                        {
                            if (r == null) continue;
                            if (i == 0) near.Add(r.Pointer);
                            else if (!near.Contains(r.Pointer)) far.Add(r.Pointer);
                        }
                    g.ForceLOD(0);
                    _forced.Add(g);
                }
                return far;
            }

            private Material Old(Look l)
            {
                var m = FxBundle.Material("Bodyshop/PaintWave");
                if (m == null) return null;
                if (l.Map != null) m.SetTexture("_BaseMap", l.Map);
                m.SetVector("_BaseMap_ST", l.MapST);
                m.SetColor("_BaseColor", l.Colour);
                if (l.HasMetalMap) m.SetTexture("_MetallicGlossMap", l.MetalMap);
                m.SetFloat("_HasMetalMap", l.HasMetalMap ? 1f : 0f);
                m.SetFloat("_Metallic", l.Metallic);
                m.SetFloat("_Smoothness", l.Smoothness);
                _old.Add(m);
                return m;
            }

            private void Layer(Renderer on, Mesh mesh, Material[] mats, string name)
            {
                var go = new GameObject(name) { layer = on.gameObject.layer };
                go.transform.SetParent(on.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = true;
                _made.Add(go);
            }

            /// <summary>Reads the paint that is on the car now, for the drops and the mist. False when nothing changed.</summary>
            internal bool ReadNew()
            {
                bool changed = false;
                foreach (var (r, index, m) in _slots)
                {
                    var now = Read(r, index);
                    if (now == null) continue;
                    Color c = now.Colour;
                    c.a = 1f;
                    if (!changed) Colour = c;
                    m.SetColor("_NewColor", c);
                    Color was = m.GetColor("_BaseColor");
                    changed |= Mathf.Abs(was.r - c.r) + Mathf.Abs(was.g - c.g) + Mathf.Abs(was.b - c.b) > 0.01f
                        || Mathf.Abs(m.GetFloat("_Metallic") - now.Metallic) > 0.01f || Mathf.Abs(m.GetFloat("_Smoothness") - now.Smoothness) > 0.01f
                        || m.GetFloat("_HasMetalMap") > 0.5f != now.HasMetalMap;
                }
                return changed;
            }

            /// <summary>Where the edge of the wave is, in metres ahead of the car's middle.</summary>
            internal void Wave(Vector3 middle, Vector3 forward, float front)
            {
                foreach (var m in _old) { m.SetVector("_Origin", middle); m.SetVector("_Dir", forward); m.SetFloat("_Front", front); }
                if (_gloss == null) return;
                _gloss.SetVector("_Origin", middle);
                _gloss.SetVector("_Dir", forward);
                _gloss.SetFloat("_Front", front);
            }

            internal void Gloss(Color tint, float wet, float band, float bright, float all = 0f)
            {
                if (_gloss == null) return;
                _gloss.SetColor("_Tint", tint);
                _gloss.SetFloat("_Wet", wet);
                _gloss.SetFloat("_Band", band);
                _gloss.SetFloat("_Bright", bright);
                _gloss.SetFloat("_All", all);
            }

            internal void Remove()
            {
                foreach (var go in _made) if (go != null) UnityEngine.Object.Destroy(go);
                foreach (var m in _old) if (m != null) UnityEngine.Object.Destroy(m);
                foreach (var g in _forced) if (g != null) g.ForceLOD(-1);
                if (_gloss != null) UnityEngine.Object.Destroy(_gloss);
                if (_none != null) UnityEngine.Object.Destroy(_none);
                _made.Clear(); _old.Clear(); _slots.Clear(); _forced.Clear();
                _gloss = _none = null;
            }
        }
    }
}
