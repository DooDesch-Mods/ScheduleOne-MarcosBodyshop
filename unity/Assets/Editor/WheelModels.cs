using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The wheels of the ride heights, made from code: an off-road wheel, a donk on a giant rim and a monster truck wheel.
/// A model has radius 1 and width 1, the axle along X, the outer face towards +X, and no materials: the mod gives "Tyre",
/// "Rim" and "Rim dark" theirs.
/// </summary>
public static partial class BuildBodyshopFx
{
    private static IEnumerable<string> Wheels()
    {
        yield return Prefab("WheelOffroad", root =>
        {
            Part(root, "Tyre", b => { Tyre(b, 0.60f, 0.93f, 0.50f); Lugs(b, 22, 0.93f, 1f, 0.34f); });
            Part(root, "Rim", b => { Dish(b, 0.60f, 0.30f, 0.10f); Spokes(b, 6, 0.17f, 0.54f, 0.13f, 0.085f, 0.20f, 0.13f); Bolts(b, 16, 0.565f, 0.36f, 0.014f); Cap(b, 0.17f, 0.22f); });
            Part(root, "Rim dark", b => Disc(b, 0.42f, -0.12f));
        });
        yield return Prefab("WheelDonk", root =>
        {
            Part(root, "Tyre", b => Tyre(b, 0.845f, 1f, 0.47f));
            Part(root, "Rim", b => { Dish(b, 0.845f, 0.40f, 0.035f); Spokes(b, 10, 0.15f, 0.82f, 0.075f, 0.10f, 0.30f, 0.27f); Cap(b, 0.16f, 0.36f); });
            Part(root, "Rim dark", b => Disc(b, 0.46f, -0.12f));
        });
        yield return Prefab("WheelMonster", root =>
        {
            Part(root, "Tyre", b => { Tyre(b, 0.50f, 0.90f, 0.50f); Lugs(b, 16, 0.90f, 1f, 0.42f); });
            Part(root, "Rim", b => { Dish(b, 0.50f, 0.34f, 0.07f); Spokes(b, 8, 0.15f, 0.46f, 0.10f, 0.065f, 0.12f, 0.06f); Bolts(b, 20, 0.465f, 0.40f, 0.012f); Cap(b, 0.15f, 0.16f); });
            Part(root, "Rim dark", b => Disc(b, 0.45f, -0.18f));
        });
        // The pieces under a lifted body. Tube and coil run along X from 0 to 1 and are stretched between two points;
        // the differential is in metres.
        yield return Prefab("LiftKit", root =>
        {
            Part(root, "Tube", b => Lathe(b, 20, new Vector2(0f, 0.0001f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.0001f)));
            Part(root, "Diff", b => Lathe(b, 28, new Vector2(-0.17f, 0.06f), new Vector2(-0.13f, 0.075f), new Vector2(-0.10f, 0.13f), new Vector2(-0.04f, 0.165f),
                new Vector2(0.04f, 0.165f), new Vector2(0.10f, 0.13f), new Vector2(0.13f, 0.075f), new Vector2(0.17f, 0.06f)));
            Part(root, "Coil", b => Coil(b, 6.5f, 0.035f, 0.17f));
        });
    }

    /// <summary>A spring around the X axis: turns, half the wire's thickness along the axis, and across it.</summary>
    private static void Coil(Build b, float turns, float along, float across)
    {
        const int perTurn = 20, ring = 8;
        int steps = Mathf.RoundToInt(turns * perTurn), first = b.V.Count;
        for (int i = 0; i <= steps; i++)
        {
            float a = i * Mathf.PI * 2f / perTurn, x = Mathf.Lerp(along, 1f - along, i / (float)steps);
            Vector3 centre = At(x, 1f - across, a), o = At(0f, 1f, a);
            for (int s = 0; s <= ring; s++)
            {
                float w = s * Mathf.PI * 2f / ring;
                b.Add(centre + o * (Mathf.Cos(w) * across) + Vector3.right * (Mathf.Sin(w) * along), o * Mathf.Cos(w) + Vector3.right * Mathf.Sin(w));
            }
        }
        for (int i = 0; i < steps; i++)
            for (int s = 0; s < ring; s++)
            {
                int k = first + i * (ring + 1) + s;
                b.Tri(k, k + 1, k + ring + 2);
                b.Tri(k, k + ring + 2, k + ring + 1);
            }
    }

    private sealed class Build
    {
        internal readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        internal readonly List<int> T = new List<int>();

        internal void Tri(int a, int b, int c)
        {
            // Every face looks the way its normals do.
            if (Vector3.Dot(Vector3.Cross(V[b] - V[a], V[c] - V[a]), N[a] + N[b] + N[c]) < 0f) (b, c) = (c, b);
            T.Add(a); T.Add(b); T.Add(c);
        }

        internal int Add(Vector3 v, Vector3 n) { V.Add(v); N.Add(n.normalized); return V.Count - 1; }

        /// <summary>A flat four-cornered face, seen from <paramref name="from"/>'s opposite side.</summary>
        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, (a + b + c + d) * 0.25f - inside) < 0f) n = -n;
            int i = Add(a, n), j = Add(b, n), k = Add(c, n), l = Add(d, n);
            Tri(i, j, k); Tri(i, k, l);
        }

        /// <summary>A solid with eight corners: the four of one end, then the four of the other, in the same order.</summary>
        internal void Box(Vector3[] p)
        {
            Vector3 mid = Vector3.zero;
            foreach (var x in p) mid += x / 8f;
            Quad(p[0], p[1], p[2], p[3], mid);
            Quad(p[4], p[5], p[6], p[7], mid);
            for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Quad(p[i], p[j], p[4 + j], p[4 + i], mid); }
        }
    }

    private static void Part(GameObject root, string name, System.Action<Build> fill)
    {
        var b = new Build();
        fill(b);
        var mesh = new Mesh { name = root.name + " " + name };
        mesh.indexFormat = b.V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(b.V);
        mesh.SetNormals(b.N);
        mesh.SetUVs(0, b.V.ConvertAll(v => new Vector2(Mathf.Atan2(v.z, v.y) * 0.955f, v.x)));
        mesh.SetTriangles(b.T, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, Gen + "/" + mesh.name.Replace(' ', '_') + ".asset");
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>();
        Debug.Log("BS_WHEEL " + mesh.name + " " + b.V.Count + " vertices, " + b.T.Count / 3 + " triangles");
    }

    private static Vector3 At(float x, float r, float angle) => new Vector3(x, Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);

    /// <summary>
    /// Turns a profile of (x, radius) points around the axle. The solid lies to the right of the way the points run, seen
    /// with x to the right and the radius up; corners sharper than 35 degrees stay hard.
    /// </summary>
    private static void Lathe(Build b, int around, params Vector2[] p)
    {
        int n = p.Length - 1;
        var normal = new Vector2[n];
        for (int i = 0; i < n; i++) { Vector2 d = (p[i + 1] - p[i]).normalized; normal[i] = new Vector2(-d.y, d.x); }
        for (int i = 0; i < n; i++)
        {
            Vector2 n0 = normal[i], n1 = normal[i];
            if (i > 0 && Vector2.Angle(normal[i - 1], normal[i]) < 35f) n0 = (normal[i - 1] + normal[i]).normalized;
            if (i < n - 1 && Vector2.Angle(normal[i + 1], normal[i]) < 35f) n1 = (normal[i + 1] + normal[i]).normalized;
            int first = b.V.Count;
            for (int s = 0; s <= around; s++)
            {
                float a = s * Mathf.PI * 2f / around;
                b.Add(At(p[i].x, p[i].y, a), At(n0.x, n0.y, a));
                b.Add(At(p[i + 1].x, p[i + 1].y, a), At(n1.x, n1.y, a));
            }
            for (int s = 0; s < around; s++)
            {
                int k = first + s * 2;
                b.Tri(k, k + 1, k + 3);
                b.Tri(k, k + 3, k + 2);
            }
        }
    }

    /// <summary>The rubber: from the bead over the bulging side wall and the tread to the other bead.</summary>
    private static void Tyre(Build b, float bead, float top, float half)
    {
        float wall = top - bead;
        Lathe(b, 64,
            new Vector2(-half * 0.80f, bead), new Vector2(-half * 0.90f, bead + wall * 0.12f), new Vector2(-half, bead + wall * 0.45f), new Vector2(-half * 0.97f, bead + wall * 0.72f),
            new Vector2(-half * 0.88f, bead + wall * 0.92f), new Vector2(-half * 0.74f, top * 0.998f), new Vector2(0f, top),
            new Vector2(half * 0.74f, top * 0.998f), new Vector2(half * 0.88f, bead + wall * 0.92f), new Vector2(half * 0.97f, bead + wall * 0.72f), new Vector2(half, bead + wall * 0.45f),
            new Vector2(half * 0.90f, bead + wall * 0.12f), new Vector2(half * 0.80f, bead));
    }

    /// <summary>Tread blocks in a V: two rows of slanted bars that reach over the shoulders.</summary>
    private static void Lugs(Build b, int count, float ground, float top, float slant)
    {
        float step = Mathf.PI * 2f / count, thick = step * 0.30f;
        for (int i = 0; i < count; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                float a = (i + (side > 0 ? 0.5f : 0f)) * step;
                Lug(b, side, a, a + slant * step, thick, 0.03f, 0.36f, ground - 0.02f, top, top);
                Lug(b, side, a + slant * step, a + slant * 1.25f * step, thick, 0.36f, 0.505f, ground - 0.09f, top, top - 0.10f);
            }
    }

    private static void Lug(Build b, int side, float a0, float a1, float thick, float x0, float x1, float low, float top0, float top1)
    {
        const float bevel = 0.82f;
        b.Box(new[]
        {
            At(side * x0, low, a0 - thick), At(side * x0, low, a0 + thick), At(side * x0, top0, a0 + thick * bevel), At(side * x0, top0, a0 - thick * bevel),
            At(side * x1, low - (top0 - top1) * 0.6f, a1 - thick), At(side * x1, low - (top0 - top1) * 0.6f, a1 + thick), At(side * x1, top1, a1 + thick * bevel), At(side * x1, top1, a1 - thick * bevel),
        });
    }

    /// <summary>The barrel of the rim with its lip on both sides.</summary>
    private static void Dish(Build b, float r, float half, float lip)
    {
        half = Mathf.Max(half, 0.38f);
        float wall = r * 0.05f;
        Lathe(b, 64,
            new Vector2(-half, r - wall - lip), new Vector2(-half, r + 0.012f), new Vector2(-half + 0.03f, r + 0.012f), new Vector2(-half + 0.05f, r - wall * 0.3f),
            new Vector2(half - 0.05f, r - wall * 0.3f), new Vector2(half - 0.03f, r + 0.018f), new Vector2(half + 0.012f, r + 0.018f), new Vector2(half + 0.024f, r + 0.004f),
            new Vector2(half + 0.012f, r - lip), new Vector2(half - 0.03f, r - lip - wall * 0.5f), new Vector2(half - 0.08f, r - wall - lip * 0.4f),
            new Vector2(-half, r - wall - lip * 0.4f));
    }

    /// <summary>Spokes from the hub to the barrel: wider at the hub, with a raised ridge along the middle.</summary>
    private static void Spokes(Build b, int count, float r0, float r1, float wide0, float wide1, float xHub, float xRim)
    {
        const float thick = 0.09f, ridge = 0.03f;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            Vector3 o = At(0f, 1f, a), t = At(0f, 1f, a + Mathf.PI * 0.5f), x = Vector3.right;
            Vector3 P(float r, float s, float d) => o * r + t * s + x * d;
            for (int side = -1; side <= 1; side += 2)
                b.Box(new[]
                {
                    P(r0, 0f, xHub - thick), P(r0, side * wide0, xHub - thick), P(r0, side * wide0 * 0.8f, xHub), P(r0, 0f, xHub + ridge),
                    P(r1, 0f, xRim - thick), P(r1, side * wide1, xRim - thick), P(r1, side * wide1 * 0.8f, xRim), P(r1, 0f, xRim + ridge),
                });
        }
    }

    private static void Bolts(Build b, int count, float r, float x, float size)
    {
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            Vector3 o = At(0f, 1f, a), t = At(0f, 1f, a + Mathf.PI * 0.5f);
            Vector3 P(float u, float v, float d) => o * (r + u) + t * v + Vector3.right * d;
            b.Box(new[]
            {
                P(-size, -size, x), P(size, -size, x), P(size, size, x), P(-size, size, x),
                P(-size, -size, x + 0.03f), P(size, -size, x + 0.03f), P(size, size, x + 0.03f), P(-size, size, x + 0.03f),
            });
        }
    }

    private static void Cap(Build b, float r, float x) =>
        Lathe(b, 32, new Vector2(-0.10f, r), new Vector2(x - 0.03f, r), new Vector2(x, r * 0.86f), new Vector2(x + 0.004f, r * 0.55f),
            new Vector2(x + 0.05f, r * 0.50f), new Vector2(x + 0.062f, r * 0.36f), new Vector2(x + 0.066f, 0.0001f));

    /// <summary>The brake and the shadow behind the spokes.</summary>
    private static void Disc(Build b, float r, float x) =>
        Lathe(b, 48, new Vector2(x - 0.05f, 0.0001f), new Vector2(x - 0.05f, r), new Vector2(x, r), new Vector2(x, 0.0001f));
}
