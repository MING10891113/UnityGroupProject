#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Empty café tables (nobody sitting at them) get two unused place settings, one for each seat:
/// a clean white plate with the navy rim, a folded napkin with the fork on the left, the knife on the
/// right and an empty water glass. The seats are the sides with a booth (else the two long sides).
/// Built by Tools > Team12 > Apply NPC Skins (with the customers' table props), under
/// Team12_FireScenario/NPCTableProps, so it is rebuilt every run. No colliders.
/// </summary>
public static partial class Team12DecorBuilder
{
    // Tables in different rooms can share a name. Match the actual place setting, not just the label.
    internal static void ClearUnusedSettings(Transform npc, Transform tableRoot)
    {
        if (!TableInFront(npc, SceneScale(), out var table)) return;
        for (int i = tableRoot.childCount - 1; i >= 0; i--)
        {
            var group = tableRoot.GetChild(i);
            if (!group.name.StartsWith("EmptyTable_") || group.childCount == 0) continue;
            var p = group.GetChild(0).position;
            if (table.Contains(new Vector3(p.x, table.center.y, p.z))) Undo.DestroyObjectImmediate(group.gameObject);
        }
    }

    /// <summary>Lays two place settings on every café table that has no NPC in front of it.</summary>
    public static string AddEmptyTableSettings(Transform npcRoot, Transform tableRoot)
    {
        float k = SceneScale();
        var tables = FindCafeTables();
        if (tables.Count == 0) return "找不到餐桌（SM_Table），沒擺餐具";

        // Tables someone sits at.
        var used = new HashSet<Transform>();
        if (npcRoot != null)
            foreach (var npc in npcRoot.GetComponentsInChildren<NPCEvacuate>(true))
                if (TableInFront(npc.transform, k, out _, out Transform t) && t != null) used.Add(t);

        // Booths, as world boxes.
        var booths = new Dictionary<Transform, Bounds>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name.Contains("Collider")) continue;
            Transform root = null;
            for (var p = r.transform; p != null; p = p.parent)
                if (p.name.Contains("SM_Booth")) root = p;
            if (root == null) continue;
            if (booths.TryGetValue(root, out var b)) { b.Encapsulate(r.bounds); booths[root] = b; }
            else booths[root] = r.bounds;
        }

        // Everything else that could already be on a table top (task plates, vases...).
        var others = new List<Renderer>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r.transform.IsChildOf(tableRoot)) continue;
            if (npcRoot != null && r.transform.IsChildOf(npcRoot)) continue;
            others.Add(r);
        }

        var keys = new List<Transform>(tables.Keys);
        keys.Sort((a, b) => string.CompareOrdinal(a.name + a.GetInstanceID(), b.name + b.GetInstanceID()));
        int set = 0, tablesDone = 0, skipped = 0;
        foreach (var t in keys)
        {
            if (used.Contains(t)) continue;
            Bounds tb = tables[t];
            var sides = SeatSides(tb, booths.Values, k);
            int here = 0;
            var group = new GameObject("EmptyTable_" + t.name).transform;
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Table settings");
            group.SetParent(tableRoot, true);
            foreach (var d in sides)
            {
                if (PlaceSetting(group, t, tb, d, others, k)) { here++; set++; }
                else skipped++;
            }
            if (here == 0) Object.DestroyImmediate(group.gameObject);
            else tablesDone++;
        }
        string note = $"空桌 {tablesDone} 張擺了 {set} 份餐具";
        if (skipped > 0) note += $"（{skipped} 個位置桌上已有東西，沒擺）";
        return note;
    }

    /// <summary>The two sides of the table where people sit (unit vectors from the table out to the seat).</summary>
    static List<Vector3> SeatSides(Bounds t, IEnumerable<Bounds> booths, float k)
    {
        var dirs = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        var withBooth = new List<Vector3>();
        foreach (var d in dirs)
        {
            float half = HalfAlong(t, d);
            Vector3 lat = Vector3.Cross(Vector3.up, d);
            float halfLat = HalfAlong(t, lat);
            foreach (var b in booths)
            {
                Vector3 off = b.center - t.center; off.y = 0f;
                float along = Vector3.Dot(off, d), side = Mathf.Abs(Vector3.Dot(off, lat));
                if (along > half && along < half + 1.6f * k && side < Mathf.Max(halfLat, 0.5f * k)) { withBooth.Add(d); break; }
            }
        }
        // Prefer a booth and the booth opposite it.
        foreach (var d in withBooth)
            if (withBooth.Contains(-d)) return new List<Vector3> { d, -d };
        if (withBooth.Count > 0) return new List<Vector3> { withBooth[0], -withBooth[0] };
        // No booths: the two long sides.
        Vector3 across = t.size.x <= t.size.z ? Vector3.right : Vector3.forward;
        return new List<Vector3> { across, -across };
    }

    /// <summary>A water glass standing at <paramref name="at"/> (size unit a: 11 cm tall at a = 1); full or empty.</summary>
    static GameObject WaterGlass(Transform parent, Vector3 at, float a, bool full)
    {
        var glassMesh = Team12MeshKit.Lathe("Decor_WaterGlass", ProfileOf(
            0f, 0f, 0.03f, 0f, 0.036f, 0.11f, 0.033f, 0.11f, 0.028f, 0.006f, 0f, 0.006f), 32);
        var glass = Team12MeshKit.Place("WaterGlass", parent, glassMesh, GlassMat(), Vector3.zero, a);
        glass.transform.position = at;
        if (full)
        {
            // Water about two thirds up (a pale blue disc for the surface, a faint body under it).
            var water = Solid("Decor_Water", new Color(0.72f, 0.86f, 0.95f), 0f, 0.98f);
            Cyl("Water", glass.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.062f, 0.034f, 0.062f), water);
        }
        NoShadows(glass.transform);
        return glass;
    }

    static float HalfAlong(Bounds b, Vector3 d) => Mathf.Abs(d.x) * b.extents.x + Mathf.Abs(d.z) * b.extents.z;

    /// <summary>One unused place setting at the edge of the table on side <paramref name="d"/>.</summary>
    static bool PlaceSetting(Transform group, Transform table, Bounds t, Vector3 d, List<Renderer> others, float k)
    {
        Vector3 fwd = -d;                                   // the diner looks across the table
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        float hd = HalfAlong(t, d), hw = HalfAlong(t, right);

        // Plate size: as big as the other plates, but two settings must fit across and the cutlery beside it.
        float R = 0.131f * PlateSize * k;
        R = Mathf.Min(R, (hd - 0.04f * k) * 0.5f, hw - 0.07f * k);
        if (R < 0.05f * k) return false;
        float a = R / 0.131f;                               // size unit (plate radius 0.131 a)

        Vector3 c = t.center + d * (hd - R - 0.03f * k);
        c.y = t.max.y;
        // Keep clear of anything already on the table; slide sideways if needed.
        float reach = R + 0.06f * a;
        float slide = Mathf.Max(0f, hw - reach - 0.01f * k);
        bool placed = false;
        foreach (float s in new[] { 0f, slide, -slide, slide * 0.5f, -slide * 0.5f })
        {
            Vector3 p = c + right * s;
            var box = new Bounds(p + Vector3.up * (0.12f * k), new Vector3(reach * 2f, 0.22f * k, reach * 2f));
            bool free = true;
            foreach (var r in others)
            {
                if (r == null || r.transform.IsChildOf(table) || !r.bounds.Intersects(box)) continue;
                Bounds rb = r.bounds;
                if (rb.size.x > 3f * k && rb.size.z > 3f * k) continue;   // floors, ceilings, rugs
                if (rb.min.y < t.max.y - 0.05f * k && rb.max.y > t.max.y + 0.3f * k) continue; // something tall next to the table (a booth)
                free = false; break;
            }
            if (free) { c = p; placed = true; break; }
        }
        if (!placed) return false;

        var root = new GameObject("PlaceSetting").transform;
        root.SetParent(group, false);
        root.position = c;
        root.rotation = Quaternion.LookRotation(fwd, Vector3.up);   // +z away from the diner, +x to their right

        var ceramic = Solid("Decor_PlateCeramic", new Color(0.97f, 0.96f, 0.93f), 0f, 0.9f);
        var navy = Solid("Decor_PlateRim", new Color(0.1f, 0.16f, 0.34f), 0f, 0.85f);
        var steel = Solid("Decor_Cutlery", new Color(0.82f, 0.82f, 0.84f), 1f, 0.85f);
        var linen = Solid("Decor_Napkin", new Color(0.55f, 0.1f, 0.14f), 0f, 0.12f);

        // Clean dinner plate (the same plate as the meals).
        var plateMesh = Team12MeshKit.Lathe("Decor_DinnerPlate", ProfileOf(
            0f, 0.004f, 0.055f, 0.004f, 0.058f, 0f, 0.066f, 0f, 0.07f, 0.006f, 0.1f, 0.013f, 0.127f, 0.021f, 0.131f, 0.025f,
            0.128f, 0.027f, 0.1f, 0.019f, 0.08f, 0.0125f, 0.072f, 0.0105f, 0f, 0.0105f), 48);
        var rimMesh = Team12MeshKit.Torus("Decor_PlateRimLine", 0.117f, 0.0018f, 48, 6);
        Team12MeshKit.Place("Plate", root, plateMesh, ceramic, Vector3.zero, a);
        Team12MeshKit.Place("RimLine", root, rimMesh, navy, new Vector3(0f, 0.0236f * a, 0f), a);

        // Napkin folded on the left, fork on it (handle towards the diner).
        float lx = -(0.131f + 0.045f) * a;
        Cube("Napkin", root, new Vector3(lx, 0.004f * a, -0.01f * a), new Vector3(0.075f, 0.008f, 0.17f) * a, linen);
        Cube("NapkinFold", root, new Vector3(lx - 0.02f * a, 0.0085f * a, -0.01f * a), new Vector3(0.03f, 0.002f, 0.17f) * a, linen);
        float fy = 0.0105f * a;
        Cube("ForkHandle", root, new Vector3(lx + 0.008f * a, fy, -0.04f * a), new Vector3(0.012f, 0.005f, 0.1f) * a, steel);
        Cube("ForkNeck", root, new Vector3(lx + 0.008f * a, fy, 0.03f * a), new Vector3(0.02f, 0.0025f, 0.04f) * a, steel);
        for (int i = 0; i < 4; i++)
            Cube("Tine", root, new Vector3(lx + (0.0005f + i * 0.005f) * a, fy, 0.068f * a), new Vector3(0.0025f, 0.0025f, 0.04f) * a, steel);

        // Knife on the right, blade edge towards the plate.
        float rx = (0.131f + 0.03f) * a;
        Cube("KnifeHandle", root, new Vector3(rx, 0.0035f * a, -0.045f * a), new Vector3(0.014f, 0.007f, 0.09f) * a, steel);
        Cube("KnifeBlade", root, new Vector3(rx - 0.002f * a, 0.0015f * a, 0.055f * a), new Vector3(0.018f, 0.0025f, 0.11f) * a, steel);

        // Empty water glass at the top right of the plate (kept on the table).
        Vector3 gl = root.TransformPoint(new Vector3(rx + 0.02f * a, 0f, 0.111f * a));
        float gm = 0.04f * a;
        gl.x = Mathf.Clamp(gl.x, Mathf.Min(t.min.x + gm, t.center.x), Mathf.Max(t.max.x - gm, t.center.x));
        gl.z = Mathf.Clamp(gl.z, Mathf.Min(t.min.z + gm, t.center.z), Mathf.Max(t.max.z - gm, t.center.z));
        WaterGlass(root, new Vector3(gl.x, c.y, gl.z), a, false);

        NoShadows(root);
        return true;
    }
}
#endif
