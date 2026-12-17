#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Team12 > Fix Walls And Furniture Clipping
///
/// Tidies up the restaurant's walls (the cubes under "Enviroment") and the furniture ("Table&Chair"):
///   1. Corner gaps: a wall that stops a few centimetres short of the wall it should meet
///      (you could see the sky through the slit) is lengthened into that wall.
///   1b. Corner overhangs: a wall end that pokes a few centimetres past the outer face of the wall it
///      crosses (a thin strip standing out of the wall surface) is cut back flush with that face.
///   2. Doorway stubs: a short dead-end piece of wall (1.8-3 m) that carries on past a T-junction
///      into an opening (the one beside the VIP doorway) is cut back to the junction.
///   3. Furniture in walls: each table set (booths + table + what's on it, and a customer seated
///      there) that sticks into a wall is pushed straight out of it.
///   4. Floor gaps: where a floor slab (SeatArea, VIPArea…) stops short of a wall, a strip of floor
///      ("FloorFill", a child of that slab, same height and material) fills the gap up to the wall's
///      centre line. Only the stretch along the wall that no other floor covers, so floors don't overlap.
/// Then it rebuilds the restaurant decoration (if present) so wall finishes, ceiling and table
/// lamps follow. Safe to run again: once everything fits, nothing changes.
/// </summary>
public static class Team12WallFixer
{
    const float MaxCornerGap = 0.6f;       // close gaps up to this size (m)
    const float StubMin = 1.8f, StubMax = 3.0f;
    const float Clearance = 0.05f;         // furniture ends up this far from the wall

    class Wall
    {
        public Transform t;
        public Bounds b;
        public int axis;                    // 0 = runs along x, 2 = runs along z
        public bool locked;                 // has child walls (resizing it would move them): never changed
        public int Other => axis == 0 ? 2 : 0;
        public float Lo => b.min[axis];
        public float Hi => b.max[axis];
        public float OLo => b.min[Other];
        public float OHi => b.max[Other];
    }

    [MenuItem("Tools/Team12/Fix Walls And Furniture Clipping")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Say("請先停止 Play 再執行。"); return; }
        var env = GameObject.Find("Enviroment");
        if (env == null) { Say("找不到 Enviroment（牆壁的上層物件）。"); return; }

        var log = new StringBuilder();
        var walls = CollectWalls(env.transform);
        int gaps = CloseCornerGaps(walls, log);
        int stubs = TrimDoorwayStubs(walls, log);
        int overhangs = TrimCornerOverhangs(walls, log);
        walls = CollectWalls(env.transform);   // fresh bounds after the changes
        int moved = PushFurnitureOutOfWalls(walls, log);
        int floors = FillFloorGaps(env.transform, walls, log);

        EditorSceneManager.MarkSceneDirty(env.scene);
        string msg = $"牆壁與家具整理完成：\n補上牆角縫隙 {gaps} 處、修掉門口多出來的牆 {stubs} 段、修平凸出的牆角 {overhangs} 處、把穿進牆的桌椅推出來 {moved} 組、補上地板和牆之間的空隙 {floors} 段。";
        if (gaps + stubs + overhangs + moved + floors == 0) msg = "沒有發現需要修正的牆角縫隙、門口多出來的牆、凸出的牆角、穿進牆的桌椅或地板空隙。";
        Debug.Log("[Team12WallFixer]\n" + msg + "\n" + log);

        if (gaps + stubs + overhangs + moved + floors > 0 && GameObject.Find("Team12_Decor") != null)
        {
            Team12DecorBuilder.BuildMenu();     // wall finishes / table lamps follow the new layout
            msg += "\n裝潢已自動重跑。";
        }
        msg += "\n\n詳細清單在 Console。記得按 Ctrl+S 存場景，並提交 Assets/group.unity。";
        Say(msg);
    }

    // ---------------- walls ----------------

    static List<Wall> CollectWalls(Transform env)
    {
        var list = new List<Wall>();
        foreach (var col in env.GetComponentsInChildren<BoxCollider>())
        {
            Bounds b = col.bounds;
            if (b.size.y < 2f) continue;                              // floors / zone planes
            float thin = Mathf.Min(b.size.x, b.size.z), len = Mathf.Max(b.size.x, b.size.z);
            if (thin > 0.6f || len < 1f) continue;
            // Only straight walls (turned 0 / 90 / 180 / 270 degrees): their box is exact.
            float yaw = Mathf.Repeat(col.transform.eulerAngles.y, 90f);
            if (yaw > 1f && yaw < 89f) continue;
            list.Add(new Wall { t = col.transform, b = b, axis = b.size.x > b.size.z ? 0 : 2, locked = col.transform.childCount > 0 });
        }
        return list;
    }

    /// <summary>Change a wall's length along its own axis to [lo, hi] (world), keeping thickness and height.</summary>
    static void SetSpan(Wall w, float lo, float hi)
    {
        Undo.RecordObject(w.t, "Fix walls");
        Vector3 worldAxis = w.axis == 0 ? Vector3.right : Vector3.forward;
        // Which local axis lies along the wall (the parent may be scaled and the wall turned 90 degrees).
        int best = 0; float bestDot = -1f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 v = Vector3.zero; v[i] = 1f;
            float d = Mathf.Abs(Vector3.Dot(w.t.TransformDirection(v), worldAxis));
            if (d > bestDot) { bestDot = d; best = i; }
        }
        float ratio = (hi - lo) / Mathf.Max(0.001f, w.Hi - w.Lo);
        Vector3 s = w.t.localScale; s[best] *= ratio; w.t.localScale = s;
        Vector3 p = w.t.position;
        p += worldAxis * ((lo + hi) * 0.5f - w.b.center[w.axis]);
        w.t.position = p;
        Physics.SyncTransforms();
        w.b = w.t.GetComponent<BoxCollider>().bounds;
    }

    static int CloseCornerGaps(List<Wall> walls, StringBuilder log)
    {
        int n = 0;
        foreach (var w in walls)
        {
            if (w.locked) continue;
            float mid = (w.OLo + w.OHi) * 0.5f;
            foreach (int side in new[] { -1, 1 })
            {
                float end = side < 0 ? w.Lo : w.Hi;
                Wall target = null; float gap = float.MaxValue; bool touching = false;
                foreach (var v in walls)
                {
                    if (v == w) continue;
                    // v must sit across this wall's line...
                    if (mid < v.b.min[w.Other] - 0.3f || mid > v.b.max[w.Other] + 0.3f) continue;
                    float vlo = v.b.min[w.axis], vhi = v.b.max[w.axis];
                    if (end >= vlo - 0.001f && end <= vhi + 0.001f) { touching = true; break; }
                    float g = side > 0 ? vlo - end : end - vhi;      // ...just beyond this end
                    if (g > 0f && g < gap) { gap = g; target = v; }
                }
                if (touching || target == null || gap > MaxCornerGap) continue;
                // Run into the other wall up to its far face, so the corner is solid.
                float newEnd = side > 0 ? target.b.max[w.axis] : target.b.min[w.axis];
                if (side > 0) SetSpan(w, w.Lo, newEnd); else SetSpan(w, newEnd, w.Hi);
                log.AppendLine($"牆角縫隙：{Path(w.t)} 延長 {gap * 100f:0} cm 接到 {Path(target.t)}");
                n++;
            }
        }
        return n;
    }

    static int TrimDoorwayStubs(List<Wall> walls, StringBuilder log)
    {
        int n = 0;
        foreach (var w in walls)
        {
            if (w.locked) continue;
            float mid = (w.OLo + w.OHi) * 0.5f;
            foreach (var v in walls)
            {
                if (v == w || v.axis == w.axis) continue;
                // v ends against w's side (a T-junction) somewhere inside w's length.
                bool endsHere = Mathf.Abs(v.b.max[w.Other] - w.OLo) < 0.35f || Mathf.Abs(v.b.min[w.Other] - w.OHi) < 0.35f
                                || (v.b.min[w.Other] < mid && v.b.max[w.Other] > mid);
                if (!endsHere) continue;
                float j0 = v.b.min[w.axis], j1 = v.b.max[w.axis];
                if (j0 < w.Lo + 0.3f || j1 > w.Hi - 0.3f) continue;
                foreach (int side in new[] { -1, 1 })
                {
                    float end = side < 0 ? w.Lo : w.Hi;
                    float stub = side < 0 ? j0 - w.Lo : w.Hi - j1;
                    if (stub < StubMin || stub > StubMax) continue;
                    if (!FreeEnd(walls, w, end)) continue;
                    if (side < 0) SetSpan(w, j0, w.Hi); else SetSpan(w, w.Lo, j1);
                    log.AppendLine($"門口多出來的牆：{Path(w.t)} 剪掉 {stub:0.0} m（接到 {Path(v.t)} 為止）");
                    n++;
                    break;
                }
            }
        }
        return n;
    }

    const float MaxOverhang = 0.3f;

    /// <summary>
    /// A wall that runs into a perpendicular wall and comes out a few centimetres on its far side
    /// shows a thin strip standing out of that wall's surface. Cut the end back flush with the face.
    /// </summary>
    static int TrimCornerOverhangs(List<Wall> walls, StringBuilder log)
    {
        int n = 0;
        foreach (var w in walls)
        {
            if (w.locked) continue;
            foreach (int side in new[] { -1, 1 })
            {
                foreach (var v in walls)
                {
                    if (v == w || v.axis != w.Other) continue;
                    // w's whole thickness lies within v's length (w meets v's side, not its end)...
                    if (w.OLo < v.Lo - 0.01f || w.OHi > v.Hi + 0.01f) continue;
                    float vlo = v.b.min[w.axis], vhi = v.b.max[w.axis];
                    float over;
                    // ...and w passes through v, sticking out a little on the other side.
                    if (side < 0) { over = vlo - w.Lo; if (w.Hi <= vhi) continue; }
                    else { over = w.Hi - vhi; if (w.Lo >= vlo) continue; }
                    if (over <= 0.005f || over > MaxOverhang) continue;
                    if (side < 0) SetSpan(w, vlo, w.Hi); else SetSpan(w, w.Lo, vhi);
                    log.AppendLine($"凸出的牆角：{Path(w.t)} 穿過 {Path(v.t)} 多出 {over * 100f:0} cm，剪平");
                    n++;
                    break;
                }
            }
        }
        return n;
    }

    static bool FreeEnd(List<Wall> walls, Wall w, float end)
    {
        float mid = (w.OLo + w.OHi) * 0.5f;
        foreach (var u in walls)
        {
            if (u == w) continue;
            if (end >= u.b.min[w.axis] - 0.3f && end <= u.b.max[w.axis] + 0.3f &&
                mid >= u.b.min[w.Other] - 0.3f && mid <= u.b.max[w.Other] + 0.3f) return false;
        }
        return true;
    }

    // ---------------- furniture ----------------

    static int PushFurnitureOutOfWalls(List<Wall> walls, StringBuilder log)
    {
        var root = GameObject.Find("Table&Chair");
        if (root == null) return 0;

        // Pieces: each child of each area group (a booth, a table, a table number...).
        var pieces = new List<Transform>();
        foreach (Transform area in root.transform)
        {
            if (area.childCount == 0) pieces.Add(area);
            else foreach (Transform p in area) pieces.Add(p);
        }
        var bounds = new Dictionary<Transform, Bounds>();
        foreach (var p in pieces) if (TryBounds(p, out var b)) bounds[p] = b;
        pieces.RemoveAll(p => !bounds.ContainsKey(p));

        // Table sets: pieces that touch each other (booths either side of a table) move together.
        var parent = new int[pieces.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        for (int i = 0; i < pieces.Count; i++)
            for (int j = i + 1; j < pieces.Count; j++)
            {
                Bounds a = bounds[pieces[i]]; a.Expand(new Vector3(0.3f, 0f, 0.3f));
                if (a.Intersects(bounds[pieces[j]])) parent[Find(i)] = Find(j);
            }
        var sets = new Dictionary<int, List<Transform>>();
        for (int i = 0; i < pieces.Count; i++)
        {
            int r = Find(i);
            if (!sets.TryGetValue(r, out var l)) sets[r] = l = new List<Transform>();
            l.Add(pieces[i]);
        }

        var npcs = Object.FindObjectsByType<NPCEvacuate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int moved = 0;
        foreach (var set in sets.Values)
        {
            Vector3 total = Vector3.zero;
            for (int pass = 0; pass < 3; pass++)          // pushing out of one wall can't push into another
            {
                Vector3 push = Vector3.zero;
                foreach (var p in set)
                {
                    Bounds b = bounds[p]; b.center += total;
                    foreach (var w in walls)
                    {
                        if (!b.Intersects(w.b)) continue;
                        int nAxis = w.Other;                    // wall normal
                        float overlapAlong = Mathf.Min(b.max[w.axis], w.Hi) - Mathf.Max(b.min[w.axis], w.Lo);
                        if (overlapAlong < 0.02f) continue;     // only grazes the wall's end
                        float wallMid = w.b.center[nAxis];
                        float dir = b.center[nAxis] >= wallMid ? 1f : -1f;
                        float depth = dir > 0 ? w.b.max[nAxis] - b.min[nAxis] : b.max[nAxis] - w.b.min[nAxis];
                        if (depth <= 0.005f) continue;
                        float need = dir * (depth + Clearance);
                        if (Mathf.Abs(need) > Mathf.Abs(push[nAxis])) push[nAxis] = need;
                    }
                }
                if (push == Vector3.zero) break;
                total += push;
            }
            if (total == Vector3.zero) continue;

            // Anything sitting in / on the set comes along: seated customers, task markers on the table.
            Bounds setB = bounds[set[0]];
            foreach (var p in set) setB.Encapsulate(bounds[p]);
            setB.Expand(new Vector3(0.6f, 10f, 0.6f));
            var movers = new List<Transform>(set);
            foreach (var npc in npcs) if (setB.Contains(npc.transform.position)) movers.Add(npc.transform);
            foreach (var z in Object.FindObjectsByType<TaskDropZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (setB.Contains(z.transform.position)) movers.Add(z.transform);
            foreach (var h in Object.FindObjectsByType<HoldableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (setB.Contains(h.transform.position) && !movers.Contains(h.transform)) movers.Add(h.transform);

            foreach (var t in movers)
            {
                Undo.RecordObject(t, "Fix furniture");
                t.position += total;
            }
            moved++;
            log.AppendLine($"桌椅穿牆：{set[0].parent.name} 的 {set.Count} 件（{string.Join("、", set.ConvertAll(s => s.name))}）往外移 {total.magnitude * 100f:0} cm" +
                           (movers.Count > set.Count ? $"，座位上的客人／桌上的盤子與工作標記一起移" : ""));
        }
        Physics.SyncTransforms();
        return moved;
    }

    static bool TryBounds(Transform t, out Bounds b)
    {
        b = default; bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    static string Path(Transform t) => t.parent != null ? t.parent.name + "/" + t.name : t.name;

    // ---------------- floor gaps ----------------

    const float MaxFloorGap = 0.6f;
    public const string FloorFillName = "FloorFill";

    /// <summary>
    /// Fill strips of missing floor between floor slabs and the walls they should reach.
    /// Old fills are removed first, so running it again gives the same result.
    /// </summary>
    static int FillFloorGaps(Transform env, List<Wall> walls, StringBuilder log)
    {
        // Old fills from an earlier run.
        var old = new List<GameObject>();
        foreach (var t in env.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith(FloorFillName)) old.Add(t.gameObject);
        foreach (var go in old) Undo.DestroyObjectImmediate(go);
        Physics.SyncTransforms();

        // Floor slabs: flat, wide boxes under Enviroment.
        var slabs = new List<(BoxCollider col, Bounds b)>();
        foreach (var col in env.GetComponentsInChildren<BoxCollider>())
        {
            Bounds b = col.bounds;
            if (b.size.y > 0.5f || b.size.x < 3f || b.size.z < 3f) continue;
            slabs.Add((col, b));
        }

        int made = 0;
        foreach (var (col, b) in slabs)
        {
            for (int axis = 0; axis <= 2; axis += 2)          // the slab edge's normal: x or z
            {
                int along = axis == 0 ? 2 : 0;
                foreach (int side in new[] { -1, 1 })
                {
                    float edge = side < 0 ? b.min[axis] : b.max[axis];
                    foreach (var w in walls)
                    {
                        if (w.axis != along) continue;           // wall must run along this edge
                        float nearFace = side < 0 ? w.b.max[axis] : w.b.min[axis];
                        float gap = side < 0 ? edge - nearFace : nearFace - edge;
                        if (gap <= 0.005f || gap > MaxFloorGap) continue;
                        float lo = Mathf.Max(b.min[along], w.b.min[along]), hi = Mathf.Min(b.max[along], w.b.max[along]);
                        if (hi - lo < 0.05f) continue;
                        // Run on a little past the slab's corner (still along the wall) so the corner square
                        // between two fills, under the meeting walls, is covered too.
                        lo = Mathf.Max(lo - MaxFloorGap, w.b.min[along]);
                        hi = Mathf.Min(hi + MaxFloorGap, w.b.max[along]);
                        float wallMid = (w.b.min[axis] + w.b.max[axis]) * 0.5f;
                        float g0 = Mathf.Min(edge, wallMid), g1 = Mathf.Max(edge, wallMid);

                        // Leave out the parts another floor already covers.
                        var pieces = new List<Vector2> { new Vector2(lo, hi) };
                        foreach (var (oc, ob) in slabs)
                        {
                            if (oc == col) continue;
                            if (ob.max[axis] <= g0 + 0.01f || ob.min[axis] >= g1 - 0.01f) continue;
                            pieces = Subtract(pieces, ob.min[along], ob.max[along]);
                        }
                        foreach (var piece in pieces)
                        {
                            if (piece.y - piece.x < 0.05f) continue;
                            Vector3 c = b.center, size = b.size;
                            c[axis] = (g0 + g1) * 0.5f; size[axis] = g1 - g0;
                            c[along] = (piece.x + piece.y) * 0.5f; size[along] = piece.y - piece.x;
                            MakeFill(col, c, size, made);
                            made++;
                            log.AppendLine($"地板空隙：{col.name} 旁 {w.t.name}，寬 {gap * 100f:0} cm、長 {piece.y - piece.x:0.0} m");
                        }
                    }
                }
            }
        }
        return made;
    }

    static List<Vector2> Subtract(List<Vector2> pieces, float cutLo, float cutHi)
    {
        var res = new List<Vector2>();
        foreach (var p in pieces)
        {
            if (cutHi <= p.x || cutLo >= p.y) { res.Add(p); continue; }
            if (cutLo > p.x) res.Add(new Vector2(p.x, cutLo));
            if (cutHi < p.y) res.Add(new Vector2(cutHi, p.y));
        }
        return res;
    }

    /// <summary>A floor box under the slab (same material, collider and layer) with this world centre and size.</summary>
    static void MakeFill(BoxCollider slab, Vector3 worldCenter, Vector3 worldSize, int index)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = FloorFillName + "_" + index;
        Undo.RegisterCreatedObjectUndo(go, "Fix floor gaps");
        go.layer = slab.gameObject.layer;
        var t = go.transform;
        t.SetParent(slab.transform, false);
        t.localRotation = Quaternion.identity;
        // The slab may be scaled (and its parent too): pick each local scale so the world size comes out right.
        Vector3 ls = Vector3.one;
        for (int i = 0; i < 3; i++)
        {
            Vector3 e = Vector3.zero; e[i] = 1f;
            Vector3 wv = slab.transform.TransformVector(e);
            int worldAxis = Mathf.Abs(wv.x) > Mathf.Abs(wv.y) ? (Mathf.Abs(wv.x) > Mathf.Abs(wv.z) ? 0 : 2) : (Mathf.Abs(wv.y) > Mathf.Abs(wv.z) ? 1 : 2);
            ls[i] = worldSize[worldAxis] / Mathf.Max(0.0001f, wv.magnitude);
        }
        t.localScale = ls;
        t.position = worldCenter;
        var sr = slab.GetComponent<Renderer>();
        var r = go.GetComponent<Renderer>();
        if (sr != null) { r.sharedMaterials = sr.sharedMaterials; r.shadowCastingMode = sr.shadowCastingMode; }
        go.isStatic = slab.gameObject.isStatic;
    }

    static void Say(string msg) => EditorUtility.DisplayDialog("Team12", msg, "OK");
}
#endif
