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
                                  float floorY, float height, float k, bool seat = false, float maxDepth = 0f)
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

    static void Storage(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float k,
                        Dictionary<string, ModelEntry> manifest, List<(WallFace face, float along)> used, List<string> log)
    {
        if (!zones.TryGetValue("StorageArea", out var zb)) return;
        var g = Child(root, "Storage");
        int shelves = 0, stacks = 0;

        // Steel shelves along the walls, stocked with boxes, crates and cans.
        foreach (var f in FacesOf(faces, "StorageArea"))
            foreach (float along in AlongSpots(f, 1.7f * k, 0.8f * k))
            {
                if (shelves >= 5) break;
                if (UsedNear(used, f, along, 1.6f * k)) continue;
                Vector3 p = f.center + f.along * along + f.normal * 0.35f * k;
                if (NearAvoid(new Bounds(new Vector3(p.x, floorY, p.z), new Vector3(1.6f * k, 0.1f, 0.7f * k)), 1.0f * k)) continue;
                string id = shelves % 2 == 0 ? "steel_frame_shelves_02" : "steel_frame_shelves_01";
                if (Bookshelf(g, f, along, floorY, k, manifest, id, stock: true)) { used.Add((f, along)); shelves++; }
            }

        // Stacks of cardboard boxes and plastic crates on the floor: corners first, then along the walls.
        var spots = new List<Vector3>();
        float inset = 0.55f * k;
        spots.Add(new Vector3(zb.min.x + inset, floorY, zb.min.z + inset));
        spots.Add(new Vector3(zb.max.x - inset, floorY, zb.min.z + inset));
        spots.Add(new Vector3(zb.min.x + inset, floorY, zb.max.z - inset));
        spots.Add(new Vector3(zb.max.x - inset, floorY, zb.max.z - inset));
        for (float t = 0.3f; t < 0.8f; t += 0.4f)
        {
            spots.Add(new Vector3(Mathf.Lerp(zb.min.x, zb.max.x, t), floorY, zb.min.z + inset));
            spots.Add(new Vector3(Mathf.Lerp(zb.min.x, zb.max.x, t), floorY, zb.max.z - inset));
            spots.Add(new Vector3(zb.min.x + inset, floorY, Mathf.Lerp(zb.min.z, zb.max.z, t)));
            spots.Add(new Vector3(zb.max.x - inset, floorY, Mathf.Lerp(zb.min.z, zb.max.z, t)));
        }
        foreach (var p in spots)
        {
            if (stacks >= 5) break;
            if (!FreeFloor(p, 0.42f * k, 1.3f * k, k)) continue;
            if (NearAvoid(new Bounds(p, new Vector3(0.9f * k, 0.1f, 0.9f * k)), 1.1f * k)) continue;
            var stack = Child(g, "Stack");
            stack.position = p;
            bool crates = stacks % 3 == 1;
            float y = floorY;
            int layers = crates ? 3 : 2 + stacks % 2;
            for (int i = 0; i < layers; i++)
            {
                string id = crates ? "plastic_crate_01" : "cardboard_box_01";
                float h = crates ? 0.3f * k : (i == 0 ? 0.45f : 0.38f) * k;
                var item = OnFloor(stack, manifest, id, crates ? "Crate" : "Box", new Vector3(p.x, y, p.z), stacks * 37f + i * 23f, h);
                if (item == null) break;
                // Keep each layer no wider than 0.75 m so the stack stays inside its spot.
                var ib = BoundsOf(item);
                float wide = Mathf.Max(ib.size.x, ib.size.z);
                if (wide > 0.75f * k) { item.transform.localScale *= 0.75f * k / wide; PlaceBottomAt(item, y); }
                y = BoundsOf(item).max.y;
            }
            if (stack.childCount == 0) { Object.DestroyImmediate(stack.gameObject); continue; }
            // A tin of food on top of some box stacks.
            if (!crates && stacks % 2 == 0)
                OnFloor(stack, manifest, "russian_food_cans_01", "Cans", new Vector3(p.x, y, p.z), stacks * 50f, 0.14f * k);
            AddBlocker(g, BoundsOf(stack.gameObject), 0.9f);
            stacks++;
        }

        // Sign on the longest wall.
        foreach (var f in FacesOf(faces, "StorageArea"))
        {
            float sy = floorY + 2.35f * k;
            if (!FreeSpot(f, 0f, 1.3f * k, 0.38f * k, sy, f.wall)) continue;
            WallSign(g, "StorageSign", f, 0f, sy, 1.3f * k, 0.38f * k, "STORAGE  倉庫", 64, new Color(0.08f, 0.08f, 0.09f), new Color(1f, 0.78f, 0.25f), k);
            break;
        }
        log.Add($"倉庫：鐵架 {shelves} 座（放紙箱、塑膠箱、罐頭、乾糧）、地上的箱子 {stacks} 堆、門牌");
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
                    built = true;
                    break;
                }
            }
        }
        log.Add($"廁所：洗手台（{vanityLog}，鏡子下方，含垃圾桶、烘手機、小黃鴨）、馬桶隔間 {stallLog}、門牌");
    }

    // ============================== VIP lounge ==============================

    static void VipLounge(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float k,
                          Dictionary<string, ModelEntry> manifest, List<(WallFace face, float along)> used, Material black, Material brass, List<string> log)
    {
        if (!zones.TryGetValue("VIPArea", out var vb)) return;
        var g = Child(root, "VIPLounge");
        string sofaLog = "沒有空位", extra = "";
        var rugMat = Solid("Decor_VipRug", new Color(0.42f, 0.09f, 0.12f), 0f, 0.1f);

        bool sofaDone = false;
        foreach (var f in FacesOf(faces, "VIPArea"))
        {
            if (sofaDone) break;
            foreach (float along in AlongSpots(f, 0.6f * k, 1.2f * k))
            {
                if (UsedNear(used, f, along, 1.6f * k)) continue;
                var sofa = AgainstWall(g, manifest, "sofa_02", "Sofa", f, along, floorY, 0.85f * k, k, seat: true, maxDepth: 0.95f * k);
                if (sofa == null) continue;
                var sb = BoundsOf(sofa);
                float half = Mathf.Abs(Vector3.Dot(sb.extents, f.along));
                AddBlocker(g, sb, 0.95f);
                used.Add((f, along));
                sofaLog = "沙發";

                // Side tables at both ends, a vase on one.
                int tables = 0;
                foreach (float s in new[] { -1f, 1f })
                {
                    var t = AgainstWall(g, manifest, "side_table_01", "SideTable", f, along + s * (half + 0.32f * k), floorY, 0.55f * k, k, maxDepth: 0.5f * k);
                    if (t == null) continue;
                    var tb = BoundsOf(t);
                    AddBlocker(g, tb);
                    tables++;
                    if (tables == 1)
                    {
                        var vase = OnFloor(g, manifest, "antique_ceramic_vase_01", "Vase", new Vector3(tb.center.x, tb.max.y, tb.center.z), 20f, 0.4f * k);
                        if (vase != null) { var vbb = BoundsOf(vase); float w = Mathf.Max(vbb.size.x, vbb.size.z); if (w > 0.3f * k) { vase.transform.localScale *= 0.3f * k / w; PlaceBottomAt(vase, tb.max.y); } }
                    }
                }
                if (tables > 0) sofaLog += $"＋邊桌 {tables} 張（花瓶）";

                // Rug and two armchairs facing the sofa, if the floor in front is free.
                Vector3 mid = new Vector3(sb.center.x, floorY, sb.center.z) + f.normal * (Mathf.Abs(Vector3.Dot(sb.extents, f.normal)) + 0.85f * k);
                int chairs = 0;
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 cp = mid + f.normal * 0.75f * k + f.along * s * 0.55f * k;
                    if (!FreeFloor(cp, 0.42f * k, 1.0f * k, k)) continue;
                    var ch = OnFloor(g, manifest, "ArmChair_01", "ArmChair", cp, 0f, 0.85f * k);
                    if (ch == null) continue;
                    TurnBackTo(ch, f.normal);   // back to the room, facing the sofa
                    var cb = BoundsOf(ch);
                    if (Mathf.Max(cb.size.x, cb.size.z) > 0.9f * k) { ch.transform.localScale *= 0.9f * k / Mathf.Max(cb.size.x, cb.size.z); PlaceBottomAt(ch, floorY); cb = BoundsOf(ch); }
                    if (Blocked(cb, null, k) || NearAvoid(cb, 1.0f * k)) { Object.DestroyImmediate(ch); continue; }
                    AddBlocker(g, cb, 0.9f);
                    chairs++;
                }
                if (chairs > 0) sofaLog += $"＋單人沙發 {chairs} 張";
                var rug = Cube("Rug", g, Vector3.zero, Vector3.one, rugMat);
                rug.transform.position = mid + Vector3.up * 0.006f * k;
                rug.transform.rotation = Quaternion.LookRotation(f.normal);
                rug.transform.localScale = new Vector3(2.4f * k, 0.012f * k, 1.6f * k);
                var border = Cube("RugBorder", g, Vector3.zero, Vector3.one, Solid("Decor_VipRugBorder", new Color(0.8f, 0.62f, 0.3f), 0.2f, 0.3f));
                border.transform.position = mid + Vector3.up * 0.004f * k;
                border.transform.rotation = rug.transform.rotation;
                border.transform.localScale = new Vector3(2.55f * k, 0.008f * k, 1.75f * k);

                // Neon "VIP LOUNGE" sign above the sofa, with a warm light.
                float sy = floorY + 2.15f * k;
                if (FreeSpot(f, along, 1.8f * k, 0.45f * k, sy, f.wall))
                {
                    WallSign(g, "VipSign", f, along, sy, 1.8f * k, 0.45f * k, "VIP LOUNGE", 80, new Color(0.05f, 0.05f, 0.06f), new Color(1f, 0.8f, 0.35f), k);
                    AddPoint(g, "VipSignLight", new Vector3(f.center.x, sy, f.center.z) + f.along * along + f.normal * 0.6f * k, 2.5f * k, 1.1f, new Color(1f, 0.75f, 0.4f));
                }
                sofaDone = true;
                break;
            }
        }

        // Wine barrel (as a standing table) in a free corner.
        float inset = 0.6f * k;
        foreach (var p in new[] { new Vector3(vb.min.x + inset, floorY, vb.min.z + inset), new Vector3(vb.max.x - inset, floorY, vb.min.z + inset),
                                  new Vector3(vb.min.x + inset, floorY, vb.max.z - inset), new Vector3(vb.max.x - inset, floorY, vb.max.z - inset) })
        {
            if (!FreeFloor(p, 0.45f * k, 1.2f * k, k)) continue;
            if (NearAvoid(new Bounds(p, new Vector3(0.8f * k, 0.1f, 0.8f * k)), 1.1f * k)) continue;
            var barrel = OnFloor(g, manifest, "wine_barrel_01", "WineBarrel", p, 0f, 0.95f * k);
            if (barrel == null) break;
            var bb = BoundsOf(barrel);
            if (Mathf.Max(bb.size.x, bb.size.z) > 0.75f * k) { barrel.transform.localScale *= 0.75f * k / Mathf.Max(bb.size.x, bb.size.z); PlaceBottomAt(barrel, floorY); bb = BoundsOf(barrel); }
            AddBlocker(g, bb);
            extra = "、酒桶";
            break;
        }
        log.Add($"VIP 區：{sofaLog}、紅地毯、VIP LOUNGE 招牌{extra}");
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
