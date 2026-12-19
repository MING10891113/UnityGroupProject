#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Part of Decorate Restaurant: the back rooms, and the plates of the serving jobs.
///   - Storage: steel shelves stocked with boxes, crates and cans; stacks of boxes and crates on the floor.
///   - Toilets: a vanity with two basins under the mirror, toilet stalls, a hand dryer, a bin and a sign.
///   - VIP: a lounge corner (sofa, side tables, a vase, two armchairs, a rug), a wine barrel and a "VIP LOUNGE" sign.
/// Everything keeps clear of the cats' hiding spots, the fires, the exit and the alarm, and is only placed
/// where it doesn't touch anything else. Big pieces get one world-aligned BoxCollider ("Blocker").
/// Tools > Team12 > Restyle Plates: white ceramic plate with a navy rim; the food plate has croissants
/// and jam, the empty plate a knife, fork and crumbs. Setup Fire Scenario makes plates like this too.
/// </summary>
public static partial class Team12DecorBuilder
{
    // ============================== shared ==============================

    static List<Vector3> sAvoid = new List<Vector3>();

    /// <summary>Places the decoration must leave free: hide spots, fires, cats, exit, alarm, gas valve, spawn.</summary>
    static void CollectAvoid()
    {
        sAvoid = new List<Vector3>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("HideSpot")) sAvoid.Add(t.position);
        foreach (var f in Object.FindObjectsByType<FireNode>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sAvoid.Add(f.transform.position);
        foreach (var c in Object.FindObjectsByType<CatAI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sAvoid.Add(c.transform.position);
        var alarm = Object.FindFirstObjectByType<FireAlarm>(); if (alarm != null) sAvoid.Add(alarm.transform.position);
        var gas = Object.FindFirstObjectByType<GasValve>(); if (gas != null) sAvoid.Add(gas.transform.position);
        foreach (var n in new[] { "ExitPoint", "RestaurantSpawn" })
        {
            var g = GameObject.Find(n);
            if (g != null) sAvoid.Add(g.transform.position);
        }
    }

    /// <summary>True if a box (on the floor plan) comes within `margin` of a place that must stay free.</summary>
    static bool NearAvoid(Bounds b, float margin)
    {
        foreach (var p in sAvoid)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(p.x - b.center.x) - b.extents.x);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z - b.center.z) - b.extents.z);
            if (dx * dx + dz * dz < margin * margin) return true;
        }
        return false;
    }

    /// <summary>True if the box touches any collider other than `ignore` (the floor under it doesn't count).</summary>
    static bool Blocked(Bounds b, GameObject ignore, float k)
    {
        Physics.SyncTransforms();
        Vector3 c = b.center + Vector3.up * 0.03f * k;
        Vector3 half = new Vector3(Mathf.Max(0.01f, b.extents.x - 0.02f * k), Mathf.Max(0.01f, b.extents.y - 0.04f * k), Mathf.Max(0.01f, b.extents.z - 0.02f * k));
        foreach (var col in Physics.OverlapBox(c, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            if (ignore == null || col.gameObject != ignore) return true;
        return false;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        return rs.Length > 0 ? Encapsulate(rs) : new Bounds(go.transform.position, Vector3.zero);
    }

    /// <summary>World-aligned box collider so the player can't walk through a piece (parent must be unrotated).</summary>
    static void AddBlocker(Transform parent, Bounds b, float shrinkXZ = 1f)
    {
        var g = new GameObject("Blocker", typeof(BoxCollider));
        g.transform.SetParent(parent, false);
        g.transform.position = b.center;
        g.GetComponent<BoxCollider>().size = new Vector3(b.size.x * shrinkXZ, b.size.y, b.size.z * shrinkXZ);
    }

    /// <summary>
    /// Turns a seat (sofa, armchair) round its middle so its back (where the tall parts are) points along
    /// `backDir`. Works whatever way the model was made facing.
    /// </summary>
    static void TurnBackTo(GameObject go, Vector3 backDir)
    {
        var b = BoundsOf(go);
        float cut = b.min.y + b.size.y * 0.7f;
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var verts = mf.sharedMesh.vertices;
            for (int i = 0; i < verts.Length; i += 3)
            {
                Vector3 w = mf.transform.TransformPoint(verts[i]);
                if (w.y < cut) continue;
                sum += w; n++;
            }
        }
        if (n == 0) return;
        Vector3 d = sum / n - b.center; d.y = 0f;
        if (d.sqrMagnitude < 1e-6f) return;
        float angle = Vector3.SignedAngle(d, backDir, Vector3.up);
        angle = Mathf.Round(angle / 90f) * 90f;
        go.transform.RotateAround(b.center, Vector3.up, angle);
    }

    /// <summary>Slides a piece along the face normal until its back is `gap` from the wall.</summary>
    static void PushToWall(GameObject go, WallFace f, float gap)
    {
        var b = BoundsOf(go);
        float backGap = Vector3.Dot(b.center - f.center, f.normal) - Mathf.Abs(Vector3.Dot(b.extents, f.normal));
        go.transform.position -= f.normal * (backGap - gap);
    }

    /// <summary>
    /// A Poly Haven model with its back against a wall face, `along` from the face centre.
    /// Returns null (and removes it) if it would touch anything or come near a place that must stay free.
    /// </summary>
    static GameObject AgainstWall(Transform parent, Dictionary<string, ModelEntry> manifest, string id, string name, WallFace f, float along,
                                  float floorY, float height, float k, bool seat = false, float maxDepth = 0f, bool flip = false)
    {
        var model = Model(manifest, id);
        if (model == null) return null;
        var go = Instance(model, parent);
        go.name = name;
        go.transform.position = new Vector3(f.center.x, floorY, f.center.z) + f.along * along + f.normal * 0.6f * k;
        go.transform.rotation = Quaternion.LookRotation(f.normal) * go.transform.rotation;
        FitHeight(go, height);
        PlaceBottomAt(go, floorY);
        if (seat) TurnBackTo(go, -f.normal);   // turn first, then measure the depth
        if (flip) go.transform.RotateAround(BoundsOf(go).center, Vector3.up, 180f);
        if (maxDepth > 0f)
        {
            var bb = BoundsOf(go);
            float depth = Mathf.Abs(Vector3.Dot(bb.size, f.normal));
            if (depth > maxDepth) { go.transform.localScale *= maxDepth / depth; PlaceBottomAt(go, floorY); }
        }
        PushToWall(go, f, 0.03f * k);
        ApplyMaterials(go, manifest, id);
        var b = BoundsOf(go);
        float halfAlong = Mathf.Abs(Vector3.Dot(b.extents, f.along));
        if (Mathf.Abs(along) + halfAlong > f.length * 0.5f - 0.05f * k || Blocked(b, f.wall.gameObject, k) || NearAvoid(b, 1.0f * k))
        {
            Object.DestroyImmediate(go);
            return null;
        }
        return go;
    }

    /// <summary>A Poly Haven model standing on the floor at `pos`, scaled to `height`, turned by `yaw`.</summary>
    static GameObject OnFloor(Transform parent, Dictionary<string, ModelEntry> manifest, string id, string name, Vector3 pos, float yaw, float height)
    {
        var model = Model(manifest, id);
        if (model == null) return null;
        var go = Instance(model, parent);
        go.name = name;
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
        FitHeight(go, height);
        PlaceBottomAt(go, pos.y);
        ApplyMaterials(go, manifest, id);
        return go;
    }

    /// <summary>Text sign (dark panel + bright letters) flat on a wall face.</summary>
    static void WallSign(Transform parent, string name, WallFace f, float along, float y, float w, float h, string text, int fontSize,
                         Color panel, Color letters, float k)
    {
        var g = Child(parent, name);
        Vector3 c = f.center + f.along * along; c.y = y;
        g.position = c + f.normal * 0.02f * k;
        g.rotation = Quaternion.LookRotation(f.normal);   // +z into the room
        Cube("Panel", g, Vector3.zero, new Vector3(w, h, 0.03f * k), Solid("Decor_SignPanel_" + ColorUtility.ToHtmlStringRGB(panel), panel, 0.2f, 0.5f));
        var cgo = new GameObject("Text", typeof(RectTransform));
        cgo.transform.SetParent(g, false);
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)cgo.transform;
        float unit = 0.002f * k;
        rt.localPosition = new Vector3(0f, 0f, 0.02f * k);
        rt.localRotation = Quaternion.Euler(0f, 180f, 0f);   // canvases face their -z
        rt.localScale = Vector3.one * unit;
        rt.sizeDelta = new Vector2(w / unit, h / unit);
        var t = new GameObject("Label", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
        t.transform.SetParent(cgo.transform, false);
        var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text; t.fontSize = fontSize; t.fontStyle = FontStyle.Bold; t.lineSpacing = 1.05f;
        t.color = letters; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
    }

    static List<WallFace> FacesOf(List<WallFace> faces, string zone)
    {
        var list = faces.FindAll(f => f.zone == zone);
        list.Sort((a, b) => b.length.CompareTo(a.length));
        return list;
    }

    /// <summary>Spots `along` a face, middle first, then out towards both ends.</summary>
    static List<float> AlongSpots(WallFace f, float step, float margin)
    {
        var list = new List<float> { 0f };
        for (float a = step; a < f.length * 0.5f - margin; a += step) { list.Add(a); list.Add(-a); }
        return list;
    }

    static bool UsedNear(List<(WallFace face, float along)> used, WallFace f, float along, float dist)
    {
        foreach (var u in used)
            if (u.face.wall == f.wall && u.face.normal == f.normal && Mathf.Abs(u.along - along) < dist) return true;
        return false;
    }

    /// <summary>
    /// Heights of a shelf unit's boards, read from its mesh: a board is a height where many vertices
    /// spread across most of the unit's width and depth. Falls back to evenly spaced levels.
    /// </summary>
    static List<float> ShelfLevels(GameObject shelf, Bounds b, float floorY, float k)
    {
        float bin = 0.02f * k;
        var bins = new Dictionary<int, (float minX, float maxX, float minZ, float maxZ, int n)>();
        foreach (var mf in shelf.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Vector3[] verts;
            try { verts = mf.sharedMesh.vertices; } catch { continue; }
            foreach (var v in verts)
            {
                Vector3 w = mf.transform.TransformPoint(v);
                int key = Mathf.RoundToInt(w.y / bin);
                if (!bins.TryGetValue(key, out var e)) e = (w.x, w.x, w.z, w.z, 0);
                bins[key] = (Mathf.Min(e.minX, w.x), Mathf.Max(e.maxX, w.x), Mathf.Min(e.minZ, w.z), Mathf.Max(e.maxZ, w.z), e.n + 1);
            }
        }
        var levels = new List<float>();
        var keys = new List<int>(bins.Keys);
        keys.Sort();
        foreach (var key in keys)
        {
            var e = bins[key];
            float y = key * bin;
            if (y < floorY + 0.15f * k || y > b.max.y - 0.05f * k) continue;
            if (e.maxX - e.minX < b.size.x * 0.7f || e.maxZ - e.minZ < b.size.z * 0.7f) continue;
            // Keep the top of each board (the highest bin of a group close together).
            if (levels.Count > 0 && y - levels[levels.Count - 1] < 0.15f * k) levels[levels.Count - 1] = y;
            else levels.Add(y);
        }
        if (levels.Count < 2)
        {
            levels.Clear();
            float h = b.max.y - floorY;
            foreach (float t in new[] { 0.04f, 0.28f, 0.52f, 0.76f }) levels.Add(floorY + h * t);
        }
        return levels;
    }

    /// <summary>Storage, toilets and VIP lounge. Called by Build after the bar, kitchen and bookshelves.</summary>
    static void DecorateBackRooms(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float k,
                                  Dictionary<string, ModelEntry> manifest, List<(WallFace face, float along)> used, Material black, Material brass,
                                  List<string> log)
    {
        CollectAvoid();
        Storage(root, faces, zones, floorY, k, manifest, used, log);
        Toilets(root, faces, zones, floorY, k, manifest, used, black, brass, log);
        VipLounge(root, faces, zones, floorY, k, manifest, used, black, brass, log);
    }

    // ============================== storage ==============================

    /// <summary>Scales a piece down (never up) so it is at most `maxW` wide, and sets it back on `y`.</summary>
    static void FitFootprint(GameObject go, float maxW, float y)
    {
        var b = BoundsOf(go);
        float w = Mathf.Max(b.size.x, b.size.z);
        if (w > maxW && w > 0.0001f) go.transform.localScale *= maxW / w;
        PlaceBottomAt(go, y);
    }

    /// <summary>Keeps a finished group if it touches nothing and leaves the special places free; adds its blocker.</summary>
    static bool KeepIfFree(Transform group, Transform blockerParent, GameObject ignore, float k, float avoidMargin = 1.1f)
    {
        var b = BoundsOf(group.gameObject);
        if (b.size == Vector3.zero || Blocked(b, ignore, k) || NearAvoid(b, avoidMargin * k))
        {
            Object.DestroyImmediate(group.gameObject);
            return false;
        }
        AddBlocker(blockerParent, b, 0.92f);
        return true;
    }

    /// <summary>Wooden pallet (slats on three runners), centred at `p`; returns the height of its top.</summary>
    static float Pallet(Transform parent, Vector3 p, float yaw, float w, float d, float k)
    {
        var wood = Solid("Decor_PalletWood", new Color(0.66f, 0.52f, 0.34f), 0f, 0.2f);
        var t = Child(parent, "Pallet");
        t.position = p; t.rotation = Quaternion.Euler(0f, yaw, 0f);
        foreach (float x in new[] { -0.45f, 0f, 0.45f })
            Cube("Runner", t, new Vector3(x * w, 0.05f * k, 0f), new Vector3(0.09f * k, 0.1f * k, d), wood);
        for (int i = 0; i < 5; i++)
            Cube("Slat", t, new Vector3(0f, 0.12f * k, (-0.4f + i * 0.2f) * d), new Vector3(w, 0.025f * k, 0.13f * d), wood);
        return p.y + 0.135f * k;
    }

    /// <summary>Sack of rice / flour lying flat.</summary>
    static void Sack(Transform parent, Vector3 bottom, float yaw, bool flour, float k)
    {
        var mat = flour ? Solid("Decor_FlourSack", new Color(0.9f, 0.88f, 0.82f), 0f, 0.15f) : Solid("Decor_Burlap", new Color(0.72f, 0.6f, 0.42f), 0f, 0.1f);
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(s.GetComponent<Collider>());
        s.name = flour ? "FlourSack" : "RiceSack";
        s.transform.SetParent(parent, true);
        s.transform.position = bottom + Vector3.up * 0.1f * k;
        s.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        s.transform.localScale = new Vector3(0.36f, 0.2f, 0.56f) * k;
        s.GetComponent<Renderer>().sharedMaterial = mat;
        var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(band.GetComponent<Collider>());
        band.name = "Print";
        band.transform.SetParent(s.transform, false);
        band.transform.localPosition = new Vector3(0f, 0.42f, 0f);
        band.transform.localScale = new Vector3(0.6f, 0.08f, 0.35f);
        band.GetComponent<Renderer>().sharedMaterial = Solid(flour ? "Decor_SackPrintBlue" : "Decor_SackPrintRed",
            flour ? new Color(0.2f, 0.35f, 0.7f) : new Color(0.75f, 0.15f, 0.12f), 0f, 0.2f);
    }

    /// <summary>Pack of six water bottles; returns its top.</summary>
    static float WaterPack(Transform parent, Vector3 bottom, float yaw, float k)
    {
        var plastic = Solid("Decor_WaterBottle", new Color(0.55f, 0.75f, 0.95f), 0f, 0.92f);
        var cap = Solid("Decor_BottleCap", new Color(0.15f, 0.35f, 0.85f), 0f, 0.5f);
        var t = Child(parent, "WaterPack");
        t.position = bottom; t.rotation = Quaternion.Euler(0f, yaw, 0f);
        for (int i = 0; i < 6; i++)
        {
            float x = (i % 3 - 1) * 0.085f * k, z = (i / 3 - 0.5f) * 0.085f * k;
            Cyl("Bottle", t, new Vector3(x, 0.13f * k, z), new Vector3(0.075f * k, 0.13f * k, 0.075f * k), plastic);
            Cyl("Cap", t, new Vector3(x, 0.275f * k, z), new Vector3(0.03f * k, 0.015f * k, 0.03f * k), cap);
        }
        Cube("Label", t, new Vector3(0f, 0.12f * k, 0f), new Vector3(0.27f * k, 0.06f * k, 0.18f * k), Solid("Decor_WaterLabel", new Color(0.1f, 0.3f, 0.75f), 0f, 0.4f));
        return bottom.y + 0.29f * k;
    }

    static void Storage(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float k,
                        Dictionary<string, ModelEntry> manifest, List<(WallFace face, float along)> used, List<string> log)
    {
        if (!zones.TryGetValue("StorageArea", out var zb)) return;
        var g = Child(root, "Storage");
        int shelves = 0, islands = 0, extras = 0;

        // ---------- 1. steel shelves along every wall, stocked full ----------
        foreach (var f in FacesOf(faces, "StorageArea"))
            foreach (float along in AlongSpots(f, 1.6f * k, 0.8f * k))
            {
                if (shelves >= 14) break;
                if (UsedNear(used, f, along, 1.5f * k)) continue;
                Vector3 p = f.center + f.along * along + f.normal * 0.35f * k;
                if (NearAvoid(new Bounds(new Vector3(p.x, floorY, p.z), new Vector3(1.6f * k, 0.1f, 0.7f * k)), 1.0f * k)) continue;
                string id = shelves % 2 == 0 ? "steel_frame_shelves_02" : "steel_frame_shelves_01";
                if (Bookshelf(g, f, along, floorY, k, manifest, id, stock: true)) { used.Add((f, along)); shelves++; }
            }

        // ---------- 2. pallets of goods in rows across the middle (aisles all round and between) ----------
        float edge = 1.9f * k, stepX = 2.6f * k, stepZ = 2.4f * k;
        int idx = 0;
        for (float x = zb.min.x + edge + 0.65f * k; x <= zb.max.x - edge - 0.65f * k; x += stepX)
            for (float z = zb.min.z + edge + 0.6f * k; z <= zb.max.z - edge - 0.6f * k; z += stepZ)
            {
                var p = new Vector3(x, floorY, z);
                var area = new Bounds(p + Vector3.up * 1.0f * k, new Vector3(1.4f * k, 2.0f * k, 1.25f * k));
                if (Blocked(area, null, k) || NearAvoid(area, 1.4f * k)) continue;
                var isl = Child(g, "PalletGoods");
                isl.position = p;
                float yaw = (idx % 2) * 90f;
                float top = Pallet(isl, p, yaw, 1.2f * k, 1.0f * k, k);
                var rot = Quaternion.Euler(0f, yaw, 0f);
                int type = idx % 4, layers = 2 + (idx * 7) % 2;
                for (int layer = 0; layer < layers; layer++)
                {
                    float nextTop = top;
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 cell = p + rot * new Vector3((c % 2 - 0.5f) * 0.58f * k, 0f, (c / 2 - 0.5f) * 0.48f * k);
                        cell.y = top;
                        float cy = top;
                        if (type == 0 || type == 1)
                        {
                            string id = type == 0 ? "cardboard_box_01" : (layer % 2 == 0 ? "plastic_crate_01" : "plastic_crate_03");
                            var it = OnFloor(isl, manifest, id, "Goods", cell, yaw + (c * 13 + layer * 31) % 12 - 6f, type == 0 ? 0.38f * k : 0.3f * k);
                            if (it == null) continue;
                            FitFootprint(it, type == 0 ? 0.55f * k : 0.5f * k, top);
                            cy = BoundsOf(it).max.y;
                        }
                        else if (type == 2)
                        {
                            Sack(isl, cell, yaw + (c % 2) * 90f + layer * 90f, (c + layer) % 3 == 0, k);
                            cy = top + 0.2f * k;
                        }
                        else cy = WaterPack(isl, cell, yaw, k);
                        nextTop = Mathf.Max(nextTop, cy);
                    }
                    top = nextTop;
                }
                // Something small on top.
                if (type != 2)
                {
                    var cans = OnFloor(isl, manifest, idx % 2 == 0 ? "russian_food_cans_01" : "CheeseBox_01", "TopItem", new Vector3(p.x, top, p.z), idx * 40f, 0.14f * k);
                    if (cans != null) FitFootprint(cans, 0.4f * k, top);
                }
                if (KeepIfFree(isl, g, null, k, 1.3f)) islands++;
                idx++;
            }

        // ---------- 3. things on the floor along the walls, between the shelves ----------
        var chrome = Solid("Decor_Chrome", new Color(0.85f, 0.86f, 0.88f), 1f, 0.9f);
        var yellow = Solid("Decor_MopBucket", new Color(0.98f, 0.78f, 0.1f), 0f, 0.6f);
        var white = Solid("Decor_FreezerWhite", new Color(0.93f, 0.94f, 0.95f), 0.1f, 0.7f);
        var alu = Solid("Decor_Aluminium", new Color(0.75f, 0.76f, 0.78f), 0.8f, 0.5f);
        var black = Solid("Decor_MatteBlack", new Color(0.06f, 0.06f, 0.065f), 0.35f, 0.45f);
        int kind = 0;
        foreach (var f in FacesOf(faces, "StorageArea"))
            foreach (float along in AlongSpots(f, 1.1f * k, 0.6f * k))
            {
                if (extras >= 12) break;
                if (UsedNear(used, f, along, 1.15f * k)) continue;
                var t = Child(g, "WallSide");
                t.position = new Vector3(f.center.x, floorY, f.center.z) + f.along * along;
                t.rotation = Quaternion.LookRotation(f.normal);   // +z into the room
                switch (kind % 7)
                {
                    case 0:   // chest freezer
                        Cube("Body", t, new Vector3(0f, 0.42f * k, 0.38f * k), new Vector3(1.1f * k, 0.84f * k, 0.66f * k), white);
                        Cube("Lid", t, new Vector3(0f, 0.86f * k, 0.38f * k), new Vector3(1.12f * k, 0.05f * k, 0.68f * k), white);
                        Cube("Handle", t, new Vector3(0f, 0.8f * k, 0.72f * k), new Vector3(0.4f * k, 0.04f * k, 0.03f * k), chrome);
                        Cube("Badge", t, new Vector3(0.38f * k, 0.6f * k, 0.715f * k), new Vector3(0.12f * k, 0.05f * k, 0.005f * k), Glow("Decor_FreezerLight", new Color(0.3f, 0.7f, 1f), 1.5f));
                        break;
                    case 1:   // two oil drums
                        for (int i = 0; i < 2; i++)
                        {
                            var d = OnFloor(t, manifest, "Barrel_02", "Drum", t.TransformPoint(new Vector3((i - 0.5f) * 0.62f * k, 0f, 0.35f * k)), i * 70f, 0.88f * k);
                            if (d != null) FitFootprint(d, 0.58f * k, floorY);
                        }
                        break;
                    case 2:   // mop bucket and mop
                        Cyl("Bucket", t, new Vector3(0f, 0.16f * k, 0.35f * k), new Vector3(0.38f * k, 0.16f * k, 0.38f * k), yellow);
                        Cube("Wringer", t, new Vector3(0f, 0.36f * k, 0.35f * k), new Vector3(0.3f * k, 0.12f * k, 0.18f * k), yellow);
                        var handle = Cyl("MopHandle", t, new Vector3(0.05f * k, 0.75f * k, 0.25f * k), new Vector3(0.03f * k, 0.65f * k, 0.03f * k), alu);
                        handle.transform.localRotation = Quaternion.Euler(-12f, 0f, 8f);
                        Cyl("MopHead", t, new Vector3(0f, 0.2f * k, 0.36f * k), new Vector3(0.22f * k, 0.08f * k, 0.22f * k), Solid("Decor_MopCloth", new Color(0.85f, 0.85f, 0.8f), 0f, 0.1f));
                        break;
                    case 3:   // step ladder leaning on the wall
                        foreach (float x in new[] { -0.22f, 0.22f })
                        {
                            var rail = Cube("Rail", t, new Vector3(x * k, 0.95f * k, 0.28f * k), new Vector3(0.05f * k, 1.9f * k, 0.06f * k), alu);
                            rail.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f);
                        }
                        for (int i = 0; i < 6; i++)
                        {
                            float y = (0.25f + i * 0.3f) * k;
                            Cube("Rung", t, new Vector3(0f, y, 0.28f * k + (0.95f * k - y) * Mathf.Tan(9f * Mathf.Deg2Rad)), new Vector3(0.44f * k, 0.035f * k, 0.07f * k), alu);
                        }
                        break;
                    case 4:   // sacks piled on a pallet
                        {
                            float top = Pallet(t, t.TransformPoint(new Vector3(0f, 0f, 0.55f * k)), f.normal.x != 0f ? 90f : 0f, 1.1f * k, 0.9f * k, k);
                            for (int i = 0; i < 5; i++)
                                Sack(t, t.TransformPoint(new Vector3((i % 2 - 0.5f) * 0.42f * k, 0f, 0.55f * k)) + Vector3.up * (top - floorY + (i / 2) * 0.19f * k),
                                     i * 90f, i % 3 == 1, k);
                        }
                        break;
                    case 5:   // hand truck with boxes
                        foreach (float x in new[] { -0.2f, 0.2f })
                        {
                            Cube("Frame", t, new Vector3(x * k, 0.65f * k, 0.18f * k), new Vector3(0.035f * k, 1.25f * k, 0.035f * k), black);
                            Cyl("Wheel", t, new Vector3(x * 1.25f * k, 0.12f * k, 0.12f * k), new Vector3(0.24f * k, 0.03f * k, 0.24f * k), black, Quaternion.Euler(0f, 0f, 90f));
                        }
                        Cube("Nose", t, new Vector3(0f, 0.02f * k, 0.34f * k), new Vector3(0.44f * k, 0.02f * k, 0.3f * k), alu);
                        for (int i = 0; i < 2; i++)
                        {
                            var bx = OnFloor(t, manifest, "cardboard_box_01", "Box", t.TransformPoint(new Vector3(0f, 0.03f * k, 0.36f * k)) + Vector3.up * i * 0.32f * k, i * 15f, 0.3f * k);
                            if (bx != null) FitFootprint(bx, 0.42f * k, BoundsOf(bx).min.y);
                        }
                        break;
                    default:  // tall stack of boxes
                        {
                            float y = floorY;
                            for (int i = 0; i < 4; i++)
                            {
                                var bx = OnFloor(t, manifest, i % 2 == 0 ? "cardboard_box_01" : "plastic_crate_03", "Box", new Vector3(t.position.x, y, t.position.z) + f.normal * 0.4f * k, i * 23f, 0.36f * k);
                                if (bx == null) break;
                                FitFootprint(bx, 0.62f * k, y);
                                y = BoundsOf(bx).max.y;
                            }
                        }
                        break;
                }
                if (t.childCount == 0) { Object.DestroyImmediate(t.gameObject); continue; }
                if (KeepIfFree(t, g, f.wall.gameObject, k)) { used.Add((f, along)); extras++; kind++; }
                else kind++;
            }

        // ---------- 4. first-aid box on a wall, sign ----------
        bool aid = false, sign = false;
        foreach (var f in FacesOf(faces, "StorageArea"))
        {
            float sy = floorY + 2.45f * k;
            if (!sign && FreeSpot(f, 0f, 1.8f * k, 0.5f * k, sy, f.wall))
            {
                WallSign(g, "StorageSign", f, 0f, sy, 1.8f * k, 0.5f * k, "STORAGE  倉庫", 80, new Color(0.08f, 0.08f, 0.09f), new Color(1f, 0.78f, 0.25f), k);
                sign = true;
            }
            if (!aid)
                foreach (float along in AlongSpots(f, 0.8f * k, 0.5f * k))
                {
                    float ay = floorY + 1.5f * k;
                    if (!FreeSpot(f, along, 0.45f * k, 0.4f * k, ay, f.wall)) continue;
                    var box = OnFloor(g, manifest, "medical_box", "FirstAidBox", new Vector3(f.center.x, ay - 0.18f * k, f.center.z) + f.along * along + f.normal * 0.15f * k, 0f, 0.36f * k);
                    if (box == null) break;
                    box.transform.rotation = Quaternion.LookRotation(f.normal) * box.transform.rotation;
                    FitFootprint(box, 0.45f * k, ay - 0.18f * k);
                    PushToWall(box, f, 0.01f * k);
                    aid = true;
                    break;
                }
            if (sign && aid) break;
        }
        log.Add($"倉庫：貨架 {shelves} 座（紙箱、塑膠箱、罐頭、乾糧、清潔劑）、中間棧板貨物 {islands} 堆（紙箱／塑膠箱／米袋麵粉袋／瓶裝水）、"
              + $"靠牆的冷凍櫃、油桶、拖把水桶、梯子、推車等 {extras} 組{(aid ? "、急救箱" : "")}{(sign ? "、門牌" : "")}");
    }

    // ============================== toilets ==============================

    static void Toilets(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float k,
                        Dictionary<string, ModelEntry> manifest, List<(WallFace face, float along)> used, Material black, Material brass, List<string> log)
    {
        if (!zones.ContainsKey("BathroomArea")) return;
        var g = Child(root, "Toilets");
        var ceramic = Solid("Decor_Ceramic", new Color(0.96f, 0.96f, 0.95f), 0f, 0.88f);
        var stone = Solid("Decor_VanityTop", new Color(0.88f, 0.86f, 0.82f), 0f, 0.8f);
        var oak = Solid("Decor_Oak", new Color(0.62f, 0.42f, 0.25f), 0f, 0.45f);
        var panel = Solid("Decor_StallPanel", new Color(0.16f, 0.27f, 0.24f), 0.1f, 0.55f);
        var chrome = Solid("Decor_Chrome", new Color(0.85f, 0.86f, 0.88f), 1f, 0.9f);
        string vanityLog = "沒有", stallLog = "沒有";

        // ---------- vanity under the mirror ----------
        Transform mirror = root.Find("WallArt/Mirror_BathroomArea");
        WallFace mirrorFace = null;
        if (mirror != null)
        {
            Vector3 n = -mirror.forward; n.y = 0f; n.Normalize();
            foreach (var f in faces)
                if (f.zone == "BathroomArea" && Vector3.Dot(f.normal, n) > 0.9f &&
                    Mathf.Abs(Vector3.Dot(mirror.position - f.center, f.normal)) < 0.3f * k &&
                    Mathf.Abs(Vector3.Dot(mirror.position - f.center, f.along)) < f.length * 0.5f) { mirrorFace = f; break; }
        }
        if (mirrorFace != null)
        {
            var f = mirrorFace;
            float mAlong = Vector3.Dot(mirror.position - f.center, f.along);
            foreach (int basins in new[] { 2, 1 })
            {
                float W = basins == 2 ? 1.6f * k : 0.9f * k, D = 0.52f * k, H = 0.85f * k;
                Vector3 baseP = new Vector3(f.center.x, floorY, f.center.z) + f.along * mAlong + f.normal * (D * 0.5f + 0.01f * k);
                var rot = Quaternion.LookRotation(f.normal);
                var area = new Bounds(baseP + Vector3.up * H * 0.5f, Vector3.zero);
                area.Encapsulate(baseP + rot * new Vector3(W * 0.5f, H, D * 0.5f));
                area.Encapsulate(baseP + rot * new Vector3(-W * 0.5f, 0f, -D * 0.5f));
                if (Mathf.Abs(mAlong) + W * 0.5f > f.length * 0.5f || Blocked(area, f.wall.gameObject, k) || NearAvoid(area, 0.9f * k)) continue;

                var v = Child(g, "Vanity");
                v.position = new Vector3(f.center.x, floorY, f.center.z) + f.along * mAlong;
                v.rotation = rot;   // local x along the wall, +z into the room
                Cube("Cabinet", v, new Vector3(0f, H * 0.47f, D * 0.5f), new Vector3(W, H * 0.94f, D - 0.04f * k), oak);
                Cube("Plinth", v, new Vector3(0f, 0.04f * k, D * 0.5f), new Vector3(W - 0.04f * k, 0.08f * k, D - 0.08f * k), black);
                Cube("Top", v, new Vector3(0f, H - 0.02f * k, D * 0.5f + 0.01f * k), new Vector3(W + 0.04f * k, 0.04f * k, D + 0.02f * k), stone);
                var basinMesh = Team12MeshKit.Lathe("Decor_Basin", ProfileOf(0f, 0f, 0.07f, 0f, 0.17f, 0.09f, 0.185f, 0.13f, 0.172f, 0.13f, 0.08f, 0.03f, 0f, 0.025f), 36);
                for (int i = 0; i < basins; i++)
                {
                    float x = basins == 2 ? (i == 0 ? -0.4f : 0.4f) * k : 0f;
                    Team12MeshKit.Place("Basin", v, basinMesh, ceramic, new Vector3(x, H, 0.3f * k), k);
                    Cyl("Tap", v, new Vector3(x, H + 0.13f * k, 0.07f * k), new Vector3(0.03f * k, 0.13f * k, 0.03f * k), brass);
                    Cyl("Spout", v, new Vector3(x, H + 0.25f * k, 0.13f * k), new Vector3(0.022f * k, 0.07f * k, 0.022f * k), brass, Quaternion.Euler(90f, 0f, 0f));
                    Cyl("Soap", v, new Vector3(x + 0.2f * k, H + 0.08f * k, 0.12f * k), new Vector3(0.06f * k, 0.06f * k, 0.06f * k), black);
                }
                // Cabinet doors (thin lines) and brass knobs.
                for (int i = 0; i < basins * 2; i++)
                {
                    float x = -W * 0.5f + W * (i + 0.5f) / (basins * 2);
                    Cube("Door", v, new Vector3(x, H * 0.5f, D - 0.02f * k), new Vector3(W / (basins * 2) - 0.02f * k, H * 0.72f, 0.01f * k), oak);
                    Cyl("Knob", v, new Vector3(x + (i % 2 == 0 ? 1f : -1f) * W * 0.18f / basins, H * 0.62f, D - 0.005f * k), new Vector3(0.03f * k, 0.01f * k, 0.03f * k), brass, Quaternion.Euler(90f, 0f, 0f));
                }
                var duck = Model(manifest, "rubber_duck_toy");
                if (duck != null)
                {
                    var d = Instance(duck, v);
                    d.name = "RubberDuck";
                    d.transform.position = v.TransformPoint(new Vector3(W * 0.5f - 0.12f * k, H, 0.35f * k));
                    d.transform.rotation = Quaternion.LookRotation(f.normal + f.along * 0.5f) * d.transform.rotation;
                    FitHeight(d, 0.1f * k);
                    PlaceBottomAt(d, floorY + H);
                    ApplyMaterials(d, manifest, "rubber_duck_toy");
                }
                AddBlocker(g, area);

                // Bin at one end, hand dryer on the wall at the other.
                Vector3 binP = v.TransformPoint(new Vector3(W * 0.5f + 0.3f * k, 0f, 0.28f * k));
                if (FreeFloor(binP, 0.2f * k, 0.6f * k, k))
                {
                    var bin = OnFloor(g, manifest, "metal_trash_can", "Bin", binP, 0f, 0.55f * k);
                    if (bin != null) AddBlocker(g, BoundsOf(bin));
                }
                float dryAlong = mAlong - (W * 0.5f + 0.4f * k) * Mathf.Sign(Vector3.Dot(rot * Vector3.right, f.along));
                if (FreeSpot(f, dryAlong, 0.32f * k, 0.3f * k, floorY + 1.25f * k, f.wall))
                {
                    var dryer = Child(g, "HandDryer");
                    dryer.position = new Vector3(f.center.x, floorY + 1.25f * k, f.center.z) + f.along * dryAlong + f.normal * 0.1f * k;
                    dryer.rotation = rot;
                    Cube("Body", dryer, Vector3.zero, new Vector3(0.3f * k, 0.28f * k, 0.18f * k), chrome);
                    Cube("Nozzle", dryer, new Vector3(0f, -0.16f * k, 0.02f * k), new Vector3(0.12f * k, 0.05f * k, 0.1f * k), black);
                    Cube("Light", dryer, new Vector3(0f, 0.08f * k, 0.091f * k), new Vector3(0.05f * k, 0.02f * k, 0.002f * k), Glow("Decor_DryerLight", new Color(0.3f, 0.9f, 0.5f), 2f));
                }
                vanityLog = $"{basins} 個洗手台";
                break;
            }
        }

        // ---------- toilet stalls along another wall ----------
        float sw = 1.0f * k, sd = 1.45f * k, ph = 1.8f * k, gap = 0.14f * k;
        var bowlMesh = Team12MeshKit.Lathe("Decor_ToiletBowl", ProfileOf(0f, 0f, 0.12f, 0f, 0.13f, 0.14f, 0.185f, 0.34f, 0.19f, 0.39f, 0.165f, 0.40f, 0.08f, 0.22f, 0f, 0.2f), 36);
        var seatMesh = Team12MeshKit.Torus("Decor_ToiletSeat", 0.16f, 0.022f, 36, 10);
        bool built = false;
        WallFace stallFace = null;
        foreach (var f in FacesOf(faces, "BathroomArea"))
        {
            if (built) break;
            if (mirrorFace != null && f.wall == mirrorFace.wall && f.normal == mirrorFace.normal) continue;
            for (int n = 3; n >= 1 && !built; n--)
            {
                float rowW = n * sw;
                if (rowW > f.length - 0.2f * k) continue;
                foreach (float along in new[] { 0f, (f.length - rowW) * 0.5f - 0.1f * k, -((f.length - rowW) * 0.5f - 0.1f * k) })
                {
                    var rot = Quaternion.LookRotation(f.normal);
                    Vector3 o = new Vector3(f.center.x, floorY, f.center.z) + f.along * along;
                    var area = new Bounds(o, Vector3.zero);
                    area.Encapsulate(o + rot * new Vector3(rowW * 0.5f, ph + gap, sd));
                    area.Encapsulate(o + rot * new Vector3(-rowW * 0.5f, 0f, 0.02f * k));
                    if (Blocked(area, f.wall.gameObject, k) || NearAvoid(area, 1.0f * k)) continue;
                    // Room in front to walk in.
                    var front = new Bounds(o + rot * new Vector3(0f, 1f * k, sd + 0.6f * k), Vector3.zero);
                    front.Encapsulate(o + rot * new Vector3(rowW * 0.5f, 0.2f * k, sd + 0.1f * k));
                    front.Encapsulate(o + rot * new Vector3(-rowW * 0.5f, 1.8f * k, sd + 1.1f * k));
                    if (Blocked(front, null, k)) continue;

                    var row = Child(g, "Stalls");
                    row.position = o; row.rotation = rot;
                    for (int i = 0; i <= n; i++)
                    {
                        float x = -rowW * 0.5f + i * sw;
                        Cube("Partition", row, new Vector3(x, gap + ph * 0.5f, sd * 0.5f), new Vector3(0.03f * k, ph, sd), panel);
                        Cube("Foot", row, new Vector3(x, gap * 0.5f, sd - 0.05f * k), new Vector3(0.04f * k, gap, 0.04f * k), chrome);
                    }
                    Cube("HeadRail", row, new Vector3(0f, gap + ph + 0.02f * k, sd), new Vector3(rowW + 0.03f * k, 0.04f * k, 0.05f * k), chrome);
                    for (int i = 0; i < n; i++)
                    {
                        float left = -rowW * 0.5f + i * sw, cx = left + sw * 0.5f;
                        // Door hinged at the left post, swung open into the stall.
                        var hinge = Child(row, "DoorHinge");
                        hinge.localPosition = new Vector3(left + 0.025f * k, 0f, sd);
                        hinge.localRotation = Quaternion.Euler(0f, 75f + i * 8f, 0f);
                        float dw = sw - 0.06f * k;
                        Cube("Door", hinge, new Vector3(dw * 0.5f, gap + ph * 0.5f, 0f), new Vector3(dw, ph - 0.05f * k, 0.03f * k), panel);
                        Cube("Lock", hinge, new Vector3(dw - 0.06f * k, gap + ph * 0.5f, 0.025f * k), new Vector3(0.05f * k, 0.05f * k, 0.02f * k), chrome);
                        Cube("Indicator", hinge, new Vector3(dw - 0.06f * k, gap + ph * 0.5f + 0.06f * k, 0.025f * k), new Vector3(0.04f * k, 0.02f * k, 0.022f * k),
                             Glow("Decor_VacantGreen", new Color(0.2f, 0.85f, 0.35f), 1.5f));

                        // Toilet: tank against the wall, bowl in front, seat, lid up.
                        var wc = Child(row, "Toilet");
                        wc.localPosition = new Vector3(cx, 0f, 0f);
                        Cube("Tank", wc, new Vector3(0f, 0.62f * k, 0.11f * k), new Vector3(0.42f * k, 0.4f * k, 0.18f * k), ceramic);
                        Cube("TankLid", wc, new Vector3(0f, 0.835f * k, 0.11f * k), new Vector3(0.45f * k, 0.03f * k, 0.2f * k), ceramic);
                        Cyl("Flush", wc, new Vector3(0f, 0.855f * k, 0.11f * k), new Vector3(0.05f * k, 0.008f * k, 0.05f * k), chrome);
                        var bowl = Team12MeshKit.Place("Bowl", wc, bowlMesh, ceramic, new Vector3(0f, 0f, 0.42f * k), k);
                        bowl.transform.localScale = new Vector3(k, k, 1.25f * k);
                        var seat = Team12MeshKit.Place("Seat", wc, seatMesh, ceramic, new Vector3(0f, 0.415f * k, 0.43f * k), k);
                        seat.transform.localScale = new Vector3(k, k, 1.2f * k);
                        var lid = Cube("Lid", wc, new Vector3(0f, 0.6f * k, 0.22f * k), new Vector3(0.36f * k, 0.4f * k, 0.025f * k), ceramic);
                        lid.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                        // Paper roll on the partition.
                        Cyl("Paper", row, new Vector3(left + 0.08f * k, 0.72f * k, 0.62f * k), new Vector3(0.11f * k, 0.05f * k, 0.11f * k), ceramic, Quaternion.Euler(0f, 0f, 90f));
                        Cube("PaperHolder", row, new Vector3(left + 0.03f * k, 0.78f * k, 0.62f * k), new Vector3(0.03f * k, 0.03f * k, 0.16f * k), chrome);
                        AddBlocker(g, BoundsOf(wc.gameObject));
                    }
                    // Partitions can't be walked through.
                    foreach (Transform c in row)
                        if (c.name == "Partition") AddBlocker(g, c.GetComponent<Renderer>().bounds);
                    var plunger = Model(manifest, "plunger");
                    if (plunger != null)
                    {
                        var pl = Instance(plunger, row);
                        pl.name = "Plunger";
                        pl.transform.position = row.TransformPoint(new Vector3(-rowW * 0.5f + 0.2f * k, 0f, 0.15f * k));
                        FitHeight(pl, 0.45f * k);
                        PlaceBottomAt(pl, floorY);
                        ApplyMaterials(pl, manifest, "plunger");
                    }
                    float sy = floorY + gap + ph + 0.45f * k;
                    if (FreeSpot(f, along, 1.2f * k, 0.36f * k, sy, f.wall))
                        WallSign(g, "ToiletSign", f, along, sy, 1.2f * k, 0.36f * k, "TOILET  廁所", 60, new Color(0.08f, 0.08f, 0.09f), new Color(0.95f, 0.95f, 0.92f), k);
                    used.Add((f, along));
                    stallLog = $"{n} 間";
                    stallFace = f;
                    built = true;
                    break;
                }
            }
        }
        string more = ToiletExtras(g, faces, zones["BathroomArea"], floorY, k, manifest, mirror, mirrorFace, stallFace, used);
        log.Add($"廁所：洗手台（{vanityLog}，鏡子下方，含垃圾桶、烘手機、小黃鴨）、馬桶隔間 {stallLog}、門牌{more}");
    }

    /// <summary>
    /// More for the toilets: white tiles on the lower walls with a black trim, urinals with dividers,
    /// lights either side of the mirror, a paper towel box, plants in the corners, small framed posters.
    /// </summary>
    static string ToiletExtras(Transform g, List<WallFace> faces, Bounds zb, float floorY, float k, Dictionary<string, ModelEntry> manifest,
                               Transform mirror, WallFace mirrorFace, WallFace stallFace, List<(WallFace face, float along)> used)
    {
        var parts = new List<string>();
        var ceramic = Solid("Decor_Ceramic", new Color(0.96f, 0.96f, 0.95f), 0f, 0.88f);
        var chrome = Solid("Decor_Chrome", new Color(0.85f, 0.86f, 0.88f), 1f, 0.9f);
        var black = Solid("Decor_MatteBlack", new Color(0.06f, 0.06f, 0.065f), 0.35f, 0.45f);
        var tileTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PH}/Surfaces/long_white_tiles_albedo.jpg");
        var tile = Tri("Decor_BathTile", tileTex, new Color(0.86f, 0.94f, 0.95f), 1.4f * k, 0.8f);
        var bathFaces = FacesOf(faces, "BathroomArea");

        // ---------- tiles up to 1.25 m on every wall, clipped to the toilets ----------
        int tiled = 0;
        float tileH = 1.25f * k;
        foreach (var f in bathFaces)
        {
            bool alongX = Mathf.Abs(f.along.x) > 0.5f;
            float c0 = alongX ? f.center.x : f.center.z;
            float lo = Mathf.Max(c0 - f.length * 0.5f, alongX ? zb.min.x : zb.min.z);
            float hi = Mathf.Min(c0 + f.length * 0.5f, alongX ? zb.max.x : zb.max.z);
            if (hi - lo < 0.3f * k) continue;
            float mid = (lo + hi) * 0.5f - c0;
            Vector3 basePos = f.center + f.along * mid + f.normal * 0.008f * k;
            var panel = Prim(PrimitiveType.Cube, "WallTiles", g, new Vector3(basePos.x, floorY + tileH * 0.5f, basePos.z),
                             Vector3.one, tile);
            panel.transform.rotation = Quaternion.LookRotation(f.normal);
            panel.transform.localScale = new Vector3(hi - lo, tileH, 0.016f * k);
            var trim = Prim(PrimitiveType.Cube, "TileTrim", g, new Vector3(basePos.x, floorY + tileH + 0.015f * k, basePos.z) + f.normal * 0.006f * k,
                            Vector3.one, black);
            trim.transform.rotation = panel.transform.rotation;
            trim.transform.localScale = new Vector3(hi - lo, 0.03f * k, 0.028f * k);
            tiled++;
        }
        if (tiled > 0) parts.Add($"牆面白磁磚 {tiled} 面");

        // ---------- lights either side of the mirror ----------
        if (mirror != null && mirrorFace != null)
        {
            var faceQ = mirror.Find("Face");
            float mw = faceQ != null ? faceQ.localScale.x : 1.3f * k;
            float mAlong = Vector3.Dot(mirror.position - mirrorFace.center, mirrorFace.along);
            int lamps = 0;
            foreach (float s in new[] { -1f, 1f })
            {
                float a = mAlong + s * (mw * 0.5f + 0.18f * k);
                if (!FreeSpot(mirrorFace, a, 0.1f * k, 0.5f * k, mirror.position.y, mirrorFace.wall)) continue;
                var l = Child(g, "MirrorLight");
                l.position = new Vector3(mirrorFace.center.x, mirror.position.y, mirrorFace.center.z) + mirrorFace.along * a + mirrorFace.normal * 0.04f * k;
                l.rotation = Quaternion.LookRotation(mirrorFace.normal);
                Cube("Plate", l, new Vector3(0f, 0f, -0.02f * k), new Vector3(0.08f * k, 0.55f * k, 0.02f * k), chrome);
                Cyl("Tube", l, new Vector3(0f, 0f, 0.02f * k), new Vector3(0.06f * k, 0.24f * k, 0.06f * k), Glow("Decor_VanityTube", new Color(1f, 0.92f, 0.8f), 2.2f));
                lamps++;
            }
            if (lamps > 0)
            {
                AddPoint(g, "VanityLight", mirror.position + mirrorFace.normal * 0.7f * k, 3f * k, 1.0f, new Color(1f, 0.9f, 0.78f));
                parts.Add("鏡子兩側燈");
            }
            // Paper towel box beside the mirror, above the bin side.
            float pa = mAlong + (mw * 0.5f + 0.55f * k);
            float py = floorY + 1.45f * k;
            if (FreeSpot(mirrorFace, pa, 0.32f * k, 0.4f * k, py, mirrorFace.wall))
            {
                var box = Child(g, "PaperTowels");
                box.position = new Vector3(mirrorFace.center.x, py, mirrorFace.center.z) + mirrorFace.along * pa + mirrorFace.normal * 0.07f * k;
                box.rotation = Quaternion.LookRotation(mirrorFace.normal);
                Cube("Body", box, Vector3.zero, new Vector3(0.3f * k, 0.38f * k, 0.12f * k), chrome);
                Cube("Slot", box, new Vector3(0f, -0.17f * k, 0.03f * k), new Vector3(0.22f * k, 0.03f * k, 0.07f * k), ceramic);
                parts.Add("擦手紙");
            }
        }

        // ---------- urinals with dividers on a free wall ----------
        int urinals = 0;
        foreach (var f in bathFaces)
        {
            if (urinals > 0) break;
            if (mirrorFace != null && f.wall == mirrorFace.wall && f.normal == mirrorFace.normal) continue;
            if (stallFace != null && f.wall == stallFace.wall && f.normal == stallFace.normal) continue;
            for (int n = 3; n >= 2 && urinals == 0; n--)
            {
                float rowW = n * 0.75f * k;
                if (rowW > f.length - 0.3f * k) continue;
                foreach (float along in new[] { 0f, (f.length - rowW) * 0.5f - 0.15f * k, -((f.length - rowW) * 0.5f - 0.15f * k) })
                {
                    var rot = Quaternion.LookRotation(f.normal);
                    Vector3 o = new Vector3(f.center.x, floorY, f.center.z) + f.along * along;
                    var area = new Bounds(o + Vector3.up * 0.9f * k, Vector3.zero);
                    area.Encapsulate(o + rot * new Vector3(rowW * 0.5f, 1.7f * k, 1.2f * k));
                    area.Encapsulate(o + rot * new Vector3(-rowW * 0.5f, 0.1f * k, 0.02f * k));
                    if (Blocked(area, f.wall.gameObject, k) || NearAvoid(area, 1.0f * k)) continue;
                    var row = Child(g, "Urinals");
                    row.position = o; row.rotation = rot;
                    for (int i = 0; i < n; i++)
                    {
                        float x = (-rowW * 0.5f) + (i + 0.5f) * 0.75f * k;
                        Cube("Back", row, new Vector3(x, 0.78f * k, 0.04f * k), new Vector3(0.36f * k, 0.66f * k, 0.06f * k), ceramic);
                        var bowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.DestroyImmediate(bowl.GetComponent<Collider>());
                        bowl.name = "Bowl"; bowl.transform.SetParent(row, false);
                        bowl.transform.localPosition = new Vector3(x, 0.66f * k, 0.15f * k);
                        bowl.transform.localScale = new Vector3(0.38f, 0.55f, 0.3f) * k;
                        bowl.GetComponent<Renderer>().sharedMaterial = ceramic;
                        Cyl("FlushPipe", row, new Vector3(x, 1.25f * k, 0.05f * k), new Vector3(0.03f * k, 0.15f * k, 0.03f * k), chrome);
                        Cube("FlushValve", row, new Vector3(x, 1.4f * k, 0.06f * k), new Vector3(0.08f * k, 0.06f * k, 0.06f * k), chrome);
                        if (i > 0)
                            Cube("Divider", row, new Vector3(-rowW * 0.5f + i * 0.75f * k, 0.95f * k, 0.24f * k), new Vector3(0.025f * k, 0.85f * k, 0.46f * k),
                                 Solid("Decor_StallPanel", new Color(0.16f, 0.27f, 0.24f), 0.1f, 0.55f));
                    }
                    AddBlocker(g, BoundsOf(row.gameObject));
                    used.Add((f, along));
                    urinals = n;
                    break;
                }
            }
        }
        if (urinals > 0) parts.Add($"小便斗 {urinals} 個");

        // ---------- plants in the corners ----------
        int plants = 0;
        float inset = 0.45f * k;
        foreach (var c in new[] { new Vector3(zb.min.x + inset, floorY, zb.min.z + inset), new Vector3(zb.max.x - inset, floorY, zb.min.z + inset),
                                  new Vector3(zb.min.x + inset, floorY, zb.max.z - inset), new Vector3(zb.max.x - inset, floorY, zb.max.z - inset) })
        {
            if (plants >= 2) break;
            if (!FreeFloor(c, 0.35f * k, 1.1f * k, k) || NearAvoid(new Bounds(c, new Vector3(0.6f * k, 0.1f, 0.6f * k)), 1.0f * k)) continue;
            var pl = OnFloor(g, manifest, "potted_plant_04", "Plant", c, plants * 80f, 1.0f * k);
            if (pl == null) break;
            FitFootprint(pl, 0.7f * k, floorY);
            var pb = BoundsOf(pl);
            AddBlocker(g, pb, 0.55f);
            plants++;
        }
        if (plants > 0) parts.Add($"盆栽 {plants} 盆");

        // ---------- small framed cat posters ----------
        var posters = new List<Texture2D>();
        for (int i = 1; i <= 6; i++)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PosterDir}/cat_poster_{i}.png");
            if (tex != null) posters.Add(tex);
        }
        int hung = 0;
        if (posters.Count > 0)
            foreach (var f in bathFaces)
                foreach (float along in AlongSpots(f, 1.0f * k, 0.5f * k))
                {
                    if (hung >= 3) break;
                    if (UsedNear(used, f, along, 1.3f * k)) continue;
                    float py = floorY + 1.75f * k;
                    if (!FreeSpot(f, along, 0.6f * k, 0.8f * k, py, f.wall)) continue;
                    Framed(g, "ToiletPoster", f, along, 0.6f * k, 0.8f * k, py, PosterMat(posters[(hung + 3) % posters.Count]), black, k);
                    used.Add((f, along));
                    hung++;
                }
        if (hung > 0) parts.Add($"貓咪小海報 {hung} 幅");
        return parts.Count > 0 ? "、" + string.Join("、", parts) : "";
    }

    // ============================== VIP lounge ==============================

    /// <summary>
    /// Sofa lounge in the most open part of the VIP area: every wall spot is tried, the lounge needs a
    /// free 3.2 x 3.0 m patch in front of the wall, and the spot with the most room around it wins
    /// (away from the VIP tables and the bulb cluster's tables).
    /// </summary>
    static void VipLounge(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float k,
                          Dictionary<string, ModelEntry> manifest, List<(WallFace face, float along)> used, Material black, Material brass, List<string> log)
    {
        if (!zones.TryGetValue("VIPArea", out var vb)) return;
        var g = Child(root, "VIPLounge");
        string sofaLog = "沒有空位", extra = "";
        var rugMat = Solid("Decor_VipRug", new Color(0.42f, 0.09f, 0.12f), 0f, 0.1f);

        Bounds Patch(WallFace f, float along, float w, float d, float grow)
        {
            Vector3 o = new Vector3(f.center.x, floorY, f.center.z) + f.along * along;
            var b = new Bounds(o + f.normal * (d * 0.5f + 0.02f * k) + Vector3.up * 0.9f * k, Vector3.zero);
            Vector3 half = f.along * (w * 0.5f + grow) + f.normal * (d * 0.5f + grow);
            b.Encapsulate(b.center + new Vector3(Mathf.Abs(half.x), 0.85f * k, Mathf.Abs(half.z)));
            b.Encapsulate(b.center - new Vector3(Mathf.Abs(half.x), 0.85f * k, Mathf.Abs(half.z)));
            return b;
        }

        WallFace bestF = null; float bestAlong = 0f, bestScore = -1f; bool full = true;
        foreach (bool wantFull in new[] { true, false })
        {
            float w = wantFull ? 3.2f * k : 2.6f * k, d = wantFull ? 3.0f * k : 1.2f * k;
            foreach (var f in FacesOf(faces, "VIPArea"))
                foreach (float along in AlongSpots(f, 0.4f * k, w * 0.5f))
                {
                    if (UsedNear(used, f, along, 1.6f * k)) continue;
                    var patch = Patch(f, along, w, d, 0f);
                    if (Blocked(patch, f.wall.gameObject, k) || NearAvoid(patch, 0.8f * k)) continue;
                    // How much free room around it (grow the patch until it touches something).
                    float score = 0f;
                    for (float m = 0.25f * k; m <= 2.5f * k; m += 0.25f * k)
                    {
                        if (Blocked(Patch(f, along, w, d, m), f.wall.gameObject, k)) break;
                        score = m;
                    }
                    if (score > bestScore) { bestScore = score; bestF = f; bestAlong = along; }
                }
            if (bestF != null) { full = wantFull; break; }
        }

        if (bestF != null)
        {
            var f = bestF; float along = bestAlong;
            var sofa = AgainstWall(g, manifest, "sofa_02", "Sofa", f, along, floorY, 0.85f * k, k, seat: true, maxDepth: 0.95f * k,
                                    flip: true);   // sofa_02's rolled arms are as high as its back, so the test turns it to face the wall
            if (sofa != null)
            {
                var sb = BoundsOf(sofa);
                float half = Mathf.Abs(Vector3.Dot(sb.extents, f.along));
                if (half > 1.15f * k) { sofa.transform.localScale *= 1.15f * k / half; PlaceBottomAt(sofa, floorY); PushToWall(sofa, f, 0.03f * k); sb = BoundsOf(sofa); half = 1.15f * k; }
                AddBlocker(g, sb, 0.95f);
                used.Add((f, along));
                sofaLog = "沙發";

                int tables = 0;
                foreach (float s in new[] { -1f, 1f })
                {
                    var t = AgainstWall(g, manifest, "side_table_01", "SideTable", f, along + s * (half + 0.3f * k), floorY, 0.55f * k, k, maxDepth: 0.5f * k);
                    if (t == null) continue;
                    var tb = BoundsOf(t);
                    AddBlocker(g, tb);
                    tables++;
                    if (tables == 1)
                    {
                        var vase = OnFloor(g, manifest, "antique_ceramic_vase_01", "Vase", new Vector3(tb.center.x, tb.max.y, tb.center.z), 20f, 0.4f * k);
                        if (vase != null) FitFootprint(vase, 0.3f * k, tb.max.y);
                    }
                    else
                    {
                        // Brass table lamp with a warm shade.
                        var lamp = Child(g, "TableLamp");
                        lamp.position = new Vector3(tb.center.x, tb.max.y, tb.center.z);
                        Cyl("Base", lamp, new Vector3(0f, 0.015f * k, 0f), new Vector3(0.14f * k, 0.015f * k, 0.14f * k), brass);
                        Cyl("Stem", lamp, new Vector3(0f, 0.2f * k, 0f), new Vector3(0.02f * k, 0.18f * k, 0.02f * k), brass);
                        Cyl("Shade", lamp, new Vector3(0f, 0.42f * k, 0f), new Vector3(0.26f * k, 0.09f * k, 0.26f * k), Glow("Decor_LampShade", new Color(1f, 0.82f, 0.55f), 1.2f));
                        AddPoint(lamp, "LampLight", lamp.position + Vector3.up * 0.42f * k, 2.2f * k, 0.8f, new Color(1f, 0.75f, 0.45f));
                    }
                }
                if (tables > 0) sofaLog += $"＋邊桌 {tables} 張（花瓶、檯燈）";

                if (full)
                {
                    Vector3 mid = new Vector3(sb.center.x, floorY, sb.center.z) + f.normal * (Mathf.Abs(Vector3.Dot(sb.extents, f.normal)) + 0.85f * k);
                    // Low coffee table on the rug, two armchairs facing the sofa.
                    var ct = OnFloor(g, manifest, "side_table_01", "CoffeeTable", mid, 0f, 0.42f * k);
                    if (ct != null) { FitFootprint(ct, 0.6f * k, floorY); AddBlocker(g, BoundsOf(ct)); }
                    int chairs = 0;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector3 cp = mid + f.normal * 0.95f * k + f.along * s * 0.6f * k;
                        var ch = OnFloor(g, manifest, "ArmChair_01", "ArmChair", cp, 0f, 0.85f * k);
                        if (ch == null) continue;
                        TurnBackTo(ch, f.normal);   // back to the room, facing the sofa
                        FitFootprint(ch, 0.85f * k, floorY);
                        var cb = BoundsOf(ch);
                        if (Blocked(cb, null, k) || NearAvoid(cb, 0.9f * k)) { Object.DestroyImmediate(ch); continue; }
                        AddBlocker(g, cb, 0.9f);
                        chairs++;
                    }
                    if (chairs > 0) sofaLog += $"＋單人沙發 {chairs} 張、茶几";
                    var rug = Cube("Rug", g, Vector3.zero, Vector3.one, rugMat);
                    rug.transform.position = mid + f.normal * 0.2f * k + Vector3.up * 0.006f * k;
                    rug.transform.rotation = Quaternion.LookRotation(f.normal);
                    rug.transform.localScale = new Vector3(2.6f * k, 0.012f * k, 2.2f * k);
                    var border = Cube("RugBorder", g, Vector3.zero, Vector3.one, Solid("Decor_VipRugBorder", new Color(0.8f, 0.62f, 0.3f), 0.2f, 0.3f));
                    border.transform.position = mid + f.normal * 0.2f * k + Vector3.up * 0.004f * k;
                    border.transform.rotation = rug.transform.rotation;
                    border.transform.localScale = new Vector3(2.75f * k, 0.008f * k, 2.35f * k);
                }

                float sy = floorY + 2.15f * k;
                if (FreeSpot(f, along, 1.8f * k, 0.45f * k, sy, f.wall))
                {
                    WallSign(g, "VipSign", f, along, sy, 1.8f * k, 0.45f * k, "VIP LOUNGE", 80, new Color(0.05f, 0.05f, 0.06f), new Color(1f, 0.8f, 0.35f), k);
                    AddPoint(g, "VipSignLight", new Vector3(f.center.x, sy, f.center.z) + f.along * along + f.normal * 0.6f * k, 2.5f * k, 1.1f, new Color(1f, 0.75f, 0.4f));
                }
            }
        }

        // Champagne tower, velvet ropes and a chandelier in the most open part of the floor.
        extra += VipCentrepiece(g, vb, floorY, k, brass);
        extra += VipWallSets(g, faces, floorY, k, manifest, used, brass);

        // Wine barrel (as a standing table) in a free corner.
        float inset = 0.6f * k;
        foreach (var p in new[] { new Vector3(vb.min.x + inset, floorY, vb.min.z + inset), new Vector3(vb.max.x - inset, floorY, vb.min.z + inset),
                                  new Vector3(vb.min.x + inset, floorY, vb.max.z - inset), new Vector3(vb.max.x - inset, floorY, vb.max.z - inset) })
        {
            if (!FreeFloor(p, 0.45f * k, 1.2f * k, k)) continue;
            if (NearAvoid(new Bounds(p, new Vector3(0.8f * k, 0.1f, 0.8f * k)), 1.1f * k)) continue;
            var barrel = OnFloor(g, manifest, "wine_barrel_01", "WineBarrel", p, 0f, 0.95f * k);
            if (barrel == null) break;
            FitFootprint(barrel, 0.75f * k, floorY);
            AddBlocker(g, BoundsOf(barrel));
            extra = "、酒桶";
            break;
        }
        log.Add($"VIP 區：{sofaLog}{(full && bestF != null ? "、紅地毯" : "")}、VIP LOUNGE 招牌{extra}（放在 VIP 區最空曠的牆邊）");
    }

    // ============================== VIP centrepiece ==============================

    /// <summary>
    /// In the most open part of the VIP floor: a marble pedestal table with a champagne tower and an
    /// ice bucket, a ring of brass posts with red velvet ropes, and a crystal chandelier above.
    /// </summary>
    static string VipCentrepiece(Transform g, Bounds vb, float floorY, float k, Material brass)
    {
        // Find the spot with the most room around it.
        Vector3 best = default; float bestR = 0f, bestD = float.MaxValue;
        float inset = 1.2f * k;
        for (float x = vb.min.x + inset; x <= vb.max.x - inset; x += 0.35f * k)
            for (float z = vb.min.z + inset; z <= vb.max.z - inset; z += 0.35f * k)
            {
                var p = new Vector3(x, floorY, z);
                foreach (float r in new[] { 2.3f, 1.9f, 1.5f, 1.2f })
                {
                    if (r * k < bestR) break;
                    if (!FreeFloor(p, r * k, 1.9f * k, k)) continue;
                    if (NearAvoid(new Bounds(p, new Vector3(1.6f * k, 0.1f, 1.6f * k)), 1.2f * k)) continue;
                    float d = (new Vector2(p.x - vb.center.x, p.z - vb.center.z)).sqrMagnitude;
                    if (r * k > bestR || d < bestD) { bestR = r * k; best = p; bestD = d; }
                    break;
                }
            }
        if (bestR <= 0f) return "";

        var c = Child(g, "Centrepiece");
        c.position = best;
        var marble = Solid("Decor_WhiteMarble", new Color(0.93f, 0.92f, 0.9f), 0f, 0.85f);
        var velvet = Solid("Decor_Velvet", new Color(0.55f, 0.05f, 0.1f), 0f, 0.25f);
        var bottleMat = Solid("Decor_ChampagneBottle", new Color(0.08f, 0.22f, 0.12f), 0.2f, 0.9f);
        var foil = Solid("Decor_GoldFoil", new Color(0.9f, 0.75f, 0.35f), 0.9f, 0.7f);

        // Pedestal table.
        float tableH = 0.78f * k, topR = 0.5f * k;
        Cyl("Base", c, new Vector3(0f, 0.03f * k, 0f), new Vector3(0.6f * k, 0.03f * k, 0.6f * k), brass);
        Cyl("Stem", c, new Vector3(0f, tableH * 0.5f, 0f), new Vector3(0.12f * k, tableH * 0.5f, 0.12f * k), brass);
        Cyl("Top", c, new Vector3(0f, tableH, 0f), new Vector3(topR * 2f, 0.025f * k, topR * 2f), marble);
        float top = tableH + 0.025f * k;

        // Champagne tower: 3 levels of glasses (9, 4, 1).
        var cupAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/TMI - Kitchen/Prefabs/champagne_cup.prefab");
        int glasses = 0;
        if (cupAsset != null)
        {
            float cupH = 0.17f * k, step = 0.105f * k, y = top;
            int[] sizes = { 3, 2, 1 };
            foreach (int n in sizes)
            {
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        var cup = Instance(cupAsset, c);
                        cup.name = "ChampagneGlass";
                        cup.transform.position = c.TransformPoint(new Vector3((i - (n - 1) * 0.5f) * step, 0f, (j - (n - 1) * 0.5f) * step));
                        FitHeight(cup, cupH);
                        PlaceBottomAt(cup, floorY + y);
                        glasses++;
                    }
                y += cupH * 0.92f;
            }
        }
        // Ice bucket with a bottle.
        var bucketMesh = Team12MeshKit.Lathe("Decor_IceBucket", ProfileOf(0f, 0f, 0.09f, 0f, 0.11f, 0.2f, 0.115f, 0.21f, 0.105f, 0.21f, 0.085f, 0.02f, 0f, 0.02f), 32);
        Team12MeshKit.Place("IceBucket", c, bucketMesh, brass, new Vector3(0.32f * k, top, 0.18f * k), k);
        var bottle = Child(c, "Champagne");
        bottle.localPosition = new Vector3(0.32f * k, top + 0.05f * k, 0.18f * k);
        bottle.localRotation = Quaternion.Euler(18f, 0f, -10f);
        Cyl("Body", bottle, new Vector3(0f, 0.14f * k, 0f), new Vector3(0.09f * k, 0.14f * k, 0.09f * k), bottleMat);
        Cyl("Neck", bottle, new Vector3(0f, 0.33f * k, 0f), new Vector3(0.035f * k, 0.06f * k, 0.035f * k), foil);

        // Brass posts with red velvet ropes in a ring (only when there is room for it).
        int posts = 0;
        if (bestR >= 1.9f * k)
        {
            float ring = 1.25f * k;
            int n = 8;
            var tops = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                if (i == n / 2) { tops.Add(Vector3.zero); continue; }   // gap: the way in
                float a = i * Mathf.PI * 2f / n;
                Vector3 lp = new Vector3(Mathf.Cos(a) * ring, 0f, Mathf.Sin(a) * ring);
                Cyl("PostBase", c, lp + Vector3.up * 0.02f * k, new Vector3(0.28f * k, 0.02f * k, 0.28f * k), brass);
                Cyl("Post", c, lp + Vector3.up * 0.48f * k, new Vector3(0.05f * k, 0.46f * k, 0.05f * k), brass);
                var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(knob.GetComponent<Collider>());
                knob.name = "PostTop"; knob.transform.SetParent(c, false);
                knob.transform.localPosition = lp + Vector3.up * 0.96f * k;
                knob.transform.localScale = Vector3.one * 0.08f * k;
                knob.GetComponent<Renderer>().sharedMaterial = brass;
                tops.Add(lp + Vector3.up * 0.88f * k);
                posts++;
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 a = tops[i], b = tops[(i + 1) % n];
                if (a == Vector3.zero || b == Vector3.zero) continue;
                Vector3 m = (a + b) * 0.5f - Vector3.up * 0.14f * k;   // the rope sags in the middle
                foreach (var (p, q) in new[] { (a, m), (m, b) })
                {
                    Vector3 d = q - p;
                    var seg = Cyl("Rope", c, (p + q) * 0.5f, new Vector3(0.035f * k, d.magnitude * 0.5f, 0.035f * k), velvet);
                    seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d);
                }
            }
            var ringBlock = new GameObject("Blocker", typeof(BoxCollider));
            ringBlock.transform.SetParent(g, false);
            ringBlock.transform.position = best + Vector3.up * 0.5f * k;
            ringBlock.GetComponent<BoxCollider>().size = new Vector3(ring * 1.6f, 1.0f * k, ring * 1.6f);
        }
        else
        {
            var tb = new GameObject("Blocker", typeof(BoxCollider));
            tb.transform.SetParent(g, false);
            tb.transform.position = best + Vector3.up * 0.5f * k;
            tb.GetComponent<BoxCollider>().size = new Vector3(topR * 2f, 1.0f * k, topR * 2f);
        }

        // Crystal chandelier above (left out of the map photo, like the ceiling).
        string chand = "";
        if (sCeilY > floorY + 2.6f * k)
        {
            var hang = Child(g, "Chandelier");
            hang.gameObject.AddComponent<HideFromMiniMap>();
            float y = Mathf.Max(floorY + 2.7f * k, sCeilY - 1.1f * k);
            hang.position = new Vector3(best.x, y, best.z);
            var crystal = Glow("Decor_Crystal", new Color(1f, 0.93f, 0.8f), 2.5f);
            var ringMesh = Team12MeshKit.Torus("Decor_ChandelierRing", 0.55f, 0.025f, 48, 8);
            Team12MeshKit.Place("Ring", hang, ringMesh, brass, Vector3.zero, k);
            Team12MeshKit.Place("RingSmall", hang, Team12MeshKit.Torus("Decor_ChandelierRingSmall", 0.3f, 0.02f, 36, 8), brass, Vector3.up * 0.25f * k, k);
            Cyl("Chain", hang, new Vector3(0f, (sCeilY - y) * 0.5f, 0f), new Vector3(0.02f * k, (sCeilY - y) * 0.5f, 0.02f * k), brass);
            for (int i = 0; i < 16; i++)
            {
                bool outer = i < 12;
                float a = (outer ? i / 12f : (i - 12) / 4f) * Mathf.PI * 2f;
                float r = (outer ? 0.55f : 0.3f) * k;
                var cr = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(cr.GetComponent<Collider>());
                cr.name = "Crystal"; cr.transform.SetParent(hang, false);
                cr.transform.localPosition = new Vector3(Mathf.Cos(a) * r, (outer ? -0.14f : 0.1f) * k, Mathf.Sin(a) * r);
                cr.transform.localScale = new Vector3(0.05f, 0.11f, 0.05f) * k;
                cr.GetComponent<Renderer>().sharedMaterial = crystal;
                cr.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Cyl("Wire", hang, new Vector3(Mathf.Cos(a) * r, (outer ? -0.05f : 0.18f) * k, Mathf.Sin(a) * r), new Vector3(0.005f * k, 0.05f * k, 0.005f * k), brass);
            }
            AddPoint(hang, "ChandelierLight", hang.position - Vector3.up * 0.2f * k, 5f * k, 1.4f, new Color(1f, 0.88f, 0.7f));
            chand = "、水晶吊燈";
        }
        return $"、中央香檳塔（{glasses} 個杯子、冰桶）{(posts > 0 ? "、紅絨繩圍欄" : "")}{chand}";
    }

    // ============================== VIP wall sets ==============================

    /// <summary>
    /// Fills the VIP area's free walls with upmarket pieces, taking turns: a lit wine display cabinet,
    /// a marble-and-brass console table with a vase and candlesticks, a cat statue on a marble column,
    /// and a tall plant. Each keeps a walkway clear in front of it.
    /// </summary>
    static string VipWallSets(Transform g, List<WallFace> faces, float floorY, float k, Dictionary<string, ModelEntry> manifest,
                              List<(WallFace face, float along)> used, Material brass)
    {
        var walnut = Solid("Decor_Walnut", new Color(0.3f, 0.18f, 0.1f), 0f, 0.55f);
        var marble = Solid("Decor_WhiteMarble", new Color(0.93f, 0.92f, 0.9f), 0f, 0.85f);
        var glass = GlassMat();
        var wineColors = new[] { new Color(0.25f, 0.03f, 0.06f), new Color(0.12f, 0.2f, 0.08f), new Color(0.55f, 0.45f, 0.15f) };
        var counts = new int[4];
        int kind = 0, sets = 0;
        foreach (var f in FacesOf(faces, "VIPArea"))
            foreach (float along in AlongSpots(f, 1.0f * k, 0.8f * k))
            {
                if (sets >= 7) break;
                if (UsedNear(used, f, along, 1.7f * k)) continue;
                // A walkway must stay free in front.
                var rot = Quaternion.LookRotation(f.normal);
                Vector3 o = new Vector3(f.center.x, floorY, f.center.z) + f.along * along;
                var front = new Bounds(o + rot * new Vector3(0f, 1.0f * k, 1.15f * k), Vector3.zero);
                front.Encapsulate(o + rot * new Vector3(0.75f * k, 0.15f * k, 0.6f * k));
                front.Encapsulate(o + rot * new Vector3(-0.75f * k, 1.8f * k, 1.7f * k));
                if (Blocked(front, null, k)) continue;

                bool placed = false;
                for (int attempt = 0; attempt < 4 && !placed; attempt++)
                {
                    int type = (kind + attempt) % 4;
                    var t = Child(g, "VipWallSet");
                    t.position = o; t.rotation = rot;   // +z into the room
                    switch (type)
                    {
                        case 0:   // wine display cabinet with glass door and warm light
                            {
                                float W = 1.1f * k, H = 2.0f * k, D = 0.42f * k;
                                Cube("Back", t, new Vector3(0f, H * 0.5f, 0.03f * k), new Vector3(W, H, 0.04f * k), walnut);
                                foreach (float s in new[] { -1f, 1f })
                                    Cube("Side", t, new Vector3(s * (W * 0.5f - 0.025f * k), H * 0.5f, D * 0.5f), new Vector3(0.05f * k, H, D), walnut);
                                Cube("Top", t, new Vector3(0f, H - 0.03f * k, D * 0.5f), new Vector3(W, 0.06f * k, D), walnut);
                                Cube("Plinth", t, new Vector3(0f, 0.06f * k, D * 0.5f), new Vector3(W, 0.12f * k, D), walnut);
                                Cube("Crown", t, new Vector3(0f, H + 0.02f * k, D * 0.5f + 0.02f * k), new Vector3(W + 0.08f * k, 0.04f * k, D + 0.04f * k), brass);
                                Cube("Glass", t, new Vector3(0f, H * 0.5f + 0.03f * k, D - 0.01f * k), new Vector3(W - 0.1f * k, H - 0.2f * k, 0.01f * k), glass);
                                Cube("Handle", t, new Vector3(W * 0.4f, H * 0.5f, D + 0.01f * k), new Vector3(0.02f * k, 0.35f * k, 0.02f * k), brass);
                                var glow = Glow("Decor_CabinetLight", new Color(1f, 0.8f, 0.5f), 2f);
                                for (int shelf = 0; shelf < 5; shelf++)
                                {
                                    float y = (0.25f + shelf * 0.36f) * k;
                                    Cube("Shelf", t, new Vector3(0f, y, D * 0.5f), new Vector3(W - 0.1f * k, 0.02f * k, D - 0.06f * k), walnut);
                                    Cube("LightStrip", t, new Vector3(0f, y + 0.33f * k, D * 0.8f), new Vector3(W - 0.14f * k, 0.01f * k, 0.015f * k), glow);
                                    for (int b = 0; b < 5; b++)
                                    {
                                        // Bottles lying with their bases to the front.
                                        float x = (-0.4f + b * 0.2f) * (W - 0.15f * k);
                                        var mat = Solid("Decor_Wine" + ((b + shelf) % 3), wineColors[(b + shelf) % 3], 0.2f, 0.9f);
                                        Cyl("Bottle", t, new Vector3(x, y + 0.05f * k, D * 0.45f), new Vector3(0.075f * k, 0.13f * k, 0.075f * k), mat, Quaternion.Euler(90f, 0f, 0f));
                                        Cyl("Neck", t, new Vector3(x, y + 0.05f * k, D * 0.45f - 0.17f * k), new Vector3(0.028f * k, 0.05f * k, 0.028f * k), mat, Quaternion.Euler(90f, 0f, 0f));
                                    }
                                }
                                AddPoint(t, "CabinetLight", t.TransformPoint(new Vector3(0f, H * 0.6f, D + 0.4f * k)), 2.2f * k, 0.7f, new Color(1f, 0.78f, 0.5f));
                            }
                            break;
                        case 1:   // console table: marble top, brass legs, vase and two candlesticks
                            {
                                float W = 1.4f * k, D = 0.42f * k, H = 0.85f * k;
                                Cube("Top", t, new Vector3(0f, H, D * 0.5f + 0.02f * k), new Vector3(W, 0.04f * k, D), marble);
                                Cube("Apron", t, new Vector3(0f, H - 0.06f * k, D * 0.5f + 0.02f * k), new Vector3(W - 0.06f * k, 0.08f * k, D - 0.06f * k), brass);
                                foreach (float sx in new[] { -1f, 1f })
                                    foreach (float sz in new[] { 0.1f, 0.9f })
                                        Cyl("Leg", t, new Vector3(sx * (W * 0.5f - 0.06f * k), H * 0.5f - 0.02f * k, D * sz + 0.02f * k), new Vector3(0.035f * k, H * 0.48f, 0.035f * k), brass);
                                Cube("Stretcher", t, new Vector3(0f, 0.12f * k, D * 0.5f + 0.02f * k), new Vector3(W - 0.12f * k, 0.02f * k, 0.03f * k), brass);
                                var vase = OnFloor(t, manifest, "antique_ceramic_vase_01", "Vase", t.TransformPoint(new Vector3(0f, H + 0.02f * k, D * 0.5f)), 0f, 0.5f * k);
                                if (vase != null) FitFootprint(vase, 0.32f * k, floorY + H + 0.02f * k);
                                var flame = Glow("Decor_CandleFlame", new Color(1f, 0.7f, 0.3f), 3f);
                                var wax = Solid("Decor_CandleWax", new Color(0.96f, 0.94f, 0.88f), 0f, 0.3f);
                                foreach (float sx in new[] { -1f, 1f })
                                {
                                    float x = sx * W * 0.33f;
                                    Cyl("CandleBase", t, new Vector3(x, H + 0.03f * k, D * 0.5f), new Vector3(0.1f * k, 0.01f * k, 0.1f * k), brass);
                                    Cyl("Candlestick", t, new Vector3(x, H + 0.15f * k, D * 0.5f), new Vector3(0.03f * k, 0.12f * k, 0.03f * k), brass);
                                    Cyl("Candle", t, new Vector3(x, H + 0.33f * k, D * 0.5f), new Vector3(0.035f * k, 0.07f * k, 0.035f * k), wax);
                                    var fl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                                    Object.DestroyImmediate(fl.GetComponent<Collider>());
                                    fl.name = "Flame"; fl.transform.SetParent(t, false);
                                    fl.transform.localPosition = new Vector3(x, H + 0.43f * k, D * 0.5f);
                                    fl.transform.localScale = new Vector3(0.025f, 0.05f, 0.025f) * k;
                                    fl.GetComponent<Renderer>().sharedMaterial = flame;
                                    fl.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                                }
                                AddPoint(t, "CandleLight", t.TransformPoint(new Vector3(0f, H + 0.5f * k, D + 0.3f * k)), 2f * k, 0.6f, new Color(1f, 0.7f, 0.4f));
                            }
                            break;
                        case 2:   // cat statue on a marble column
                            {
                                Cube("ColumnBase", t, new Vector3(0f, 0.05f * k, 0.35f * k), new Vector3(0.5f * k, 0.1f * k, 0.5f * k), marble);
                                Cyl("Column", t, new Vector3(0f, 0.55f * k, 0.35f * k), new Vector3(0.36f * k, 0.45f * k, 0.36f * k), marble);
                                Cube("ColumnTop", t, new Vector3(0f, 1.03f * k, 0.35f * k), new Vector3(0.5f * k, 0.06f * k, 0.5f * k), marble);
                                Cube("BrassBand", t, new Vector3(0f, 0.96f * k, 0.35f * k), new Vector3(0.4f * k, 0.03f * k, 0.4f * k), brass);
                                var cat = OnFloor(t, manifest, "concrete_cat_statue", "CatStatue", t.TransformPoint(new Vector3(0f, 1.06f * k, 0.35f * k)), 0f, 0.6f * k);
                                if (cat != null)
                                {
                                    cat.transform.rotation = Quaternion.Euler(0f, CatStatueFaceYaw, 0f) * Quaternion.LookRotation(f.normal) * cat.transform.rotation;
                                    FitFootprint(cat, 0.45f * k, floorY + 1.06f * k);
                                }
                                AddPoint(t, "Spotlight", t.TransformPoint(new Vector3(0f, 2.2f * k, 0.6f * k)), 2f * k, 0.8f, new Color(1f, 0.9f, 0.75f));
                            }
                            break;
                        default:  // tall plant in a brass planter
                            {
                                var pl = OnFloor(t, manifest, "potted_plant_02", "Plant", t.TransformPoint(new Vector3(0f, 0f, 0.45f * k)), along * 30f, 1.6f * k);
                                if (pl != null) FitFootprint(pl, 0.9f * k, floorY);
                            }
                            break;
                    }
                    if (t.childCount == 0) { Object.DestroyImmediate(t.gameObject); continue; }
                    if (KeepIfFree(t, g, f.wall.gameObject, k, 1.0f)) { placed = true; counts[type]++; }
                }
                kind++;
                if (placed) { used.Add((f, along)); sets++; }
            }
        var parts = new List<string>();
        if (counts[0] > 0) parts.Add($"紅酒展示櫃 {counts[0]}");
        if (counts[1] > 0) parts.Add($"大理石邊桌（花瓶、燭台）{counts[1]}");
        if (counts[2] > 0) parts.Add($"大理石柱貓雕像 {counts[2]}");
        if (counts[3] > 0) parts.Add($"大盆栽 {counts[3]}");
        return parts.Count > 0 ? "、靠牆擺設：" + string.Join("、", parts) : "";
    }

    // ============================== plates ==============================

    [MenuItem("Tools/Team12/Restyle Plates (nicer plates + food)")]
    static void RestylePlatesMenu()
    {
        float k = SceneScale();
        int n = 0;
        foreach (var item in Object.FindObjectsByType<HoldableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool food = item.name == "FoodPlate" || item.itemName == "餐點";
            bool empty = item.name == "DirtyPlate" || item.itemName == "空盤";
            if (!food && !empty) continue;
            Undo.RegisterFullObjectHierarchyUndo(item.gameObject, "Restyle plate");
            StylePlate(item.gameObject, food, k);
            n++;
        }
        if (n > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Team12", n > 0 ? $"盤子換好了（{n} 個）：白瓷盤＋深藍色盤緣；餐點是可頌和果醬，空盤上有刀叉和麵包屑。記得存場景。"
                                                   : "場景裡找不到餐點或空盤（先執行 Setup Fire Scenario）", "OK");
    }

    /// <summary>How much bigger than a real 26 cm dinner plate (easier to see in the hand and on the table).</summary>
    const float PlateSize = 1.45f;

    /// <summary>Scene scale: the player's eye height over 1.6 m (as the other tools measure it).</summary>
    static float SceneScale()
    {
        var staff = GameObject.Find("Staff");
        if (staff != null && staff.TryGetComponent<Collider>(out var sc) && staff.GetComponentInChildren<Camera>() is Camera cam)
            return Mathf.Clamp((cam.transform.position.y - sc.bounds.min.y) / 1.6f, 0.6f, 3f);
        return 1f;
    }

    /// <summary>
    /// Replaces a plate's look (keeps the object, its HoldableItem, Rigidbody and task links):
    /// a white ceramic dinner plate with a navy rim line; with food: two croissants and a little pot of jam;
    /// without: a knife and fork, crumbs and a smear of sauce. The box collider is fitted to the new plate.
    /// </summary>
    public static void StylePlate(GameObject go, bool withFood, float k)
    {
        k *= PlateSize;   // everything on the plate is sized from k, so this makes the whole plate bigger
        // Where the old plate sat: keep its middle and bottom.
        var oldRs = go.GetComponentsInChildren<Renderer>(true);
        Bounds ob = oldRs.Length > 0 ? Encapsulate(oldRs) : new Bounds(go.transform.position, Vector3.zero);

        // Remove the old look: renderers on the root, and child objects that only draw something.
        var prev = go.transform.Find("PlateLook");
        if (prev != null) Object.DestroyImmediate(prev.gameObject);
        foreach (var r in go.GetComponents<Renderer>()) Object.DestroyImmediate(r);
        foreach (var mf in go.GetComponents<MeshFilter>()) Object.DestroyImmediate(mf);
        var children = new List<GameObject>();
        foreach (Transform c in go.transform) children.Add(c.gameObject);
        foreach (var c in children)
            if (c.GetComponentInChildren<Renderer>(true) != null && c.GetComponentInChildren<MonoBehaviour>(true) == null) Object.DestroyImmediate(c);

        var look = new GameObject("PlateLook").transform;
        look.SetParent(go.transform, false);
        Vector3 ls = go.transform.lossyScale;
        look.localScale = new Vector3(1f / Mathf.Max(1e-5f, Mathf.Abs(ls.x)), 1f / Mathf.Max(1e-5f, Mathf.Abs(ls.y)), 1f / Mathf.Max(1e-5f, Mathf.Abs(ls.z)));
        look.position = new Vector3(ob.center.x, ob.min.y, ob.center.z);
        look.rotation = Quaternion.Euler(0f, go.transform.eulerAngles.y, 0f);

        var ceramic = Solid("Decor_PlateCeramic", new Color(0.97f, 0.96f, 0.93f), 0f, 0.9f);
        var navy = Solid("Decor_PlateRim", new Color(0.1f, 0.16f, 0.34f), 0f, 0.85f);
        // Dinner plate, 26 cm across: foot ring, well, sloping rim.
        var plateMesh = Team12MeshKit.Lathe("Decor_DinnerPlate", ProfileOf(
            0f, 0.004f, 0.055f, 0.004f, 0.058f, 0f, 0.066f, 0f, 0.07f, 0.006f, 0.1f, 0.013f, 0.127f, 0.021f, 0.131f, 0.025f,
            0.128f, 0.027f, 0.1f, 0.019f, 0.08f, 0.0125f, 0.072f, 0.0105f, 0f, 0.0105f), 48);
        var rimMesh = Team12MeshKit.Torus("Decor_PlateRimLine", 0.117f, 0.0018f, 48, 6);
        Team12MeshKit.Place("Plate", look, plateMesh, ceramic, Vector3.zero, k);
        Team12MeshKit.Place("RimLine", look, rimMesh, navy, new Vector3(0f, 0.0236f * k, 0f), k);
        float top = 0.0105f * k;   // the plate's well, local y

        if (withFood)
        {
            var manifest = LoadManifest();
            var croissant = Model(manifest, "croissant");
            for (int i = 0; i < 2; i++)
            {
                if (croissant == null) break;
                var c = Instance(croissant, look);
                c.name = "Croissant";
                c.transform.position = look.TransformPoint(new Vector3((i == 0 ? -0.028f : 0.03f) * k, 0f, (i == 0 ? 0.022f : -0.025f) * k));
                c.transform.rotation = Quaternion.Euler(0f, look.eulerAngles.y + (i == 0 ? 15f : 200f), 0f) * c.transform.rotation;
                var cb = BoundsOf(c);
                float len = Mathf.Max(cb.size.x, cb.size.z);
                if (len > 0.0001f) c.transform.localScale *= 0.12f * k / len;
                PlaceBottomAt(c, look.position.y + top);
                ApplyMaterials(c, manifest, "croissant");
            }
            if (croissant == null)   // no Poly Haven model: a simple golden bun
            {
                var bun = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(bun.GetComponent<Collider>());
                bun.name = "Bun"; bun.transform.SetParent(look, false);
                bun.transform.localPosition = new Vector3(0f, top + 0.025f * k, 0f);
                bun.transform.localScale = new Vector3(0.12f, 0.05f, 0.09f) * k;
                bun.GetComponent<Renderer>().sharedMaterial = Solid("Decor_Bun", new Color(0.85f, 0.6f, 0.3f), 0f, 0.35f);
            }
            // Little pot of strawberry jam with a spoon.
            var potMesh = Team12MeshKit.Lathe("Decor_JamPot", ProfileOf(0f, 0f, 0.022f, 0f, 0.026f, 0.004f, 0.028f, 0.026f, 0.025f, 0.027f, 0.024f, 0.006f, 0f, 0.006f), 24);
            Team12MeshKit.Place("JamPot", look, potMesh, ceramic, new Vector3(0.068f * k, top, 0.045f * k), k);
            Cyl("Jam", look, new Vector3(0.068f * k, top + 0.021f * k, 0.045f * k), new Vector3(0.046f * k, 0.002f * k, 0.046f * k),
                Solid("Decor_Jam", new Color(0.62f, 0.05f, 0.1f), 0f, 0.92f));
            var spoon = Cube("JamSpoon", look, new Vector3(0.06f * k, top + 0.03f * k, 0.03f * k), new Vector3(0.006f, 0.003f, 0.07f) * k,
                             Solid("Decor_Cutlery", new Color(0.82f, 0.82f, 0.84f), 1f, 0.85f));
            spoon.transform.localRotation = Quaternion.Euler(-25f, 35f, 0f);
            // A mint leaf.
            var leaf = Cube("Mint", look, new Vector3(-0.07f * k, top + 0.003f * k, -0.04f * k), new Vector3(0.018f, 0.002f, 0.03f) * k,
                            Solid("Decor_Mint", new Color(0.2f, 0.55f, 0.2f), 0f, 0.5f));
            leaf.transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
        }
        else
        {
            var steel = Solid("Decor_Cutlery", new Color(0.82f, 0.82f, 0.84f), 1f, 0.85f);
            // Knife and fork laid together across the plate ("finished" position).
            var cutlery = new GameObject("Cutlery").transform;
            cutlery.SetParent(look, false);
            cutlery.localPosition = new Vector3(0.01f * k, top, 0f);
            cutlery.localRotation = Quaternion.Euler(0f, 35f, 0f);
            Cube("KnifeHandle", cutlery, new Vector3(0.012f * k, 0.012f * k, 0.07f * k), new Vector3(0.014f, 0.007f, 0.09f) * k, steel);
            Cube("KnifeBlade", cutlery, new Vector3(0.014f * k, 0.008f * k, -0.04f * k), new Vector3(0.018f, 0.0025f, 0.12f) * k, steel);
            Cube("ForkHandle", cutlery, new Vector3(-0.014f * k, 0.012f * k, 0.07f * k), new Vector3(0.012f, 0.006f, 0.09f) * k, steel);
            Cube("ForkNeck", cutlery, new Vector3(-0.014f * k, 0.008f * k, -0.005f * k), new Vector3(0.02f, 0.0025f, 0.05f) * k, steel);
            for (int i = 0; i < 4; i++)
                Cube("Tine", cutlery, new Vector3((-0.0215f + i * 0.005f) * k, 0.006f * k, -0.055f * k), new Vector3(0.0025f, 0.0025f, 0.045f) * k, steel);
            // Sauce smear and crumbs.
            var smear = Cyl("Sauce", look, new Vector3(-0.045f * k, top + 0.0006f * k, 0.035f * k), new Vector3(0.06f, 0.0006f, 0.035f) * k,
                            Solid("Decor_Sauce", new Color(0.36f, 0.16f, 0.07f), 0f, 0.8f));
            smear.transform.localRotation = Quaternion.Euler(0f, -30f, 0f);
            var crumb = Solid("Decor_Crumb", new Color(0.78f, 0.55f, 0.28f), 0f, 0.2f);
            var rnd = new System.Random(7);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 0.02f + (float)rnd.NextDouble() * 0.055f;
                var cr = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(cr.GetComponent<Collider>());
                cr.name = "Crumb"; cr.transform.SetParent(look, false);
                float s = (0.004f + (float)rnd.NextDouble() * 0.005f) * k;
                cr.transform.localPosition = new Vector3(Mathf.Cos(a) * d * k, top + s * 0.3f, Mathf.Sin(a) * d * k);
                cr.transform.localScale = new Vector3(s, s * 0.6f, s * 1.2f);
                cr.GetComponent<Renderer>().sharedMaterial = crumb;
            }
        }

        foreach (var r in look.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Fit the box collider to the plate (not the food on it, so it sits flat on a table).
        var box = go.GetComponent<BoxCollider>();
        if (box == null) box = go.AddComponent<BoxCollider>();
        Bounds pb = look.Find("Plate").GetComponent<Renderer>().bounds;
        box.center = go.transform.InverseTransformPoint(pb.center);
        box.size = new Vector3(pb.size.x / Mathf.Max(1e-5f, Mathf.Abs(ls.x)), Mathf.Max(pb.size.y, 0.03f * k) / Mathf.Max(1e-5f, Mathf.Abs(ls.y)),
                               pb.size.z / Mathf.Max(1e-5f, Mathf.Abs(ls.z)));
    }
}
#endif
