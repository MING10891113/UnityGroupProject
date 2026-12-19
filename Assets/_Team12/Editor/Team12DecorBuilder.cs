#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tools > Team12 > Decorate Restaurant (Phase 1: walls, floors, ceiling, lights, art)
///
/// Industrial loft cat café look for the restaurant in group.unity:
///   - walls: board-formed concrete with a black steel skirting (world-space shader, so the
///     stretched wall cubes don't smear the texture); walls extended up to a 1.5x higher ceiling
///   - floors: polished concrete everywhere, marble in the toilets
///   - exposed ceiling: concrete slab, deep concrete beams and girders, a steel air duct, black pipes
///   - amber Edison bulbs on black cords: a cluster over every table, a big cluster in the VIP area,
///     a row over the counter (each group has a real light; the player camera uses deferred rendering)
///   - black steel factory windows with daylight glass on outside walls, cat posters, mirrors,
///     concrete cat statues, potted plants
/// Kitchen and storage get their furniture in phase 2.
///
/// Safe to run again: it removes its previous decoration first. "Remove Restaurant Decoration"
/// puts every wall and floor material back. Decoration has no colliders, so it never blocks the
/// player or the customers' path finding.
/// Models and textures: Poly Haven (CC0), fetched by Tools/polyhaven_fetch.py into Assets/_Team12/PolyHaven.
/// </summary>
public static partial class Team12DecorBuilder
{
    public const string RootName = "Team12_Decor";
    const string PH = "Assets/_Team12/PolyHaven";
    const string MatDir = "Assets/_Team12/Materials/Decor";
    const string PosterDir = "Assets/_Team12/Textures/Posters";
    const string TexDir = "Assets/_Team12/Textures/Decor";

    const float CeilingRaise = 1.5f; // ceiling height = original wall height x this

    // Industrial loft cafe: raw concrete, black steel, amber Edison bulbs, daylight from factory windows.
    static readonly Color WallTint = new Color(1f, 0.98f, 0.95f);       // board-formed concrete
    static readonly Color FloorTint = new Color(1f, 1f, 0.98f);         // polished concrete
    static readonly Color MarbleTint = new Color(0.90f, 0.84f, 0.76f);  // warm stone (toilets)
    static readonly Color CeilingTint = new Color(0.95f, 0.93f, 0.9f);  // exposed concrete slab
    static readonly Color BeamTint = new Color(1f, 0.97f, 0.93f);       // concrete beams
    static readonly Color LampColor = new Color(1f, 0.74f, 0.45f);      // Edison bulbs ~2200 K
    static readonly Color FillColor = new Color(1f, 0.93f, 0.84f);      // general light, warm white

    static readonly string[] Zones = { "Kichen", "SeatArea", "VIPArea", "StorageArea", "BathroomArea", "PayArea" };

    [MenuItem("Tools/Team12/Decorate Restaurant (Phase 1: walls, floors, ceiling, lights, art)")]
    public static void BuildMenu()
    {
        var log = new List<string>();
        Build(log);
        string msg = "餐廳裝潢（第一階段）完成。\n\n" + string.Join("\n", log);
        Debug.Log("[Team12] " + msg);
        EditorUtility.DisplayDialog("Team12", msg, "OK");
    }

    [MenuItem("Tools/Team12/Remove Restaurant Decoration")]
    public static void RemoveMenu()
    {
        if (!EditorUtility.DisplayDialog("Team12", "移除裝潢並還原牆面與地板原本的材質？", "移除", "取消")) return;
        Remove();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    static void Remove()
    {
        var old = GameObject.Find(RootName);
        if (old == null) return;
        var backup = old.GetComponent<DecorBackup>();
        if (backup != null)
        {
            foreach (var r in backup.renderers) if (r != null) Undo.RecordObject(r, "Restore materials");
            if (backup.spawn != null) Undo.RecordObject(backup.spawn, "Restore spawn");
            backup.RestoreAll();
            if (backup.playerCamera != null) { Undo.RecordObject(backup.playerCamera, "Restore camera"); backup.playerCamera.renderingPath = (RenderingPath)backup.cameraPath; }
            if (backup.addedFog != null) Undo.DestroyObjectImmediate(backup.addedFog);
            if (backup.ambientIntensity >= 0f) RenderSettings.ambientIntensity = backup.ambientIntensity;
        }
        Undo.DestroyObjectImmediate(old);
    }

    // ============================================================================

    static void Build(List<string> log)
    {
        Remove();

        // ---------- measure the scene ----------
        var zones = new Dictionary<string, Bounds>();
        var zoneRenderers = new Dictionary<string, Renderer>();
        foreach (var z in Zones)
        {
            var go = GameObject.Find(z);
            if (go != null && go.TryGetComponent<Renderer>(out var r)) { zones[z] = r.bounds; zoneRenderers[z] = r; }
            else log.Add("找不到區域 " + z);
        }
        if (!zones.ContainsKey("PayArea")) { log.Add("找不到 PayArea，無法裝潢"); return; }
        float floorY = zones["PayArea"].max.y;
        Bounds building = zones["PayArea"];
        foreach (var b in zones.Values) building.Encapsulate(b);

        var staff = GameObject.Find("Staff");
        float k = 1f;
        if (staff != null && staff.TryGetComponent<Collider>(out var sc) && staff.GetComponentInChildren<Camera>() is Camera cam)
            k = Mathf.Clamp((cam.transform.position.y - sc.bounds.min.y) / 1.6f, 0.6f, 3f);

        var env = GameObject.Find("Enviroment");
        var walls = new List<Renderer>();
        if (env != null)
            foreach (var r in env.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("Cube")) walls.Add(r);
        float origTop = floorY + 2.8f * k;
        if (walls.Count > 0) { origTop = float.MinValue; foreach (var w in walls) origTop = Mathf.Max(origTop, w.bounds.max.y); }
        // The ceiling goes half as high again as the original walls; the walls are extended up to meet it.
        float wallTop = floorY + (origTop - floorY) * CeilingRaise;
        log.Add($"牆面 {walls.Count} 片，天花板高度：地板上 {(wallTop - floorY) / k:0.0} m（原本 {(origTop - floorY) / k:0.0} m，比例 {k:0.0} 倍）");

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Team12 Decor");
        var backup = root.AddComponent<DecorBackup>();

        // ---------- materials: industrial loft (board-formed concrete, polished concrete floor, black steel) ----------
        var manifest = LoadManifest();
        Texture2D Surf(string id) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{PH}/Surfaces/{id}_albedo.jpg");
        foreach (var obsolete in new[] { "Decor_FloorParquet", "Decor_LightStrip", "Decor_Halo" })
            AssetDatabase.DeleteAsset($"{MatDir}/{obsolete}.mat");   // from the earlier "luxury" version

        var wallMat = Tri("Decor_Wall", Surf("concrete_wall_008"), WallTint, 3.2f * k, 0.18f);
        // Black steel skirting along the bottom of every wall (the shader's "lower" part, no band).
        wallMat.SetTexture("_LowerTex", Texture2D.whiteTexture);
        wallMat.SetColor("_LowerColor", new Color(0.07f, 0.07f, 0.075f));
        wallMat.SetFloat("_LowerTile", 1f);
        wallMat.SetFloat("_LowerGloss", 0.45f);
        wallMat.SetFloat("_SplitY", floorY + 0.12f * k);
        wallMat.SetFloat("_BandWidth", 0f);
        var floorMat = Tri("Decor_FloorConcrete", Surf("brushed_concrete"), FloorTint, 4.5f * k, 0.55f);
        var marbleMat = Tri("Decor_FloorMarble", Surf("marble_01"), MarbleTint, 3.2f * k, 0.65f);
        var ceilingMat = Tri("Decor_Ceiling", Surf("concrete"), CeilingTint, 3.5f * k, 0.1f);
        var beamMat = Tri("Decor_Beam", Surf("concrete_wall_006"), BeamTint, 3f * k, 0.12f);

        var brass = Solid("Decor_Brass", new Color(0.83f, 0.65f, 0.36f), 0.85f, 0.75f);
        var black = Solid("Decor_MatteBlack", new Color(0.06f, 0.06f, 0.065f), 0.35f, 0.45f);
        var steel = Solid("Decor_DuctSteel", new Color(0.78f, 0.79f, 0.8f), 0.9f, 0.55f);
        var mirror = Solid("Decor_Mirror", new Color(0.96f, 0.97f, 0.98f), 1f, 0.97f);
        var bulbGlow = Glow("Decor_Bulb", new Color(1f, 0.72f, 0.38f), 3.2f);       // amber filament bulb

        // ---------- lighting setup: many lamps -> deferred rendering; a little less sky light inside ----------
        var playerCam = staff != null ? staff.GetComponentInChildren<Camera>() : null;
        if (playerCam != null)
        {
            backup.cameraPath = (int)playerCam.renderingPath;
            backup.playerCamera = playerCam;
            Undo.RecordObject(playerCam, "Decor");
            playerCam.renderingPath = RenderingPath.DeferredShading;
            playerCam.allowMSAA = false;
            // Built-in fog isn't drawn in deferred; this keeps the smoke fog visible.
            if (playerCam.GetComponent<DeferredFog>() == null)
            {
                var fog = Undo.AddComponent<DeferredFog>(playerCam.gameObject);
                fog.fogShader = Shader.Find("Hidden/Team12/DeferredFog");
                backup.addedFog = fog;
            }
        }
        backup.ambientIntensity = RenderSettings.ambientIntensity;
        RenderSettings.ambientIntensity = 1f;

        // ---------- re-skin walls and floors ----------
        foreach (var w in walls) { backup.Record(w); Undo.RecordObject(w, "Decor"); w.sharedMaterials = Fill(w.sharedMaterials.Length, wallMat); }
        void FloorMat(string zone, Material m)
        {
            if (!zoneRenderers.TryGetValue(zone, out var r)) return;
            backup.Record(r); Undo.RecordObject(r, "Decor");
            r.sharedMaterials = Fill(r.sharedMaterials.Length, m);
            // Floor strips added by Fix Walls And Furniture Clipping (children of the slab) match it.
            foreach (var fr in r.GetComponentsInChildren<Renderer>(true))
            {
                if (fr == r || !fr.name.StartsWith(Team12WallFixer.FloorFillName)) continue;
                backup.Record(fr); Undo.RecordObject(fr, "Decor");
                fr.sharedMaterials = Fill(fr.sharedMaterials.Length, m);
            }
        }
        foreach (var z in new[] { "SeatArea", "VIPArea", "PayArea", "Kichen", "StorageArea" }) FloorMat(z, floorMat);
        FloorMat("BathroomArea", marbleMat);

        // ---------- walls extended up to the raised ceiling ----------
        var raise = Child(root.transform, "WallExtensions");
        var tops = new List<Bounds>();
        foreach (var w in walls) tops.Add(w.bounds);
        var door = GameObject.Find("WallsAndFloors_SM_Wall_Windows_3m_Door_11");   // the entrance wall piece
        // (the entrance wall piece isn't extended: the new shopfront goes up to the ceiling)
        foreach (var b in tops)
        {
            if (b.max.y >= wallTop - 0.01f) continue;
            float h = wallTop - b.max.y + 0.05f * k;
            Prim(PrimitiveType.Cube, "Extension", raise, new Vector3(b.center.x, b.max.y - 0.05f * k + h * 0.5f, b.center.z),
                 new Vector3(Mathf.Max(b.size.x, 0.05f * k), h, Mathf.Max(b.size.z, 0.05f * k)), wallMat);
        }

        // ---------- entrance: a full-height black steel and glass shopfront filling the door opening ----------
        // The old door wall piece doesn't match the raised walls (too short, gaps either side), so it is
        // hidden (its colliders stay) and the opening between the neighbouring walls is filled instead.
        bool haveEntrance = false; Vector3 entC = default, entIn = default, entAlong = default; float entW = 0f;
        var glassMat = GlassMat();
        if (door != null)
        {
            var drs = door.GetComponentsInChildren<Renderer>();
            Bounds db = Encapsulate(drs);
            bool thinX = db.size.x < db.size.z;
            Vector3 inward = building.center - db.center; inward.y = 0f;
            inward = thinX ? new Vector3(Mathf.Sign(inward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(inward.z));
            float line = thinX ? db.center.x : db.center.z, mid = thinX ? db.center.z : db.center.x;
            float left = float.MinValue, right = float.MaxValue;
            foreach (var w in walls)
            {
                Bounds wb = w.bounds;
                if ((wb.size.x < wb.size.z) != thinX) continue;
                if (Mathf.Abs((thinX ? wb.center.x : wb.center.z) - line) > 0.8f * k) continue;
                float wmin = thinX ? wb.min.z : wb.min.x, wmax = thinX ? wb.max.z : wb.max.x;
                if (wmax <= mid + 0.05f * k && wmax > left) left = wmax;
                if (wmin >= mid - 0.05f * k && wmin < right) right = wmin;
            }
            float lo = thinX ? db.min.z : db.min.x, hi = thinX ? db.max.z : db.max.x;
            if (left == float.MinValue || mid - left > 3.5f * k) left = lo;
            if (right == float.MaxValue || right - mid > 3.5f * k) right = hi;
            // Walls running the other way (or any other solid) can end the opening too: cast along the
            // wall line from the middle and stop at the first thing that isn't the old door piece.
            Vector3 alongV = thinX ? Vector3.forward : Vector3.right;
            Vector3 origin = (thinX ? new Vector3(line, 0f, mid) : new Vector3(mid, 0f, line)) + Vector3.up * (floorY + 1.4f * k);
            Physics.SyncTransforms();
            foreach (float dir in new[] { -1f, 1f })
            {
                float best = float.MaxValue;
                foreach (var hit in Physics.RaycastAll(origin, alongV * dir, 4.5f * k, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(door.transform) && hit.distance < best) best = hit.distance;
                if (best == float.MaxValue) continue;
                if (dir < 0) left = Mathf.Min(left, mid - best); else right = Mathf.Max(right, mid + best);
            }
            entW = right - left;
            float centreA = (left + right) * 0.5f;
            entC = thinX ? new Vector3(line, floorY, centreA) : new Vector3(centreA, floorY, line);
            entIn = inward; entAlong = thinX ? Vector3.forward : Vector3.right; haveEntrance = true;

            foreach (var r in drs)
                if (r.enabled) { Undo.RecordObject(r, "Decor"); r.enabled = false; backup.hidden.Add(r); }
            Shopfront(root.transform, entC, inward, entW, wallTop - floorY, k, black, brass, glassMat);
            ExitSign(root.transform, entC + Vector3.up * 2.95f * k + inward * 0.1f * k, inward, k);
            log.Add($"大門：整面黑鐵玻璃門面，寬 {entW / k:0.0} m、到天花板");
        }

        // ---------- re-colour booths and tables: oak wood, black steel legs, black leather seats ----------
        int booths = 0;
        var trimTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/booth_trim_industrial.png");
        if (trimTex != null)
        {
            var trimMat = GetMat("Decor_BoothTrim", Shader.Find("Standard"));
            trimMat.SetTexture("_MainTex", trimTex);
            trimMat.color = Color.white;
            var trimNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LeartesStudios/CoffeeShopInterior/HDRP/Art/Textures/T_BoothChairsTables_Trim_N.TGA");
            if (trimNormal != null) { trimMat.SetTexture("_BumpMap", trimNormal); trimMat.EnableKeyword("_NORMALMAP"); }
            trimMat.SetFloat("_Glossiness", 0.4f);
            EditorUtility.SetDirty(trimMat);
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var ms = r.sharedMaterials;
                bool hit = false;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null && ms[i].name == "M_BoothChairTableTrim") { if (!hit) { backup.Record(r); Undo.RecordObject(r, "Decor"); } ms[i] = trimMat; hit = true; }
                if (hit) { r.sharedMaterials = ms; booths++; }
            }
        }

        // ---------- exposed ceiling: concrete slab, deep beams, ducts and pipes (hidden from the pocket map) ----------
        // The slab blocks the sun, so the inside is lit by the bulbs and the fill lights.
        var ceiling = Child(root.transform, "Ceiling");
        ceiling.gameObject.AddComponent<HideFromMiniMap>();
        float ct = 0.15f * k;
        var slab = Prim(PrimitiveType.Cube, "CeilingSlab", ceiling,
            new Vector3(building.center.x, wallTop + ct * 0.5f, building.center.z),
            new Vector3(building.size.x + 1f * k, ct, building.size.z + 1f * k), ceilingMat);
        slab.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.TwoSided;

        bool longX = building.size.x >= building.size.z;
        float spanLong = longX ? building.size.x : building.size.z, spanShort = longX ? building.size.z : building.size.x;
        Vector3 dirLong = longX ? Vector3.right : Vector3.forward, dirShort = longX ? Vector3.forward : Vector3.right;
        float beamW = 0.35f * k, beamD = 0.45f * k;
        int beams = 0;
        // Cross beams every ~3.6 m, and two girders along the length.
        int crossN = Mathf.Max(2, Mathf.RoundToInt(spanLong / (3.6f * k)));
        for (int i = 1; i < crossN; i++)
        {
            Vector3 c = building.center + dirLong * (-spanLong * 0.5f + spanLong * i / crossN);
            c.y = wallTop - beamD * 0.5f;
            Prim(PrimitiveType.Cube, $"Beam_{i}", ceiling, c, longX ? new Vector3(beamW, beamD, spanShort) : new Vector3(spanShort, beamD, beamW), beamMat);
            beams++;
        }
        foreach (float f in new[] { -0.25f, 0.25f })
        {
            Vector3 c = building.center + dirShort * (spanShort * f);
            c.y = wallTop - beamD * 0.6f;
            Prim(PrimitiveType.Cube, "Girder", ceiling, c, longX ? new Vector3(spanLong, beamD * 1.2f, beamW * 1.2f) : new Vector3(beamW * 1.2f, beamD * 1.2f, spanLong), beamMat);
            beams++;
        }
        // A big round steel air duct along the building, with hangers, plus two black pipes.
        float ductR = 0.24f * k, ductY = wallTop - beamD - ductR - 0.08f * k;
        Vector3 ductC = building.center + dirShort * (spanShort * 0.36f); ductC.y = ductY;
        var duct = Prim(PrimitiveType.Cylinder, "AirDuct", ceiling, ductC, new Vector3(ductR * 2f, spanLong * 0.45f, ductR * 2f), steel);
        duct.transform.rotation = Quaternion.FromToRotation(Vector3.up, dirLong);
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = ductC + dirLong * (-spanLong * 0.42f + spanLong * 0.84f * i / 7f);
            var band = Prim(PrimitiveType.Cylinder, "DuctBand", ceiling, p, new Vector3(ductR * 2.08f, 0.03f * k, ductR * 2.08f), steel);
            band.transform.rotation = duct.transform.rotation;
            Prim(PrimitiveType.Cylinder, "Hanger", ceiling, new Vector3(p.x, (p.y + ductR + wallTop) * 0.5f, p.z),
                 new Vector3(0.015f * k, (wallTop - p.y - ductR) * 0.5f, 0.015f * k), black);
        }
        foreach (var (off, r) in new[] { (0.43f, 0.05f), (-0.4f, 0.04f) })
        {
            Vector3 pc = building.center + dirShort * (spanShort * off); pc.y = wallTop - beamD - 0.18f * k;
            var pipe = Prim(PrimitiveType.Cylinder, "Pipe", ceiling, pc, new Vector3(r * 2f * k, spanLong * 0.46f, r * 2f * k), black);
            pipe.transform.rotation = Quaternion.FromToRotation(Vector3.up, dirLong);
        }

        // ---------- Edison bulbs: a cluster over every table, a big cluster in the VIP area, a row over the counter ----------
        var mBulb = Team12MeshKit.Lathe("Decor_EdisonBulb", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); Team12MeshKit.Arc(p, 0f, 0.05f, 0.05f, -90f, 0f, 6);
            p.Add(new Vector2(0.048f, 0.09f)); p.Add(new Vector2(0.03f, 0.13f)); p.Add(new Vector2(0.018f, 0.15f)); p.Add(new Vector2(0f, 0.15f));
        }), 24);
        var mSocket = Team12MeshKit.Lathe("Decor_BulbSocket", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.02f, 0f)); p.Add(new Vector2(0.022f, 0.06f)); p.Add(new Vector2(0.012f, 0.075f)); p.Add(new Vector2(0f, 0.075f));
        }), 16);
        int bulbs = 0;
        // One hanging bulb: cord from the ceiling, brass socket, glowing glass.
        void Bulb(Transform parent, Vector3 bottomPos)
        {
            float bulbH = 0.15f * k * 1.3f, sockH = 0.075f * k * 1.3f;
            Team12MeshKit.Place("Bulb", parent, mBulb, bulbGlow, bottomPos, k * 1.3f).transform.position = bottomPos;
            Team12MeshKit.Place("Socket", parent, mSocket, brass, bottomPos + Vector3.up * bulbH * 0.92f, k * 1.3f).transform.position = bottomPos + Vector3.up * bulbH * 0.92f;
            float top = bottomPos.y + bulbH + sockH;
            var cord = Prim(PrimitiveType.Cylinder, "Cord", parent, new Vector3(bottomPos.x, (top + wallTop) * 0.5f, bottomPos.z),
                            new Vector3(0.01f * k, (wallTop - top) * 0.5f, 0.01f * k), black);
            cord.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            bulbs++;
        }
        var rng = new System.Random(12);
        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        var tables = new List<Bounds>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.StartsWith("BoothsChairsTables_SM_Table") && (t.parent == null || !t.parent.name.StartsWith("BoothsChairsTables_SM_Table")))
            {
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) tables.Add(Encapsulate(rs));
            }
        int clusters = 0;
        foreach (var tb in tables)
        {
            var cl = Child(ceiling, $"BulbCluster_{++clusters}");
            Vector3 c = tb.center;
            float baseY = tb.max.y + 1.45f * k;
            bool tableAlongX = tb.size.x >= tb.size.z;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 off = (tableAlongX ? Vector3.right : Vector3.forward) * (i * Mathf.Min(0.35f * k, (tableAlongX ? tb.size.x : tb.size.z) * 0.25f));
                Bulb(cl, new Vector3(c.x, baseY + Rand(0f, 0.35f) * k, c.z) + off);
            }
            AddPoint(cl, "Light", new Vector3(c.x, baseY - 0.1f * k, c.z), 4.8f * k, 1.9f, LampColor);
        }
        if (zones.TryGetValue("VIPArea", out var vip))
        {
            var cl = Child(ceiling, "BulbCluster_VIP");
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.39996f, r = 0.75f * k * Mathf.Sqrt((i + 0.5f) / 11f);   // sunflower spread
                Bulb(cl, new Vector3(vip.center.x + Mathf.Cos(a) * r, floorY + Rand(2.6f, 3.4f) * k, vip.center.z + Mathf.Sin(a) * r));
            }
            AddPoint(cl, "Light", new Vector3(vip.center.x, floorY + 2.6f * k, vip.center.z), 7f * k, 2.2f, LampColor);
        }
        // (the bulbs over the counter are hung by BuildBar, right above the bar)
        sBulbMesh = mBulb; sSocketMesh = mSocket; sBulbMat = bulbGlow; sCeilY = wallTop;

        // ---------- soft fill lights + reflection probes, one per area ----------
        var lights = Child(root.transform, "Lighting");
        foreach (var kv in zones)
        {
            Bounds b = kv.Value;
            var l = Child(lights, "Fill_" + kv.Key).gameObject.AddComponent<Light>();
            l.transform.position = new Vector3(b.center.x, wallTop - 0.5f * k, b.center.z);
            l.type = LightType.Point;
            l.range = Mathf.Max(b.size.x, b.size.z) * 0.85f + 2f * k;
            l.intensity = 1.05f;
            l.color = FillColor;
            l.shadows = LightShadows.None;

            var probe = Child(lights, "Reflections_" + kv.Key).gameObject.AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(b.center.x, (floorY + wallTop) * 0.5f, b.center.z);
            probe.size = new Vector3(b.size.x, wallTop - floorY, b.size.z);
            probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.resolution = 128;
        }

        // ---------- wall art and mirrors ----------
        var art = Child(root.transform, "WallArt");
        var faces = FindWallFaces(walls, zones, k);
        faces.Sort((a, b) => b.length.CompareTo(a.length));
        var used = new List<(WallFace face, float along)>();
        int mirrors = 0, posters = 0;

        float panelTop = floorY + 1.05f * k;   // art hangs from 0.35 m above this (clear of the booths)
        foreach (var want in new[] { ("SeatArea", 4f, 1.9f, 2.0f), ("BathroomArea", 2f, 1.3f, 1.6f), ("VIPArea", 4f, 1.9f, 2.0f) })
        {
            foreach (var f in faces)
            {
                if (f.zone != want.Item1 || f.length < want.Item2 * k) continue;
                float my = panelTop + 0.35f * k + want.Item4 * k * 0.5f;   // bottom edge 0.35 m above the line
                if (!FreeSpot(f, 0f, want.Item3 * k, want.Item4 * k, my, f.wall)) continue;
                Framed(art, $"Mirror_{want.Item1}", f, 0f, want.Item3 * k, want.Item4 * k, my, mirror, black, k);
                used.Add((f, 0f)); mirrors++;
                break;
            }
        }

        // ---------- bar counter at the counter area: black marble, back bar with shelves, coffee machine, stools ----------
        bool barBuilt = BuildBar(root.transform, faces, zones, floorY, wallTop, k, manifest, used, black, brass, log);
        CatLounge(root.transform, zones, floorY, k, black, log);
        // Enter the restaurant facing the bar.
        var barT = root.transform.Find("Bar");
        var spawnT = GameObject.Find("RestaurantSpawn");
        if (barT != null && spawnT != null)
        {
            Vector3 look = barT.position - spawnT.transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                backup.spawn = spawnT.transform;
                backup.spawnRotation = spawnT.transform.rotation;
                Undo.RecordObject(spawnT.transform, "Decor");
                spawnT.transform.rotation = Quaternion.LookRotation(look.normalized);
                log.Add("進入餐廳時面向吧台");
            }
        }

        // ---------- industrial kitchen, packed full ----------
        BuildKitchen(root.transform, faces, zones, floorY, wallTop, k, manifest, black, log);

        // ---------- black steel bookshelves (with books and small plants) in the dining and VIP areas ----------
        int shelves = 0;
        foreach (var f in faces)
        {
            if (shelves >= 3) break;
            if ((f.zone != "SeatArea" && f.zone != "VIPArea") || f.length < 2.6f * k) continue;
            foreach (float a in new[] { -0.3f, 0.3f, 0f })
            {
                float along = a * f.length;
                bool near = false;
                foreach (var u in used) if (u.face.wall == f.wall && u.face.normal == f.normal && Mathf.Abs(u.along - along) < 2.2f * k) near = true;
                if (near) continue;
                string id = shelves % 2 == 0 ? "steel_frame_shelves_01" : "steel_frame_shelves_02";
                if (Bookshelf(root.transform, f, along, floorY, k, manifest, id))
                {
                    used.Add((f, along)); shelves++;
                    break;
                }
            }
        }

        // ---------- storage room, toilets, VIP lounge ----------
        DecorateBackRooms(root.transform, faces, zones, floorY, k, manifest, used, black, brass, log);

        var posterTex = new List<Texture2D>();
        for (int i = 1; i <= 6; i++)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PosterDir}/cat_poster_{i}.png");
            if (tex != null) posterTex.Add(tex);
        }
        if (posterTex.Count > 0)
        {
            float pw = 0.9f * k, ph = 1.2f * k, py = panelTop + 0.35f * k + ph * 0.5f;
            foreach (var f in faces)
            {
                if (posters >= 16) break;
                if (f.zone == "Kichen" || f.zone == "StorageArea") continue;   // phase 2 (kitchen, storage)
                int slots = Mathf.Clamp(Mathf.FloorToInt(f.length / (4.5f * k)), 1, 3);
                for (int s = 0; s < slots && posters < 16; s++)
                {
                    float along = ((s + 0.5f) / slots - 0.5f) * f.length;
                    bool near = false;
                    foreach (var u in used)
                        if (u.face.wall == f.wall && u.face.normal == f.normal && Mathf.Abs(u.along - along) < 2.4f * k) near = true;
                    if (near || !FreeSpot(f, along, pw, ph, py, f.wall)) continue;
                    var mat = PosterMat(posterTex[posters % posterTex.Count]);
                    Framed(art, $"Poster_{posters + 1}", f, along, pw, ph, py, mat, black, k);
                    used.Add((f, along)); posters++;
                }
            }
        }

        // ---------- cat statues and plants ----------
        var props = Child(root.transform, "Props");
        var catModel = Model(manifest, "concrete_cat_statue");
        int statues = 0, plants = 0;
        if (catModel != null)
        {
            // (where it sits, what it looks towards)
            var spots = new List<(Vector3 pos, Vector3 lookAt)>();
            // Either side of the entrance (not in front of the doors).
            if (haveEntrance)
            {
                float side = Mathf.Max(entW * 0.5f - 0.55f * k, 1.2f * k);
                spots.Add((entC + entIn * 0.8f * k + entAlong * side, entC + entIn * 4f * k));
                spots.Add((entC + entIn * 0.8f * k - entAlong * side, entC + entIn * 4f * k));
            }
            if (zones.TryGetValue("VIPArea", out var v2)) spots.Add((new Vector3(v2.max.x - 0.8f * k, floorY, v2.max.z - 0.8f * k), v2.center));
            foreach (var (pos, lookAt) in spots)
            {
                Vector3 p = new Vector3(pos.x, floorY, pos.z);
                if (!FreeFloor(p, 0.45f * k, 0.8f * k, k)) continue;
                var cat = Instance(catModel, props);
                cat.name = "CatStatue";
                cat.transform.position = p;
                Vector3 look = lookAt - p;
                look.y = 0f;
                // Keep the model's own import rotation (its up-axis fix) and only turn it around Y.
                if (look.sqrMagnitude > 0.001f) cat.transform.rotation = Quaternion.Euler(0f, CatStatueFaceYaw, 0f) * Quaternion.LookRotation(look.normalized) * cat.transform.rotation;
                FitHeight(cat, 0.7f * k);
                PlaceBottomAt(cat, floorY);
                ApplyMaterials(cat, manifest, "concrete_cat_statue");
                statues++;
            }
        }
        string[] plantIds = { "potted_plant_02", "potted_plant_04" };
        foreach (var zone in new[] { "SeatArea", "VIPArea", "PayArea" })
        {
            if (!zones.TryGetValue(zone, out var b)) continue;
            float inset = 0.6f * k;
            var corners = new[]
            {
                new Vector3(b.min.x + inset, floorY, b.min.z + inset), new Vector3(b.max.x - inset, floorY, b.min.z + inset),
                new Vector3(b.min.x + inset, floorY, b.max.z - inset), new Vector3(b.max.x - inset, floorY, b.max.z - inset),
            };
            foreach (var c in corners)
            {
                if (plants >= 10) break;
                if (!FreeFloor(c, 0.4f * k, 1.2f * k, k)) continue;
                string id = plantIds[plants % plantIds.Length];
                var model = Model(manifest, id);
                if (model == null) continue;
                var plant = Instance(model, props);
                plant.name = "Plant";
                plant.transform.position = c;
                plant.transform.rotation = Quaternion.Euler(0f, plants * 67f, 0f) * plant.transform.rotation;
                FitHeight(plant, (id == "potted_plant_02" ? 1.4f : 1.1f) * k);
                PlaceBottomAt(plant, floorY);
                ApplyMaterials(plant, manifest, id);
                // A plain box around the pot and the middle of the leaves, so the player can't walk
                // through the plant (the leaves spread wider than the pot, so the box is narrower).
                var pb = Encapsulate(plant.GetComponentsInChildren<Renderer>());
                var plantBlocker = new GameObject("PlantBlocker", typeof(BoxCollider));
                // (World-aligned, under Props like the bookshelf blocker: the model's own import rotation/scale
                // would tilt or mirror a child box.)
                plantBlocker.transform.SetParent(props, false);
                plantBlocker.transform.position = pb.center;
                plantBlocker.GetComponent<BoxCollider>().size = new Vector3(pb.size.x * 0.6f, pb.size.y, pb.size.z * 0.6f);
                plants++;
            }
        }

        log.Add($"外露水泥橫樑 {beams} 根、通風管與水管；愛迪生燈泡 {bulbs} 顆（{clusters} 組桌上燈串＋VIP 燈群＋櫃檯一排）");
        log.Add($"吧台：{(barBuilt ? "已建立（黑大理石吧台、酒架、咖啡機、高腳椅、菜單）" : "櫃檯區找不到合適的牆面，沒有建立")}");
        log.Add($"黑鐵書架 {shelves} 座；卡座與桌子重新上色 {booths} 組（橡木、黑鐵、黑皮革）");
        log.Add($"壁畫 {posters} 幅、大鏡子 {mirrors} 面、貓咪雕像 {statues} 座、盆栽 {plants} 盆");
        log.Add("想還原：Tools → Team12 → Remove Restaurant Decoration");

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
    }

    static Light AddPoint(Transform parent, string name, Vector3 worldPos, float range, float intensity, Color color)
    {
        var l = Child(parent, name).gameObject.AddComponent<Light>();
        l.transform.position = worldPos;
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
        return l;
    }

    // ============================== walls ==============================

    class WallFace
    {
        public Renderer wall;
        public Vector3 center;   // centre of the face, at floor height
        public Vector3 normal;   // pointing into the room
        public Vector3 along;    // horizontal direction along the face
        public float length;
        public string zone;
        public bool exterior;    // the other side of the wall is outside the building
    }

    /// <summary>Faces of the wall cubes that look into one of the areas.</summary>
    static List<WallFace> FindWallFaces(List<Renderer> walls, Dictionary<string, Bounds> zones, float k)
    {
        var faces = new List<WallFace>();
        foreach (var w in walls)
        {
            Bounds b = w.bounds;
            bool thinX = b.size.x < b.size.z;
            float thick = thinX ? b.size.x : b.size.z, len = thinX ? b.size.z : b.size.x;
            if (len < 1.6f * k) continue;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 n = thinX ? new Vector3(side, 0f, 0f) : new Vector3(0f, 0f, side);
                Vector3 c = b.center + n * (thick * 0.5f);
                Vector3 probe = c + n * 0.7f * k;
                string zone = null;
                foreach (var kv in zones)
                    if (probe.x > kv.Value.min.x && probe.x < kv.Value.max.x && probe.z > kv.Value.min.z && probe.z < kv.Value.max.z) { zone = kv.Key; break; }
                if (zone == null) continue;
                Vector3 behind = c - n * (thick + 0.7f * k);
                bool outside = true;
                foreach (var kv in zones)
                    if (behind.x > kv.Value.min.x && behind.x < kv.Value.max.x && behind.z > kv.Value.min.z && behind.z < kv.Value.max.z) { outside = false; break; }
                faces.Add(new WallFace { wall = w, center = new Vector3(c.x, 0f, c.z), normal = n, along = thinX ? Vector3.forward : Vector3.right, length = len, zone = zone, exterior = outside });
            }
        }
        return faces;
    }

    /// <summary>True if a w x h panel on this face (centre height y) touches nothing but its own wall.</summary>
    static bool FreeSpot(WallFace f, float along, float w, float h, float y, Renderer ownWall)
    {
        if (Mathf.Abs(along) + w * 0.5f > f.length * 0.5f - 0.1f) return false;
        Vector3 c = f.center + f.along * along + f.normal * 0.12f; c.y = y;
        Vector3 half = new Vector3(w * 0.5f + 0.05f, h * 0.5f + 0.05f, 0.1f);
        var rot = Quaternion.LookRotation(-f.normal);
        Physics.SyncTransforms();
        foreach (var col in Physics.OverlapBox(c, half, rot, ~0, QueryTriggerInteraction.Ignore))
            if (ownWall == null || col.gameObject != ownWall.gameObject) return false;
        return true;
    }

    /// <summary>Frame (back panel) + picture/mirror quad on a wall face.</summary>
    static void Framed(Transform parent, string name, WallFace f, float along, float w, float h, float y, Material face, Material frame, float k)
    {
        var g = Child(parent, name);
        Vector3 c = f.center + f.along * along; c.y = y;
        g.position = c;
        g.rotation = Quaternion.LookRotation(-f.normal); // local -Z (the quad's visible side) faces the room
        float border = 0.05f * k;
        var back = Prim(PrimitiveType.Cube, "Frame", g, Vector3.zero, Vector3.one, frame);
        back.transform.localPosition = new Vector3(0f, 0f, -0.02f * k);
        back.transform.localScale = new Vector3(w + border * 2f, h + border * 2f, 0.03f * k);
        var quad = Prim(PrimitiveType.Quad, "Face", g, Vector3.zero, Vector3.one, face);
        quad.transform.localPosition = new Vector3(0f, 0f, -0.037f * k);
        quad.transform.localScale = new Vector3(w, h, 1f);
    }

    static List<Vector2> Profile(System.Action<List<Vector2>> build)
    {
        var p = new List<Vector2>();
        build(p);
        return p;
    }

    static bool FreeFloor(Vector3 p, float radius, float height, float k)
    {
        Physics.SyncTransforms();
        return !Physics.CheckCapsule(p + Vector3.up * (radius + 0.08f * k), p + Vector3.up * Mathf.Max(height, radius * 2f + 0.1f), radius, ~0, QueryTriggerInteraction.Ignore);
    }

    // ============================== bar, bookshelves, exit sign ==============================

    /// <summary>
    /// Black marble bar counter parallel to one wall of the counter area, with an aisle behind it,
    /// a back bar (cabinet, steel shelves with bottles and cups, espresso machine), a chalk menu
    /// board and bar stools. Skips walls where it would block the exit, the alarm, the player's
    /// start point or the customers' evacuation point.
    /// </summary>
    static bool BuildBar(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float ceilY, float k,
                         Dictionary<string, ModelEntry> manifest, List<(WallFace face, float along)> used, Material black, Material brass, List<string> log)
    {
        if (!zones.TryGetValue("PayArea", out var pay)) return false;
        var exitT = GameObject.Find("ExitPoint");
        var alarmT = GameObject.Find("FireAlarm");
        var spawnT = GameObject.Find("RestaurantSpawn");
        // aisle = wall to the back of the counter: back cabinet (0.55 m) + a 1.3 m walkway for staff.
        float aisle = 1.85f * k, depth = 0.7f * k, height = 1.08f * k;

        WallFace face = null; float len = 0f; Vector3 center = default;
        bool Valid(WallFace f, Vector3 c, float l)
        {
            var rot = Quaternion.LookRotation(f.normal);
            // Whole footprint (plus the stools in front) inside the counter area.
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                Vector3 p = c + rot * new Vector3(corner.x * l * 0.5f, 0f, corner.y * (depth * 0.5f + (corner.y > 0 ? 0.6f * k : 0f)));
                if (p.x < pay.min.x || p.x > pay.max.x || p.z < pay.min.z || p.z > pay.max.z) return false;
            }
            // Keep clear of the exit, the alarm, the start point and the customers' route point (centre of the area).
            float Clear(Vector3 p)
            {
                Vector3 local = Quaternion.Inverse(rot) * (p - c);
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - l * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(local.z) - depth * 0.5f);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
            if (exitT != null && Clear(exitT.transform.position) < 2.2f * k) return false;
            if (alarmT != null && Clear(alarmT.transform.position) < 1.6f * k) return false;
            if (spawnT != null && Clear(spawnT.transform.position) < 0.9f * k) return false;
            if (Clear(pay.center) < 0.8f * k) return false;
            // Nothing else standing on the counter or in the staff aisle behind it.
            float zBack = -(aisle + depth * 0.5f) + 0.05f * k, zFront = depth * 0.5f;
            Vector3 boxC = c + rot * new Vector3(0f, 0.7f * k, (zBack + zFront) * 0.5f);
            Physics.SyncTransforms();
            foreach (var col in Physics.OverlapBox(boxC, new Vector3(l * 0.5f, 0.5f * k, (zFront - zBack) * 0.5f), rot, ~0, QueryTriggerInteraction.Ignore))
                if (col.gameObject != f.wall.gameObject) return false;
            return true;
        }
        // Longest counter first (up to 7.5 m, leaving 0.8 m at each end to walk in), sliding along the wall if needed.
        foreach (var f in faces)
        {
            if (f.zone != "PayArea" || face != null) continue;
            for (float l = Mathf.Min(f.length - 1.6f * k, 7.5f * k); l >= 2.4f * k && face == null; l -= 0.5f * k)
            {
                float slack = Mathf.Max(0f, (f.length - l) * 0.5f - 0.8f * k);
                foreach (float off in new[] { 0f, -slack, slack, -slack * 0.5f, slack * 0.5f })
                {
                    Vector3 c = f.center + f.along * off + f.normal * (aisle + depth * 0.5f); c.y = floorY;
                    if (!Valid(f, c, l)) continue;
                    face = f; len = l; center = c;
                    break;
                }
            }
        }
        if (face == null) return false;

        var bar = new GameObject("Bar").transform;
        bar.SetParent(root, false);
        bar.position = center;
        bar.rotation = Quaternion.LookRotation(face.normal);   // local +z: customer side, local -z: towards the wall
        used.Add((face, Vector3.Dot(center - face.center, face.along)));

        var marbleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/black_marble.png");
        var marble = Tri("Decor_BlackMarble", marbleTex, Color.white, 1.6f * k, 0.72f);
        var marbleTop = Tri("Decor_BlackMarbleTop", marbleTex, Color.white, 1.4f * k, 0.88f);
        var oak = Solid("Decor_Oak", new Color(0.62f, 0.42f, 0.25f), 0f, 0.45f);
        var steel = Solid("Decor_DuctSteel", new Color(0.78f, 0.79f, 0.8f), 0.9f, 0.55f);

        GameObject Box(string n, Transform parent, Vector3 local, Vector3 size, Material m, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        // Counter: marble body (solid), glossy top, black kick plate, black pipe foot rail.
        Box("Counter", bar, new Vector3(0f, (height - 0.06f * k) * 0.5f, 0f), new Vector3(len, height - 0.06f * k, depth), marble, true);
        Box("Top", bar, new Vector3(0f, height - 0.03f * k, 0.02f * k), new Vector3(len + 0.1f * k, 0.06f * k, depth + 0.14f * k), marbleTop);
        Box("Kick", bar, new Vector3(0f, 0.05f * k, depth * 0.5f - 0.02f * k), new Vector3(len - 0.02f * k, 0.1f * k, 0.05f * k), black);
        var rail = Box("FootRail", bar, new Vector3(0f, 0.24f * k, depth * 0.5f + 0.16f * k), Vector3.one, black);
        Object.DestroyImmediate(rail.GetComponent<MeshFilter>()); Object.DestroyImmediate(rail.GetComponent<MeshRenderer>());
        var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(pipe.GetComponent<Collider>());
        pipe.name = "Pipe"; pipe.transform.SetParent(rail.transform, false);
        rail.transform.localScale = Vector3.one;
        pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        pipe.transform.localScale = new Vector3(0.05f * k, len * 0.5f, 0.05f * k);
        pipe.GetComponent<Renderer>().sharedMaterial = black;

        // Back bar against the wall: black cabinet with an oak top, steel shelves with bottles and cups.
        float wallZ = -(aisle + depth * 0.5f);   // the wall, in bar-local z
        Box("BackCabinet", bar, new Vector3(0f, 0.45f * k, wallZ + 0.28f * k), new Vector3(len, 0.9f * k, 0.55f * k), black, true);
        Box("BackTop", bar, new Vector3(0f, 0.92f * k, wallZ + 0.29f * k), new Vector3(len + 0.04f * k, 0.04f * k, 0.6f * k), oak);
        float[] shelfY = { 1.5f * k, 1.95f * k, 2.4f * k };
        foreach (float sx in new[] { -len * 0.5f + 0.03f * k, len * 0.5f - 0.03f * k })
            Box("Upright", bar, new Vector3(sx, 1.95f * k, wallZ + 0.15f * k), new Vector3(0.04f * k, 1.1f * k, 0.04f * k), black);
        var rng = new System.Random(5);
        var bottleMesh = Team12MeshKit.Lathe("Decor_Bottle", ProfileOf(0f, 0f, 0.035f, 0f, 0.037f, 0.005f, 0.037f, 0.16f, 0.03f, 0.2f, 0.012f, 0.23f, 0.012f, 0.28f, 0.014f, 0.285f, 0f, 0.285f), 20);
        var jarMesh = Team12MeshKit.Lathe("Decor_Jar", ProfileOf(0f, 0f, 0.045f, 0f, 0.048f, 0.01f, 0.048f, 0.12f, 0.04f, 0.13f, 0.04f, 0.15f, 0f, 0.15f), 20);
        var mugMesh = Team12MeshKit.Lathe("Decor_Mug", ProfileOf(0f, 0f, 0.035f, 0f, 0.04f, 0.01f, 0.042f, 0.09f, 0.036f, 0.09f, 0.034f, 0.015f, 0f, 0.015f), 20);
        Material[] glass =
        {
            Solid("Decor_GlassAmber", new Color(0.45f, 0.22f, 0.06f), 0.1f, 0.92f),
            Solid("Decor_GlassGreen", new Color(0.1f, 0.3f, 0.15f), 0.1f, 0.92f),
            Solid("Decor_GlassClear", new Color(0.6f, 0.68f, 0.7f), 0.3f, 0.95f),
            Solid("Decor_GlassBrown", new Color(0.25f, 0.12f, 0.05f), 0.1f, 0.92f),
        };
        var ceramic = Solid("Decor_Ceramic", new Color(0.93f, 0.92f, 0.9f), 0f, 0.7f);
        var beans = Solid("Decor_CoffeeBeans", new Color(0.22f, 0.12f, 0.06f), 0f, 0.3f);
        foreach (float y in shelfY)
        {
            Box("Shelf", bar, new Vector3(0f, y, wallZ + 0.16f * k), new Vector3(len, 0.035f * k, 0.32f * k), black);
            for (float x = -len * 0.5f + 0.15f * k; x < len * 0.5f - 0.1f * k; x += (0.09f + (float)rng.NextDouble() * 0.08f) * k)
            {
                Vector3 p = bar.TransformPoint(new Vector3(x, y + 0.0175f * k, wallZ + 0.16f * k));
                double roll = rng.NextDouble();
                if (roll < 0.55) Team12MeshKit.Place("Bottle", bar, bottleMesh, glass[rng.Next(glass.Length)], Vector3.zero, k).transform.position = p;
                else if (roll < 0.8) { var j = Team12MeshKit.Place("Jar", bar, jarMesh, glass[2], Vector3.zero, k); j.transform.position = p;
                                       Team12MeshKit.Place("Beans", j.transform, jarMesh, beans, Vector3.zero, 0.92f).transform.localPosition = new Vector3(0f, 0.004f, 0f); }
                else if (roll < 0.95) Team12MeshKit.Place("Mug", bar, mugMesh, ceramic, Vector3.zero, k).transform.position = p;
            }
        }

        // Espresso machine on the back counter (stainless body, black top, two group heads).
        var esp = new GameObject("EspressoMachine").transform;
        esp.SetParent(bar, false);
        esp.localPosition = new Vector3(-len * 0.22f, 0.94f * k, wallZ + 0.3f * k);
        Box("Body", esp, new Vector3(0f, 0.22f * k, 0f), new Vector3(0.75f * k, 0.44f * k, 0.48f * k), steel);
        Box("Top", esp, new Vector3(0f, 0.455f * k, 0f), new Vector3(0.77f * k, 0.03f * k, 0.5f * k), black);
        Box("DripTray", esp, new Vector3(0f, 0.02f * k, 0.28f * k), new Vector3(0.66f * k, 0.04f * k, 0.12f * k), black);
        foreach (float gx in new[] { -0.18f * k, 0.18f * k })
        {
            var head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.name = "GroupHead"; head.transform.SetParent(esp, false);
            head.transform.localPosition = new Vector3(gx, 0.27f * k, 0.27f * k);
            head.transform.localScale = new Vector3(0.1f * k, 0.03f * k, 0.1f * k);
            head.GetComponent<Renderer>().sharedMaterial = steel;
            Box("Handle", esp, new Vector3(gx, 0.25f * k, 0.38f * k), new Vector3(0.03f * k, 0.03f * k, 0.18f * k), black);
            Team12MeshKit.Place("Cup", esp, mugMesh, ceramic, new Vector3(gx, 0.04f * k, 0.28f * k), k * 0.8f);
        }
        for (int i = 0; i < 4; i++)
            Team12MeshKit.Place("CupOnTop", esp, mugMesh, ceramic, new Vector3(-0.24f * k + i * 0.16f * k, 0.47f * k, 0f), k * 0.8f);

        // Chalk menu board above the shelves.
        MenuBoard(bar, new Vector3(-len * 0.2f, 2.95f * k, wallZ + 0.03f * k), Mathf.Min(len * 0.48f, 2.0f * k), 0.85f * k, k, black);

        // Bar stools on the customer side.
        var stoolModel = Model(manifest, "bar_chair_round_01");
        int stools = Mathf.Clamp(Mathf.FloorToInt(len / (0.85f * k)), 2, 5);
        for (int i = 0; i < stools && stoolModel != null; i++)
        {
            float x = -len * 0.5f + len * (i + 0.5f) / stools;
            var stool = Instance(stoolModel, bar);
            stool.name = "BarStool";
            stool.transform.position = bar.TransformPoint(new Vector3(x, 0f, depth * 0.5f + 0.5f * k));
            stool.transform.rotation = Quaternion.LookRotation(-face.normal) * stool.transform.rotation;
            FitHeight(stool, 0.82f * k);
            PlaceBottomAt(stool, floorY);
            ApplyMaterials(stool, manifest, "bar_chair_round_01");
        }

        // A warm light over the bar.
        // A row of Edison bulbs right above the counter, and warm light over each half of the bar.
        int nb = Mathf.Max(3, Mathf.RoundToInt(len / (0.9f * k)));
        for (int i = 0; i < nb; i++)
        {
            Vector3 lp = new Vector3(-len * 0.5f + len * (i + 0.5f) / nb, 2.45f * k + (i % 2) * 0.16f * k, 0f);
            HangBulb(bar, bar.TransformPoint(lp), k, brass, black);
        }
        foreach (float sx in new[] { -0.27f, 0.27f })
        {
            AddPoint(bar, "BarLight", bar.TransformPoint(new Vector3(len * sx, 2.3f * k, -0.2f * k)), Mathf.Max(4.5f * k, len * 0.6f), 1.7f, LampColor);
            AddPoint(bar, "BackBarLight", bar.TransformPoint(new Vector3(len * sx, 2.1f * k, -aisle)), 3.5f * k, 1.1f, LampColor);
        }
        DressCounter(bar, len, depth, height, wallZ, k, manifest, black, brass);
        return true;
    }

    /// <summary>Profile from flat (r, y) pairs.</summary>
    static List<Vector2> ProfileOf(params float[] ry)
    {
        var p = new List<Vector2>();
        for (int i = 0; i + 1 < ry.Length; i += 2) p.Add(new Vector2(ry[i], ry[i + 1]));
        return p;
    }

    /// <summary>Black chalk board with an oak frame and the cat café menu written on it.</summary>
    static void MenuBoard(Transform parent, Vector3 local, float w, float h, float k, Material black)
    {
        var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(board.GetComponent<Collider>());
        board.name = "MenuBoard";
        board.transform.SetParent(parent, false);
        board.transform.localPosition = local;
        board.transform.localScale = new Vector3(w, h, 0.04f * k);
        board.GetComponent<Renderer>().sharedMaterial = Solid("Decor_Chalkboard", new Color(0.09f, 0.1f, 0.1f), 0f, 0.15f);
        var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(frame.GetComponent<Collider>());
        frame.name = "MenuFrame";
        frame.transform.SetParent(parent, false);
        frame.transform.localPosition = local - new Vector3(0f, 0f, 0.01f * k);
        frame.transform.localScale = new Vector3(w + 0.08f * k, h + 0.08f * k, 0.03f * k);
        frame.GetComponent<Renderer>().sharedMaterial = Solid("Decor_Oak", new Color(0.62f, 0.42f, 0.25f), 0f, 0.45f);

        // Text on a world-space canvas facing the room (+z of the parent).
        var cgo = new GameObject("MenuText", typeof(RectTransform));
        cgo.transform.SetParent(parent, false);
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)cgo.transform;
        float unit = 0.002f * k;
        rt.localPosition = local + new Vector3(0f, 0f, 0.025f * k);
        rt.localRotation = Quaternion.Euler(0f, 180f, 0f);   // canvas faces its -z; turn it to face the room
        rt.localScale = Vector3.one * unit;
        rt.sizeDelta = new Vector2(w / unit, h / unit);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        void Line(string text, int size, Color c, float y0, float y1, TextAnchor anchor)
        {
            var t = new GameObject("Line", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
            t.transform.SetParent(cgo.transform, false);
            var r = t.rectTransform;
            r.anchorMin = new Vector2(0.06f, y0); r.anchorMax = new Vector2(0.94f, y1); r.offsetMin = r.offsetMax = Vector2.zero;
            t.font = font; t.text = text; t.fontSize = size; t.color = c; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        }
        var chalk = new Color(0.93f, 0.92f, 0.86f);
        var gold = new Color(0.95f, 0.75f, 0.4f);
        Line("MEOW CAFÉ  ·  貓咪咖啡", 64, gold, 0.78f, 0.98f, TextAnchor.MiddleCenter);
        Line("貓掌拿鐵  Paw Latte\n焦糖瑪奇朵  Caramel Macchiato\n冷萃咖啡  Cold Brew", 40, chalk, 0.12f, 0.74f, TextAnchor.UpperLeft);
        Line("150\n160\n140", 40, chalk, 0.12f, 0.74f, TextAnchor.UpperRight);
    }

    /// <summary>Steel-frame shelving unit against a wall, with books and small plants on its shelves.</summary>
    static bool Bookshelf(Transform root, WallFace f, float along, float floorY, float k, Dictionary<string, ModelEntry> manifest, string id, bool stock = false)
    {
        var model = Model(manifest, id);
        if (model == null) return false;
        Vector3 basePos = f.center + f.along * along + f.normal * 0.3f * k; basePos.y = floorY;
        if (Mathf.Abs(along) + 0.8f * k > f.length * 0.5f) return false;
        var rot = Quaternion.LookRotation(f.normal);
        Physics.SyncTransforms();
        foreach (var col in Physics.OverlapBox(basePos + Vector3.up * 1.05f * k, new Vector3(0.7f * k, 0.9f * k, 0.25f * k), rot, ~0, QueryTriggerInteraction.Ignore))
            if (col.gameObject != f.wall.gameObject) return false;

        var shelf = Instance(model, root);
        shelf.name = stock ? "StorageShelf" : "Bookshelf";
        shelf.transform.position = basePos;
        shelf.transform.rotation = rot * shelf.transform.rotation;
        // Long side along the wall.
        var b = Encapsulate(shelf.GetComponentsInChildren<Renderer>());
        float alongSize = Mathf.Abs(Vector3.Dot(b.size, f.along)), outSize = Mathf.Abs(Vector3.Dot(b.size, f.normal));
        if (outSize > alongSize) shelf.transform.rotation = Quaternion.AngleAxis(90f, Vector3.up) * shelf.transform.rotation;
        FitHeight(shelf, 1.95f * k);
        PlaceBottomAt(shelf, floorY);
        // Back against the wall.
        b = Encapsulate(shelf.GetComponentsInChildren<Renderer>());
        float backGap = Vector3.Dot(b.center - f.center, f.normal) - Mathf.Abs(Vector3.Dot(b.extents, f.normal));
        shelf.transform.position -= f.normal * (backGap - 0.03f * k);
        ApplyMaterials(shelf, manifest, id);
        b = Encapsulate(shelf.GetComponentsInChildren<Renderer>());

        // Find the shelf boards: temporary mesh colliders + rays down through the unit.
        var temp = new List<MeshCollider>();
        foreach (var mf in shelf.GetComponentsInChildren<MeshFilter>())
            if (mf.sharedMesh != null) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc); }
        Physics.SyncTransforms();
        var levels = new List<float>();
        foreach (var hit in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 0.2f * k, b.center.z), Vector3.down, b.size.y + 0.4f * k))
        {
            if (!hit.collider.transform.IsChildOf(shelf.transform)) continue;
            if (hit.point.y < floorY + 0.15f * k || hit.point.y > b.max.y - 0.05f * k) continue;
            bool dup = false;
            foreach (var y in levels) if (Mathf.Abs(y - hit.point.y) < 0.15f * k) dup = true;
            if (!dup) levels.Add(hit.point.y);
        }
        foreach (var mc in temp) Object.DestroyImmediate(mc);
        if (levels.Count < 2) levels = ShelfLevels(shelf, b, floorY, k);   // the rays missed the boards: read them from the mesh
        levels.Sort();
        // A plain box (world-aligned, like the walls) so the player can't walk through the shelf.
        var blocker = new GameObject("BookshelfBlocker", typeof(BoxCollider));
        blocker.transform.SetParent(root, false);
        blocker.transform.position = b.center;
        blocker.GetComponent<BoxCollider>().size = b.size;

        var books = Model(manifest, "book_encyclopedia_set_01");
        var pot = Model(manifest, "potted_plant_04");
        float width = Mathf.Abs(Vector3.Dot(b.size, f.along));
        int n = 0;
        foreach (float y in levels)
        {
            for (int s = -1; s <= 1; s += stock ? 1 : 2)   // storage: three things per board
            {
                Vector3 p = b.center + f.along * (s * width * (stock ? 0.3f : 0.22f)); p.y = y;
                if (stock)
                {
                    // Storage shelf: boxes, crates, cans and dry food instead of books.
                    string[] ids = { "cardboard_box_01", "russian_food_cans_01", "plastic_crate_01", "long_life_food", "CheeseBox_01", "plastic_container", "drain_cleaner", "plastic_crate_03" };
                    float[] hs = { 0.28f, 0.14f, 0.22f, 0.2f, 0.12f, 0.2f, 0.25f, 0.24f };
                    int pick = (n * 5 + id.Length) % ids.Length;
                    n++;
                    var sm = Model(manifest, ids[pick]);
                    if (sm == null) continue;
                    var st = Instance(sm, shelf.transform);
                    st.transform.position = p;
                    st.transform.rotation = Quaternion.LookRotation(f.along) * st.transform.rotation;
                    FitHeight(st, hs[pick] * k);
                    var sb2 = Encapsulate(st.GetComponentsInChildren<Renderer>());
                    float lim = Mathf.Min(width * 0.3f, Mathf.Abs(Vector3.Dot(b.size, f.normal)) * 0.95f);
                    if (Mathf.Max(sb2.size.x, sb2.size.z) > lim) st.transform.localScale *= lim / Mathf.Max(sb2.size.x, sb2.size.z);
                    PlaceBottomAt(st, y);
                    ApplyMaterials(st, manifest, ids[pick]);
                    continue;
                }
                bool usePlant = false;   // the pot lay on its side and floated above the board: books only
                var item = usePlant ? Instance(pot, shelf.transform) : (books != null ? Instance(books, shelf.transform) : null);
                n++;
                if (item == null) continue;
                item.transform.position = p;
                item.transform.rotation = Quaternion.LookRotation(f.along) * item.transform.rotation;
                FitHeight(item, (usePlant ? 0.3f : 0.26f) * k);
                var ib = Encapsulate(item.GetComponentsInChildren<Renderer>());
                if (Mathf.Max(ib.size.x, ib.size.z) > width * 0.42f) item.transform.localScale *= width * 0.42f / Mathf.Max(ib.size.x, ib.size.z);
                PlaceBottomAt(item, y);
                ApplyMaterials(item, manifest, usePlant ? "potted_plant_04" : "book_encyclopedia_set_01");
            }
        }
        return true;
    }

    /// <summary>Green "EXIT 出口" sign above the entrance, facing into the room.</summary>
    static void ExitSign(Transform parent, Vector3 pos, Vector3 inward, float k)
    {
        var g = new GameObject("ExitSign").transform;
        g.SetParent(parent, false);
        g.position = pos;
        g.rotation = Quaternion.LookRotation(inward);   // +z faces the room
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(box.GetComponent<Collider>());
        box.transform.SetParent(g, false);
        box.transform.localScale = new Vector3(0.9f * k, 0.32f * k, 0.08f * k);
        box.GetComponent<Renderer>().sharedMaterial = Glow("Decor_ExitGreen", new Color(0.05f, 0.75f, 0.3f), 1.6f);
        var cgo = new GameObject("ExitText", typeof(RectTransform));
        cgo.transform.SetParent(g, false);
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)cgo.transform;
        float unit = 0.002f * k;
        rt.localPosition = new Vector3(0f, 0f, 0.045f * k);
        rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
        rt.localScale = Vector3.one * unit;
        rt.sizeDelta = new Vector2(0.9f * k / unit, 0.32f * k / unit);
        var t = new GameObject("Text", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
        t.transform.SetParent(cgo.transform, false);
        var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = "出口  EXIT"; t.fontSize = 90; t.fontStyle = FontStyle.Bold; t.color = Color.white;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    // ============================== entrance, counter dressing, kitchen ==============================

    static Material GlassMat()
    {
        var m = GetMat("Decor_Glass", Shader.Find("Standard"));
        m.SetFloat("_Mode", 3f);   // Transparent
        m.SetInt("_SrcBlend", (int)BlendMode.One);
        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON");
        m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetOverrideTag("RenderType", "Transparent");
        m.color = new Color(0.55f, 0.62f, 0.66f, 0.22f);
        m.SetFloat("_Metallic", 0.2f);
        m.SetFloat("_Glossiness", 0.95f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Cube(string n, Transform parent, Vector3 local, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static GameObject Cyl(string n, Transform parent, Vector3 local, Vector3 size, Material m, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = n;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    /// <summary>Floor-to-ceiling steel and glass front: double glass doors, side lights, transom, brass pull handles.</summary>
    static void Shopfront(Transform root, Vector3 baseC, Vector3 inward, float width, float height, float k, Material steel, Material brass, Material glass)
    {
        var g = new GameObject("Shopfront").transform;
        g.SetParent(root, false);
        g.position = baseC;
        g.rotation = Quaternion.LookRotation(inward);   // local x along the opening, +z into the room
        float bar = 0.08f * k, depth = 0.14f * k;
        float doorW = Mathf.Min(2.0f * k, width * 0.55f), doorH = 2.6f * k;

        // Glass in a rectangle, split into cells no wider/taller than maxCell, with mullions between.
        void Panel(float x0, float x1, float y0, float y1, float maxW, float maxH)
        {
            Cube("Glass", g, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f), new Vector3(x1 - x0, y1 - y0, 0.02f * k), glass);
            int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / maxW)), ny = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / maxH));
            for (int i = 1; i < nx; i++) Cube("Mullion", g, new Vector3(x0 + (x1 - x0) * i / nx, (y0 + y1) * 0.5f, 0f), new Vector3(bar * 0.6f, y1 - y0, depth * 0.7f), steel);
            for (int j = 1; j < ny; j++) Cube("Mullion", g, new Vector3((x0 + x1) * 0.5f, y0 + (y1 - y0) * j / ny, 0f), new Vector3(x1 - x0, bar * 0.6f, depth * 0.7f), steel);
        }
        float hw = width * 0.5f, hd = doorW * 0.5f;
        // Outer frame, threshold, transom bar.
        Cube("Jamb", g, new Vector3(-hw + bar * 0.5f, height * 0.5f, 0f), new Vector3(bar, height, depth), steel);
        Cube("Jamb", g, new Vector3(hw - bar * 0.5f, height * 0.5f, 0f), new Vector3(bar, height, depth), steel);
        Cube("Head", g, new Vector3(0f, height - bar * 0.5f, 0f), new Vector3(width, bar, depth), steel);
        Cube("Threshold", g, new Vector3(0f, 0.015f * k, 0f), new Vector3(width, 0.03f * k, depth * 1.6f), steel);
        Cube("Transom", g, new Vector3(0f, doorH, 0f), new Vector3(width, bar * 1.4f, depth), steel);
        // Side lights and the glass above the transom.
        if (hw - hd > 0.2f * k)
        {
            Panel(-hw + bar, -hd, 0.03f * k, doorH, 1.1f * k, 1.4f * k);
            Panel(hd, hw - bar, 0.03f * k, doorH, 1.1f * k, 1.4f * k);
        }
        Panel(-hw + bar, hw - bar, doorH, height - bar, 1.1f * k, 1.2f * k);
        // Two door leaves: steel frames around glass, brass pull handles on the room side.
        // Each leaf is its own object with its pivot on the hinge (outer edge), named DoorLeaf_L / DoorLeaf_R,
        // so ExitDoor can swing them open (outwards) when the player escapes.
        foreach (float sgn in new[] { -1f, 1f })
        {
            var leaf = new GameObject(sgn < 0 ? "DoorLeaf_L" : "DoorLeaf_R").transform;
            leaf.SetParent(g, false);
            leaf.localPosition = new Vector3(sgn * hd, 0f, 0f);
            Vector3 L(float x, float y, float z) => new Vector3(x - sgn * hd, y, z);
            float x0 = sgn < 0 ? -hd : 0f, x1 = sgn < 0 ? 0f : hd, cx = (x0 + x1) * 0.5f, w = x1 - x0;
            Cube("DoorGlass", leaf, L(cx, doorH * 0.5f, 0.01f * k), new Vector3(w, doorH, 0.02f * k), glass);
            Cube("DoorStile", leaf, L(x0 + bar * 0.5f, doorH * 0.5f, 0.01f * k), new Vector3(bar, doorH, depth * 0.6f), steel);
            Cube("DoorStile", leaf, L(x1 - bar * 0.5f, doorH * 0.5f, 0.01f * k), new Vector3(bar, doorH, depth * 0.6f), steel);
            Cube("DoorRail", leaf, L(cx, 0.1f * k, 0.01f * k), new Vector3(w, 0.2f * k, depth * 0.6f), steel);
            Cube("DoorRail", leaf, L(cx, doorH - bar * 0.5f, 0.01f * k), new Vector3(w, bar, depth * 0.6f), steel);
            Cyl("PullHandle", leaf, L(sgn * 0.14f * k, 1.15f * k, 0.12f * k),   // next to the meeting stiles
                new Vector3(0.035f * k, 0.55f * k, 0.035f * k), brass);
        }
    }

    /// <summary>A small white lucky cat (maneki-neko) with a waving paw, red collar and gold bell.</summary>
    static void LuckyCat(Transform parent, Vector3 local, float size, Material white, Material red, Material gold)
    {
        var c = new GameObject("LuckyCat").transform;
        c.SetParent(parent, false);
        c.localPosition = local;
        GameObject Ball(string n, Vector3 p, Vector3 s, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = n; go.transform.SetParent(c, false);
            go.transform.localPosition = p * size; go.transform.localScale = s * size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }
        Ball("Body", new Vector3(0f, 0.32f, 0f), new Vector3(0.62f, 0.66f, 0.52f), white);
        Ball("Head", new Vector3(0f, 0.8f, 0.04f), new Vector3(0.56f, 0.48f, 0.48f), white);
        foreach (float sx in new[] { -1f, 1f })
        {
            var ear = Cube("Ear", c, new Vector3(sx * 0.17f, 1.0f, 0.04f) * size, new Vector3(0.14f, 0.14f, 0.08f) * size, white);
            ear.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Ball("Eye", new Vector3(sx * 0.1f, 0.83f, 0.27f), new Vector3(0.06f, 0.04f, 0.03f), red == null ? white : Solid("Decor_Ink", new Color(0.05f, 0.05f, 0.05f), 0f, 0.6f));
        }
        Cyl("Collar", c, new Vector3(0f, 0.58f, 0.02f) * size, new Vector3(0.48f, 0.03f, 0.42f) * size, red);
        Ball("Bell", new Vector3(0f, 0.53f, 0.24f), new Vector3(0.1f, 0.1f, 0.1f), gold);
        Cyl("Coin", c, new Vector3(-0.13f, 0.3f, 0.27f) * size, new Vector3(0.22f, 0.02f, 0.22f) * size, gold, Quaternion.Euler(90f, 0f, 0f));
        // Raised paw on a pivot at the shoulder, waving.
        var pivot = new GameObject("PawPivot").transform;
        pivot.SetParent(c, false);
        pivot.localPosition = new Vector3(0.24f, 0.5f, 0.08f) * size;
        var paw = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Object.DestroyImmediate(paw.GetComponent<Collider>());
        paw.name = "Paw"; paw.transform.SetParent(pivot, false);
        paw.transform.localPosition = new Vector3(0f, 0.16f, 0f) * size;
        paw.transform.localScale = new Vector3(0.14f, 0.18f, 0.14f) * size;
        paw.GetComponent<Renderer>().sharedMaterial = white;
        var wig = pivot.gameObject.AddComponent<Wiggle>();
        wig.axis = Vector3.right; wig.angle = 30f; wig.speed = 3.5f;
    }

    /// <summary>Everything that makes the bar a proper cat-café counter: cash register, pastry case, lucky cat, tips, neon sign...</summary>
    static void DressCounter(Transform bar, float len, float depth, float height, float wallZ, float k, Dictionary<string, ModelEntry> manifest, Material black, Material brass)
    {
        var ceramic = Solid("Decor_Ceramic", new Color(0.93f, 0.92f, 0.9f), 0f, 0.7f);
        var red = Solid("Decor_LuckyRed", new Color(0.75f, 0.08f, 0.08f), 0f, 0.6f);
        var glass = GlassMat();
        var led = Glow("Decor_CounterLED", new Color(1f, 0.75f, 0.45f), 2.2f);
        var marbleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/black_marble.png");
        var oak = Solid("Decor_Oak", new Color(0.62f, 0.42f, 0.25f), 0f, 0.45f);
        var kraft = Solid("Decor_Kraft", new Color(0.62f, 0.47f, 0.31f), 0f, 0.2f);
        float top = height;   // counter top surface (bar-local y)

        // Warm LED strip under the overhang and a brass line along the front.
        Cube("LEDStrip", bar, new Vector3(0f, top - 0.075f * k, depth * 0.5f + 0.055f * k), new Vector3(len - 0.1f * k, 0.012f * k, 0.012f * k), led);
        Cube("BrassLine", bar, new Vector3(0f, top - 0.16f * k, depth * 0.5f + 0.002f * k), new Vector3(len - 0.02f * k, 0.02f * k, 0.01f * k), brass);
        AddPoint(bar, "UnderGlow", bar.TransformPoint(new Vector3(0f, 0.6f * k, depth * 0.5f + 0.4f * k)), 1.8f * k, 0.8f, LampColor);

        GameObject Put(string id, Vector3 local, float h, float yaw = 0f)
        {
            var model = Model(manifest, id);
            if (model == null) return null;
            var go = Instance(model, bar);
            go.transform.position = bar.TransformPoint(local);
            go.transform.rotation = bar.rotation * Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            FitHeight(go, h);
            PlaceBottomAt(go, bar.TransformPoint(local).y);
            ApplyMaterials(go, manifest, id);
            return go;
        }

        // Cash register (facing the cashier side) with a card reader, tip jar and napkins beside it.
        Put("CashRegister_01", new Vector3(len * 0.28f, top, -0.02f * k), 0.32f * k, -90f);   // the model faces sideways: keys towards the cashier
        Cube("CardReader", bar, new Vector3(len * 0.28f + 0.3f * k, top + 0.05f * k, 0.12f * k), new Vector3(0.08f * k, 0.1f * k, 0.12f * k), black);
        var jarMesh = Team12MeshKit.Lathe("Decor_Jar", ProfileOf(0f, 0f, 0.045f, 0f, 0.048f, 0.01f, 0.048f, 0.12f, 0.04f, 0.13f, 0.04f, 0.15f, 0f, 0.15f), 20);
        Team12MeshKit.Place("TipJar", bar, jarMesh, glass, new Vector3(len * 0.12f, top, 0.18f * k), k * 1.2f);
        Team12MeshKit.Place("Coins", bar, jarMesh, brass, new Vector3(len * 0.12f, top + 0.004f * k, 0.18f * k), k * 1.0f).transform.localScale = new Vector3(k, k * 0.25f, k);
        Cube("NapkinHolder", bar, new Vector3(len * 0.04f, top + 0.06f * k, 0.18f * k), new Vector3(0.14f * k, 0.12f * k, 0.06f * k), black);
        Cube("Napkins", bar, new Vector3(len * 0.04f, top + 0.08f * k, 0.18f * k), new Vector3(0.12f * k, 0.12f * k, 0.04f * k), ceramic);

        // Pastry display case: glass box with a marble base, two tiers of cakes and a small light.
        var caseT = new GameObject("PastryCase").transform;
        caseT.SetParent(bar, false);
        caseT.localPosition = new Vector3(-len * 0.26f, top, 0.02f * k);
        float cw = Mathf.Min(1.1f * k, len * 0.32f), cd = 0.5f * k, ch = 0.5f * k;
        Cube("Base", caseT, new Vector3(0f, 0.03f * k, 0f), new Vector3(cw, 0.06f * k, cd), Tri("Decor_BlackMarbleTop", marbleTex, Color.white, 1.4f * k, 0.88f));
        Cube("Front", caseT, new Vector3(0f, ch * 0.5f + 0.03f * k, cd * 0.5f), new Vector3(cw, ch, 0.01f * k), glass);
        Cube("Back", caseT, new Vector3(0f, ch * 0.5f + 0.03f * k, -cd * 0.5f), new Vector3(cw, ch, 0.01f * k), glass);
        Cube("Top", caseT, new Vector3(0f, ch + 0.03f * k, 0f), new Vector3(cw, 0.01f * k, cd), glass);
        Cube("SideL", caseT, new Vector3(-cw * 0.5f, ch * 0.5f + 0.03f * k, 0f), new Vector3(0.01f * k, ch, cd), glass);
        Cube("SideR", caseT, new Vector3(cw * 0.5f, ch * 0.5f + 0.03f * k, 0f), new Vector3(0.01f * k, ch, cd), glass);
        foreach (var (y, z) in new[] { (ch + 0.03f * k, cd * 0.5f), (ch + 0.03f * k, -cd * 0.5f), (0.06f * k, cd * 0.5f) })
            Cube("Frame", caseT, new Vector3(0f, y, z), new Vector3(cw, 0.015f * k, 0.015f * k), brass);
        Cube("Tier", caseT, new Vector3(0f, 0.28f * k, -0.05f * k), new Vector3(cw - 0.04f * k, 0.01f * k, cd * 0.55f), glass);
        string[] cakes = { "strawberry_chocolate_cake", "carrot_cake", "croissant" };
        for (int i = 0; i < 3; i++)
        {
            float x = -cw * 0.33f + cw * 0.33f * i;
            var plate = Team12MeshKit.Place("CakePlate", caseT, jarMesh, ceramic, new Vector3(x, 0.06f * k, 0.08f * k), k);
            plate.transform.localScale = new Vector3(k * 2.2f, k * 0.06f, k * 2.2f);
            var cake = Put(cakes[i], caseT.localPosition + new Vector3(x, 0.07f * k, 0.08f * k), (i == 2 ? 0.07f : 0.13f) * k, i * 40f);
            if (cake != null) cake.transform.SetParent(caseT, true);
            var cake2 = Put(cakes[(i + 1) % 3], caseT.localPosition + new Vector3(x, 0.29f * k, -0.05f * k), (i == 1 ? 0.07f : 0.11f) * k, i * 70f);
            if (cake2 != null) cake2.transform.SetParent(caseT, true);
        }
        AddPoint(caseT, "CaseLight", caseT.TransformPoint(new Vector3(0f, ch - 0.05f * k, 0f)), 0.9f * k, 1.2f, new Color(1f, 0.9f, 0.75f));

        // Lucky cat waving at customers, at the end of the counter, plus a small plant.
        LuckyCat(bar, new Vector3(len * 0.45f, top, 0.12f * k), 0.32f * k, ceramic, red, brass);
        Put("potted_plant_04", new Vector3(-len * 0.46f, top, 0.05f * k), 0.38f * k);

        // Back counter: coffee bean bags, a grinder, a tea set.
        for (int i = 0; i < 4; i++)
        {
            var bag = Cube("CoffeeBag", bar, new Vector3(len * 0.18f + i * 0.17f * k, 0.94f * k + 0.13f * k, wallZ + 0.22f * k), new Vector3(0.14f * k, 0.26f * k, 0.09f * k), kraft);
            bag.transform.localRotation = Quaternion.Euler(0f, (i - 1.5f) * 6f, 0f);
            Cube("Label", bar, new Vector3(len * 0.18f + i * 0.17f * k, 0.94f * k + 0.12f * k, wallZ + 0.22f * k + 0.046f * k), new Vector3(0.09f * k, 0.08f * k, 0.002f * k), black);
        }
        var grinder = new GameObject("Grinder").transform;
        grinder.SetParent(bar, false);
        grinder.localPosition = new Vector3(len * 0.02f, 0.94f * k, wallZ + 0.3f * k);
        Cube("Base", grinder, new Vector3(0f, 0.12f * k, 0f), new Vector3(0.16f * k, 0.24f * k, 0.2f * k), black);
        Team12MeshKit.Place("Hopper", grinder, Team12MeshKit.Lathe("Decor_Hopper", ProfileOf(0f, 0f, 0.03f, 0f, 0.09f, 0.18f, 0.095f, 0.2f, 0f, 0.2f), 20), glass, new Vector3(0f, 0.24f * k, 0f), k);
        ArrangeTeaSet(Put("tea_set_01", new Vector3(len * 0.42f, 0.94f * k, wallZ + 0.3f * k), 0.16f * k, 180f), bar.forward);   // bar +z: towards the room

        // Neon "MEOW =^.^=" sign on the wall above the shelves.
        var neon = new GameObject("NeonSign", typeof(RectTransform));
        neon.transform.SetParent(bar, false);
        var canvas = neon.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)neon.transform;
        float unit = 0.002f * k;
        rt.localPosition = new Vector3(len * 0.3f, 2.95f * k, wallZ + 0.04f * k);
        rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
        rt.localScale = Vector3.one * unit;
        rt.sizeDelta = new Vector2(1.3f * k / unit, 0.5f * k / unit);
        var t = new GameObject("Text", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
        t.transform.SetParent(neon.transform, false);
        var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = "MEOW =^.^="; t.fontSize = 150; t.fontStyle = FontStyle.Bold;
        t.color = new Color(1f, 0.35f, 0.75f); t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        neon.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(1f, 0.55f, 0.85f, 0.6f);
        AddPoint(bar, "NeonGlow", bar.TransformPoint(new Vector3(len * 0.3f, 2.95f * k, wallZ + 0.5f * k)), 2.2f * k, 1.1f, new Color(1f, 0.35f, 0.75f));
    }

    /// <summary>
    /// Fills the kitchen walls with stainless units (counters with cookware, sinks, a range with a hood,
    /// fridges, storage racks), white tile splashbacks, wall shelves, a hanging pot rack, and a few
    /// cockroaches in one corner. Keeps clear of the fire points, oven, gas valve, cook, serving counter,
    /// task spots and extinguisher, so the training still works.
    /// </summary>
    /// <summary>
    /// The Poly Haven tea set comes laid out as a display grid (cups in one row, their saucers in the
    /// next). Set it like a tea service: each cup on a saucer, one plate on the other, the teapot and
    /// the sugar bowl behind the cups. Lids move with their pot. Keeps the set where it was put.
    /// </summary>
    static void ArrangeTeaSet(GameObject set, Vector3 toRoom)
    {
        if (set == null) return;
        var root = set.transform;
        Transform Find(string part)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(part)) return t;
            return null;
        }
        var teapot = Find("teapot_01"); var teapotLid = Find("teapot_01_lid");
        var sugar = Find("sugar_cup_01"); var sugarLid = Find("sugar_cup_01_lid");
        var cup1 = Find("cup_small_01"); var cup2 = Find("cup_small_02");
        var saucer1 = Find("saucer_circular_04"); var saucer2 = Find("saucer_circular_03");
        var plateLow = Find("plate_large_square_01"); var plateTop = Find("plate_large_circular_03");
        if (teapot == null || sugar == null || cup1 == null || cup2 == null || saucer1 == null || saucer2 == null ||
            plateLow == null || plateTop == null) { Debug.LogWarning("[Team12Decor] 茶具的零件名稱跟預期不同，維持原本擺法"); return; }

        Bounds B(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
        Bounds All()
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
        Vector3 before = All().center;
        Vector3 o = root.position, right = root.right, fwd = root.forward;
        float X(Transform t) => Vector3.Dot(B(t).center - o, right);
        float Z(Transform t) => Vector3.Dot(B(t).center - o, fwd);
        // The grid: columns teapot / sugar / cup 1 / cup 2, rows "back" (pots, cups) and "front" (plates, saucers).
        float c0 = X(teapot), c1 = X(sugar), c2 = X(cup1), g = c1 - c0;
        float back = Z(teapot), front = Z(saucer1), row = back - front;
        void MoveTo(Transform t, Transform lid, float x, float z, float? bottomY = null)
        {
            Bounds b = B(t);
            Vector3 d = right * (x - Vector3.Dot(b.center - o, right)) + fwd * (z - Vector3.Dot(b.center - o, fwd));
            if (bottomY.HasValue) d.y = bottomY.Value - b.min.y;
            t.position += d;
            if (lid != null) lid.position += d;
        }
        // Left: the two big plates stacked. Middle and right: a cup on each saucer, teapot and sugar bowl behind.
        float xl = c0 + 0.35f * g, xm = c0 + 1.45f * g, xr = c0 + 2.45f * g;
        MoveTo(plateLow, null, xl, front + 0.5f * row);
        Bounds pl = B(plateLow);
        MoveTo(plateTop, null, xl, front + 0.5f * row, pl.min.y + 0.45f * pl.size.y);
        MoveTo(saucer1, null, xm, front);
        MoveTo(saucer2, null, xr, front);
        Bounds s1 = B(saucer1), s2 = B(saucer2);
        MoveTo(cup1, null, xm, front, s1.min.y + 0.45f * s1.size.y);
        MoveTo(cup2, null, xr, front, s2.min.y + 0.45f * s2.size.y);
        MoveTo(teapot, teapotLid, xm, back);
        MoveTo(sugar, sugarLid, xr, back);
        // Teapot and sugar bowl at the back (wall side), cups towards the room: else turn the set round.
        Vector3 pc = All().center;
        if (Vector3.Dot(B(teapot).center - B(cup1).center, toRoom) > 0f)
            root.RotateAround(new Vector3(pc.x, root.position.y, pc.z), Vector3.up, 180f);
        // Keep the whole set centred where it was placed.
        Vector3 shift = before - All().center; shift.y = 0f;
        root.position += shift;
    }

    /// <summary>Do two kitchen units (each halfW wide and halfD deep around c, facing rot) overlap on the floor?</summary>
    static bool FootprintsOverlap(Vector3 a, Quaternion ra, Vector3 b, Quaternion rb, float halfW, float halfD)
    {
        Vector3 ax = ra * Vector3.right, az = ra * Vector3.forward, bx = rb * Vector3.right, bz = rb * Vector3.forward;
        Vector3 d = b - a; d.y = 0f;
        foreach (var n in new[] { ax, az, bx, bz })
        {
            float ra_ = halfW * Mathf.Abs(Vector3.Dot(ax, n)) + halfD * Mathf.Abs(Vector3.Dot(az, n));
            float rb_ = halfW * Mathf.Abs(Vector3.Dot(bx, n)) + halfD * Mathf.Abs(Vector3.Dot(bz, n));
            if (Mathf.Abs(Vector3.Dot(d, n)) >= ra_ + rb_ - 0.01f) return false;   // a separating axis
        }
        return true;
    }

    static void BuildKitchen(Transform root, List<WallFace> faces, Dictionary<string, Bounds> zones, float floorY, float ceilY, float k,
                             Dictionary<string, ModelEntry> manifest, Material black, List<string> log)
    {
        if (!zones.TryGetValue("Kichen", out var kz)) return;
        var kitchen = new GameObject("Kitchen").transform;
        kitchen.SetParent(root, false);

        var stainless = Solid("Decor_Stainless", new Color(0.74f, 0.75f, 0.77f), 0.85f, 0.55f);
        var darkSteel = Solid("Decor_DarkSteel", new Color(0.2f, 0.2f, 0.22f), 0.7f, 0.5f);
        var tileTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PH}/Surfaces/long_white_tiles_albedo.jpg");
        var tiles = Tri("Decor_KitchenTiles", tileTex, Color.white, 1.2f * k, 0.7f);
        var ceramic = Solid("Decor_Ceramic", new Color(0.93f, 0.92f, 0.9f), 0f, 0.7f);
        var wood = Solid("Decor_Oak", new Color(0.62f, 0.42f, 0.25f), 0f, 0.45f);
        var bulbGlow = Glow("Decor_Bulb", new Color(1f, 0.72f, 0.38f), 3.2f);

        // Things the units must keep away from.
        var keep = new List<(Vector3 p, float r)>();
        var scen = GameObject.Find("Team12_FireScenario");
        if (scen != null)
        {
            foreach (var fn in scen.GetComponentsInChildren<FireNode>()) keep.Add((fn.transform.position, 1.1f * k));
            foreach (var name in new[] { "Kitchen_Oven_FireOrigin", "Kitchen_ServingCounter", "Kitchen_CookingCounter", "FireExtinguisher", "Interactables", "ShiftTasks", "NPCs" })
            {
                var t = scen.transform.Find(name);
                if (t == null) continue;
                foreach (var rr in t.GetComponentsInChildren<Renderer>()) keep.Add((rr.bounds.center, Mathf.Max(rr.bounds.extents.x, rr.bounds.extents.z) + 0.9f * k));
                foreach (Transform c in t) keep.Add((c.position, 1.0f * k));
            }
        }
        bool Clear(Vector3 p)
        {
            foreach (var (q, r) in keep) { Vector3 d = q - p; d.y = 0f; if (d.magnitude < r) return false; }
            return true;
        }

        var model = new Dictionary<string, GameObject>();
        GameObject Tmi(string name)
        {
            if (!model.TryGetValue(name, out var go)) model[name] = go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/TMI - Kitchen/Prefabs/{name}.prefab");
            return go;
        }
        GameObject Prop(string name, Transform parent, Vector3 world, float size, bool byWidth, float yaw)
        {
            var asset = Tmi(name);
            if (asset == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
            go.transform.position = world;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return go;
            var b = Encapsulate(rs);
            float cur = byWidth ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
            if (cur > 0.0001f) go.transform.localScale *= size / cur;
            PlaceBottomAt(go, world.y);
            return go;
        }

        var rng = new System.Random(3);
        float mw = 1.2f * k, md = 0.65f * k, mh = 0.92f * k;
        int units = 0, roachCount = 0;
        var splash = new List<(WallFace f, float a0, float a1)>();
        var amber = Solid("Decor_FryerOil", new Color(0.65f, 0.4f, 0.08f), 0.1f, 0.95f);
        var greyTub = Solid("Decor_BusTub", new Color(0.32f, 0.33f, 0.35f), 0f, 0.4f);
        var sack = Solid("Decor_Sack", new Color(0.82f, 0.74f, 0.58f), 0f, 0.1f);
        var tinMat = Solid("Decor_Tin", new Color(0.7f, 0.7f, 0.68f), 0.8f, 0.5f);
        var cardboard = Solid("Decor_Cardboard", new Color(0.66f, 0.5f, 0.33f), 0f, 0.15f);
        var paper = Solid("Decor_Ticket", new Color(0.97f, 0.96f, 0.92f), 0f, 0.2f);
        var heatGlow = Glow("Decor_HeatLamp", new Color(1f, 0.35f, 0.15f), 2.5f);
        var statusGlow = Glow("Decor_StatusGreen", new Color(0.2f, 1f, 0.4f), 2f);
        var tempGlow = Glow("Decor_StatusBlue", new Color(0.3f, 0.7f, 1f), 2f);
        var sauceRed = Solid("Decor_SauceRed", new Color(0.8f, 0.1f, 0.08f), 0f, 0.7f);
        var sauceYellow = Solid("Decor_SauceYellow", new Color(0.95f, 0.75f, 0.1f), 0f, 0.7f);
        var cautionYellow = Solid("Decor_CautionYellow", new Color(0.98f, 0.8f, 0.1f), 0f, 0.5f);
        var jarMesh = Team12MeshKit.Lathe("Decor_Jar", ProfileOf(0f, 0f, 0.045f, 0f, 0.048f, 0.01f, 0.048f, 0.12f, 0.04f, 0.13f, 0.04f, 0.15f, 0f, 0.15f), 20);
        var bowlMesh = Team12MeshKit.Lathe("Decor_Bowl", ProfileOf(0f, 0f, 0.06f, 0f, 0.13f, 0.07f, 0.14f, 0.08f, 0.125f, 0.08f, 0.055f, 0.012f, 0f, 0.012f), 28);
        var bottleMesh = Team12MeshKit.Lathe("Decor_SqueezeBottle", ProfileOf(0f, 0f, 0.035f, 0f, 0.037f, 0.01f, 0.037f, 0.15f, 0.015f, 0.19f, 0.004f, 0.23f, 0f, 0.23f), 16);
        Color[] spiceCols = { new Color(0.7f, 0.2f, 0.1f), new Color(0.85f, 0.65f, 0.2f), new Color(0.3f, 0.45f, 0.2f), new Color(0.4f, 0.25f, 0.15f), new Color(0.9f, 0.88f, 0.8f) };

        // Food goes out at the pass: the serving counter (else the kitchen's centre).
        Vector3 pass = kz.center;
        var serving = scen != null ? scen.transform.Find("Kitchen_ServingCounter") : null;
        if (serving != null) pass = serving.position;

        // ---- 1) every free slot along the kitchen walls ----
        var slots = new List<(WallFace f, float along, Vector3 c, Quaternion rot)>();
        foreach (var f in faces)
        {
            if (f.zone != "Kichen" || f.length < mw) continue;
            int n = Mathf.FloorToInt((f.length - 0.2f * k) / mw);
            float start = -n * mw * 0.5f + mw * 0.5f;
            for (int s = 0; s < n; s++)
            {
                float along = start + s * mw;
                Vector3 c = f.center + f.along * along + f.normal * (md * 0.5f + 0.02f * k); c.y = floorY;
                if (c.x < kz.min.x || c.x > kz.max.x || c.z < kz.min.z || c.z > kz.max.z || !Clear(c)) continue;
                var rot = Quaternion.LookRotation(f.normal);
                Physics.SyncTransforms();
                bool blocked = false;
                foreach (var col in Physics.OverlapBox(c + Vector3.up * 1.05f * k, new Vector3(mw * 0.48f, 0.85f * k, md * 0.45f), rot, ~0, QueryTriggerInteraction.Ignore))
                    if (col.gameObject != f.wall.gameObject) { blocked = true; break; }
                // In a corner the slots of the two walls would share the same floor (e.g. a speed rack
                // run into the dry-goods shelf): keep the first, skip any slot overlapping it.
                if (!blocked)
                    foreach (var o in slots)
                        if (FootprintsOverlap(c, rot, o.c, o.rot, mw * 0.5f, md * 0.5f)) { blocked = true; break; }
                if (!blocked) slots.Add((f, along, c, rot));
            }
        }

        // ---- 2) zones by distance from the pass, following the flow of the work ----
        // nearest: dish return & washing (dirty plates come back here) -> cooking line (dishes go
        // straight out) -> prep (feeds the cooks) -> farthest: cold and dry storage (deliveries).
        slots.Sort((a, b) => (a.c - pass).sqrMagnitude.CompareTo((b.c - pass).sqrMagnitude));
        string[][] zonesPlan =
        {
            new[] { "dishreturn", "dishwasher", "washsink" },
            new[] { "range", "fryer", "griddle" },
            new[] { "prep", "prepsink", "prep2" },
            new[] { "fridge", "speedrack", "dryrack", "fridge2" },
        };
        float[] zoneShare = { 0.2f, 0.3f, 0.3f, 0.2f };

        GameObject Food(string id, Transform parent, Vector3 world, float size, float yaw)
        {
            var mdl = Model(manifest, id);
            if (mdl == null) return null;
            var go = Instance(mdl, parent);
            go.transform.position = world;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            FitHeight(go, size);
            PlaceBottomAt(go, world.y);
            ApplyMaterials(go, manifest, id);
            return go;
        }
        void Worktop(Transform u)
        {
            Cube("Cabinet", u, new Vector3(0f, mh * 0.47f, 0f), new Vector3(mw - 0.02f * k, mh * 0.94f, md), stainless);
            Cube("Top", u, new Vector3(0f, mh - 0.02f * k, 0.01f * k), new Vector3(mw, 0.04f * k, md + 0.02f * k), stainless);
            Cube("Kick", u, new Vector3(0f, 0.04f * k, md * 0.5f - 0.03f * k), new Vector3(mw - 0.04f * k, 0.08f * k, 0.02f * k), darkSteel);
            Cube("DoorLine", u, new Vector3(0f, mh * 0.47f, md * 0.5f + 0.002f * k), new Vector3(0.01f * k, mh * 0.75f, 0.004f * k), darkSteel);
            Cube("Handle", u, new Vector3(0f, mh * 0.78f, md * 0.5f + 0.02f * k), new Vector3(mw * 0.7f, 0.02f * k, 0.02f * k), darkSteel);
        }
        void Hood(Transform u)
        {
            Cube("Hood", u, new Vector3(0f, 2.05f * k, -md * 0.05f), new Vector3(mw + 0.02f * k, 0.32f * k, md * 0.95f), stainless);
            Cube("HoodFilter", u, new Vector3(0f, 1.885f * k, -md * 0.05f), new Vector3(mw - 0.1f * k, 0.01f * k, md * 0.8f), darkSteel);
            Cube("Flue", u, new Vector3(0f, (2.2f * k + ceilY - floorY) * 0.5f, -md * 0.3f), new Vector3(0.35f * k, ceilY - floorY - 2.2f * k, 0.3f * k), stainless);
        }
        void WallShelf(Transform u, float y)
        {
            Cube("WallShelf", u, new Vector3(0f, y, -md * 0.5f + 0.16f * k), new Vector3(mw - 0.05f * k, 0.03f * k, 0.3f * k), stainless);
            foreach (float bx in new[] { -mw * 0.38f, mw * 0.38f })
                Cube("Bracket", u, new Vector3(bx, y - 0.07f * k, -md * 0.5f + 0.1f * k), new Vector3(0.025f * k, 0.14f * k, 0.2f * k), darkSteel);
        }
        Vector3 W(Transform u, float x, float y, float z) => u.TransformPoint(new Vector3(x, y, z));

        // The bins go in the corner at the far end of the pass's wall (away from the kitchen door and
        // the routes to the fire): leave the wall slot nearest that corner empty for them.
        Vector3 binCorner = new Vector3(pass.x - kz.min.x < kz.max.x - pass.x ? kz.max.x : kz.min.x, floorY,
                                        pass.z - kz.min.z < kz.max.z - pass.z ? kz.min.z : kz.max.z);
        int binSlot = -1; float binBest = float.MaxValue;
        for (int i = 0; i < slots.Count; i++)
        {
            Vector3 d = slots[i].c - binCorner; d.y = 0f;
            if (d.magnitude < 2.2f * mw && d.sqrMagnitude < binBest) { binBest = d.sqrMagnitude; binSlot = i; }
        }

        int count = slots.Count, zi = 0, zStart = 0;
        var zoneUsed = new int[4];
        for (int i = 0; i < count; i++)
        {
            while (zi < 3 && i >= zStart + Mathf.Max(1, Mathf.RoundToInt(count * zoneShare[zi]))) { zStart += Mathf.Max(1, Mathf.RoundToInt(count * zoneShare[zi])); zi++; }
            string type = zonesPlan[zi][zoneUsed[zi]++ % zonesPlan[zi].Length];
            if (i == binSlot) continue;   // kept free for the trash cans
            var (f, along, c, rot) = slots[i];
            var u = new GameObject("Kitchen_" + type).transform;
            u.SetParent(kitchen, false);
            u.position = c; u.rotation = rot;   // local +z: towards the room
            float unitH = mh;
            switch (type)
            {
                case "dishreturn":
                    Worktop(u);
                    // Grey bus tubs with dirty plates and cups coming back from the dining room.
                    foreach (float x in new[] { -0.3f, 0.3f })
                    {
                        Cube("BusTub", u, new Vector3(x * k, mh + 0.08f * k, 0.02f * k), new Vector3(0.48f * k, 0.16f * k, 0.36f * k), greyTub);
                        for (int p = 0; p < 3; p++) Prop("plate", u, W(u, x * k + (p - 1) * 0.05f * k, mh + 0.03f * k + p * 0.025f * k, 0.02f * k), 0.24f * k, true, rng.Next(360));
                    }
                    WallShelf(u, 1.7f * k);
                    for (int s2 = 0; s2 < 4; s2++)
                        Team12MeshKit.Place("CleanBowl", u, bowlMesh, ceramic, new Vector3((-0.4f + s2 * 0.27f) * k, 1.715f * k, -md * 0.5f + 0.16f * k), k);
                    break;
                case "dishwasher":
                    Worktop(u);
                    Cube("DishwasherDoor", u, new Vector3(0f, mh * 0.47f, md * 0.5f + 0.006f * k), new Vector3(mw * 0.9f, mh * 0.8f, 0.01f * k), stainless);
                    Cube("DoorBar", u, new Vector3(0f, mh * 0.82f, md * 0.5f + 0.04f * k), new Vector3(mw * 0.6f, 0.03f * k, 0.03f * k), darkSteel);
                    Cube("ControlStrip", u, new Vector3(0f, mh * 0.9f, md * 0.5f + 0.012f * k), new Vector3(mw * 0.5f, 0.05f * k, 0.004f * k), black);
                    Cube("StatusLight", u, new Vector3(mw * 0.2f, mh * 0.9f, md * 0.5f + 0.016f * k), new Vector3(0.02f * k, 0.02f * k, 0.004f * k), statusGlow);
                    // Wire rack of clean plates standing on edge on top.
                    Cube("RackBase", u, new Vector3(0f, mh + 0.02f * k, 0f), new Vector3(0.5f * k, 0.02f * k, 0.5f * k), darkSteel);
                    for (int p = 0; p < 6; p++)
                    {
                        var pl = Prop("plate", u, W(u, 0f, mh + 0.03f * k, (-0.18f + p * 0.07f) * k), 0.22f * k, true, 0f);
                        if (pl != null) pl.transform.rotation = u.rotation * Quaternion.Euler(90f, 0f, 0f) * pl.transform.rotation;
                    }
                    break;
                case "washsink":
                case "prepsink":
                    Worktop(u);
                    bool dbl = type == "washsink";
                    foreach (float x in dbl ? new[] { -0.27f, 0.27f } : new[] { 0f })
                        Cube("Basin", u, new Vector3(x * k, mh - 0.03f * k, 0.03f * k), new Vector3((dbl ? 0.45f : 0.6f) * k, 0.04f * k, md * 0.6f), darkSteel);
                    Cyl("Tap", u, new Vector3(0f, mh + (dbl ? 0.45f : 0.2f) * k, -md * 0.3f), new Vector3(0.035f * k, (dbl ? 0.45f : 0.2f) * k, 0.035f * k), stainless);
                    Cyl("Spout", u, new Vector3(0f, mh + (dbl ? 0.85f : 0.38f) * k, -md * 0.15f), new Vector3(0.03f * k, 0.13f * k, 0.03f * k), stainless, Quaternion.Euler(90f, 0f, 0f));
                    if (dbl)
                    {
                        // Pre-rinse spray on a spring, and a drying rack with cups.
                        Cyl("Spring", u, new Vector3(0.15f * k, mh + 0.6f * k, -md * 0.1f), new Vector3(0.05f * k, 0.25f * k, 0.05f * k), darkSteel);
                        Cube("DryingRack", u, new Vector3(0f, 1.7f * k, -md * 0.5f + 0.16f * k), new Vector3(mw - 0.1f * k, 0.03f * k, 0.3f * k), darkSteel);
                        for (int cp = 0; cp < 5; cp++)
                            Team12MeshKit.Place("Cup", u, jarMesh, ceramic, new Vector3((-0.45f + cp * 0.22f) * k, 1.715f * k, -md * 0.5f + 0.16f * k), k * 0.9f);
                        // Wet floor sign in front of the dish area.
                        var sign = new GameObject("WetFloorSign").transform;
                        sign.SetParent(u, false);
                        sign.localPosition = new Vector3(0.3f * k, 0f, md * 0.5f + 0.5f * k);
                        foreach (float tilt in new[] { 12f, -12f })
                            Cube("Panel", sign, new Vector3(0f, 0.3f * k, tilt > 0 ? -0.06f * k : 0.06f * k), new Vector3(0.3f * k, 0.6f * k, 0.015f * k), cautionYellow)
                                .transform.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                    }
                    else
                    {
                        Team12MeshKit.Place("Colander", u, bowlMesh, stainless, new Vector3(-0.35f * k, mh, 0.12f * k), k);
                        for (int a = 0; a < 3; a++) Food("food_apple_01", u, W(u, (-0.38f + a * 0.04f) * k, mh + 0.02f * k, (0.1f + (a % 2) * 0.04f) * k), 0.07f * k, a * 80f);
                    }
                    break;
                case "range":
                    Worktop(u);
                    Cube("Hob", u, new Vector3(0f, mh + 0.01f * k, 0.01f * k), new Vector3(mw - 0.08f * k, 0.02f * k, md - 0.1f * k), black);
                    var ring = Team12MeshKit.Torus("Decor_Burner", 1f, 0.12f, 32, 8);
                    foreach (var (bx, bz) in new[] { (-0.28f, -0.13f), (0.28f, -0.13f), (-0.28f, 0.15f), (0.28f, 0.15f) })
                        Team12MeshKit.Place("Burner", u, ring, darkSteel, new Vector3(bx * k, mh + 0.03f * k, bz * k), 0.09f * k);
                    for (int kn = 0; kn < 4; kn++)
                        Cyl("Knob", u, new Vector3((-0.36f + kn * 0.24f) * k, mh * 0.85f, md * 0.5f + 0.02f * k), new Vector3(0.05f * k, 0.015f * k, 0.05f * k), black, Quaternion.Euler(90f, 0f, 0f));
                    Prop("cooking_pot", u, W(u, -0.28f * k, mh + 0.03f * k, -0.13f * k), 0.22f * k, false, 0f);
                    Prop("frying_pan", u, W(u, 0.28f * k, mh + 0.03f * k, 0.15f * k), 0.45f * k, true, 30f);
                    Hood(u);
                    break;
                case "fryer":
                    Worktop(u);
                    foreach (float x in new[] { -0.27f, 0.27f })
                    {
                        Cube("OilWell", u, new Vector3(x * k, mh - 0.01f * k, 0.02f * k), new Vector3(0.42f * k, 0.02f * k, 0.42f * k), amber);
                        // Fry basket hooked up to drain, with its handle sticking out.
                        Cube("Basket", u, new Vector3(x * k, mh + 0.12f * k, -0.05f * k), new Vector3(0.3f * k, 0.14f * k, 0.25f * k), darkSteel);
                        Cube("BasketHandle", u, new Vector3(x * k, mh + 0.18f * k, 0.18f * k), new Vector3(0.03f * k, 0.03f * k, 0.25f * k), black);
                    }
                    Hood(u);
                    break;
                case "griddle":
                    Worktop(u);
                    Cube("Griddle", u, new Vector3(0f, mh + 0.03f * k, 0.01f * k), new Vector3(mw - 0.08f * k, 0.04f * k, md - 0.1f * k), darkSteel);
                    Cube("Splash", u, new Vector3(0f, mh + 0.12f * k, -md * 0.5f + 0.08f * k), new Vector3(mw - 0.08f * k, 0.18f * k, 0.02f * k), stainless);
                    Cube("Spatula", u, new Vector3(0.1f * k, mh + 0.055f * k, 0.12f * k), new Vector3(0.12f * k, 0.008f * k, 0.3f * k), stainless).transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
                    Team12MeshKit.Place("Ketchup", u, bottleMesh, sauceRed, new Vector3(-0.42f * k, mh + 0.05f * k, -0.2f * k), k);
                    Team12MeshKit.Place("Mustard", u, bottleMesh, sauceYellow, new Vector3(-0.34f * k, mh + 0.05f * k, -0.2f * k), k);
                    Food("hamburger_buns", u, W(u, 0.3f * k, mh + 0.05f * k, -0.12f * k), 0.09f * k, 0f);
                    Hood(u);
                    break;
                case "prep":
                case "prep2":
                    Worktop(u);
                    Food("wooden_cutting_board", u, W(u, 0f, mh, 0.05f * k), 0.03f * k, 90f);
                    var veg = type == "prep" ? new[] { "yellow_onion", "lemon", "food_avocado_01" } : new[] { "lemon", "food_apple_01", "yellow_onion" };
                    for (int v = 0; v < 5; v++)
                        Food(veg[v % 3], u, W(u, (-0.45f + (v % 3) * 0.06f) * k, mh, (-0.12f + (v / 3) * 0.08f) * k), 0.075f * k, v * 70f);
                    Prop("knife", u, W(u, 0.05f * k, mh + 0.035f * k, 0.05f * k), 0.25f * k, true, 90f);
                    Team12MeshKit.Place("PrepBowl", u, bowlMesh, ceramic, new Vector3(0.38f * k, mh, 0.08f * k), k);
                    if (type == "prep")
                    {
                        // Magnetic knife strip.
                        Cube("KnifeStrip", u, new Vector3(0f, 1.45f * k, -md * 0.5f + 0.02f * k), new Vector3(0.7f * k, 0.05f * k, 0.02f * k), black);
                        for (int kn = 0; kn < 4; kn++)
                        {
                            var kf = Prop("knife", u, W(u, (-0.25f + kn * 0.17f) * k, 1.3f * k, -md * 0.5f + 0.04f * k), 0.25f * k, true, 0f);
                            if (kf != null) kf.transform.rotation = u.rotation * Quaternion.Euler(0f, 0f, 90f) * kf.transform.rotation;
                        }
                    }
                    else
                    {
                        // Spice rack: small jars with coloured spices.
                        WallShelf(u, 1.55f * k); WallShelf(u, 1.85f * k);
                        for (int lv = 0; lv < 2; lv++)
                            for (int jx = 0; jx < 6; jx++)
                            {
                                var jar = Team12MeshKit.Place("SpiceJar", u, jarMesh, Solid("Decor_Spice" + ((jx + lv) % spiceCols.Length), spiceCols[(jx + lv) % spiceCols.Length], 0f, 0.3f),
                                                              new Vector3((-0.45f + jx * 0.18f) * k, (1.565f + lv * 0.3f) * k, -md * 0.5f + 0.16f * k), k * 0.7f);
                            }
                    }
                    break;
                case "fridge":
                case "fridge2":
                    unitH = 2.0f * k;
                    Cube("Body", u, new Vector3(0f, unitH * 0.5f, 0f), new Vector3(mw - 0.04f * k, unitH, md), stainless);
                    Cube("Split", u, new Vector3(0f, unitH * 0.5f, md * 0.5f + 0.002f * k), new Vector3(0.01f * k, unitH - 0.1f * k, 0.004f * k), darkSteel);
                    foreach (float hx in new[] { -0.06f, 0.06f })
                        Cube("Handle", u, new Vector3(hx * k, unitH * 0.6f, md * 0.5f + 0.03f * k), new Vector3(0.025f * k, 0.6f * k, 0.03f * k), darkSteel);
                    Cube("TempDisplay", u, new Vector3(0f, unitH - 0.12f * k, md * 0.5f + 0.006f * k), new Vector3(0.14f * k, 0.05f * k, 0.004f * k), tempGlow);
                    if (type == "fridge2")
                        for (int bx2 = 0; bx2 < 2; bx2++)   // produce crates on top
                            Cube("Crate", u, new Vector3((-0.25f + bx2 * 0.5f) * k, unitH + 0.12f * k, 0f), new Vector3(0.45f * k, 0.24f * k, 0.35f * k), cardboard);
                    break;
                case "speedrack":
                    unitH = 1.8f * k;
                    foreach (float px in new[] { -0.3f, 0.3f })
                        foreach (float pz in new[] { -0.25f, 0.25f })
                            Cube("Post", u, new Vector3(px * k, unitH * 0.5f, pz * k), new Vector3(0.025f * k, unitH, 0.025f * k), stainless);
                    for (int tr = 0; tr < 10; tr++)
                    {
                        float y = 0.2f * k + tr * 0.16f * k;
                        Cube("SheetPan", u, new Vector3(0f, y, 0f), new Vector3(0.62f * k, 0.015f * k, 0.5f * k), tinMat);
                        if (tr % 3 == 1) for (int bn = 0; bn < 3; bn++) Food("hamburger_buns", u, W(u, (-0.18f + bn * 0.18f) * k, y + 0.01f * k, 0f), 0.07f * k, bn * 40f);
                    }
                    foreach (float px in new[] { -0.28f, 0.28f })
                        foreach (float pz in new[] { -0.22f, 0.22f })
                            Cyl("Wheel", u, new Vector3(px * k, 0.04f * k, pz * k), new Vector3(0.07f * k, 0.015f * k, 0.07f * k), black, Quaternion.Euler(0f, 0f, 90f));
                    break;
                default: // dryrack: dry goods - rice sacks, cans, boxes
                    unitH = 1.9f * k;
                    foreach (float px in new[] { -mw * 0.47f, mw * 0.47f })
                        foreach (float pz in new[] { -md * 0.42f, md * 0.42f })
                            Cube("Post", u, new Vector3(px, unitH * 0.5f, pz), new Vector3(0.03f * k, unitH, 0.03f * k), darkSteel);
                    for (int lv = 0; lv < 4; lv++)
                    {
                        float y = 0.15f * k + lv * 0.55f * k;
                        Cube("Shelf", u, new Vector3(0f, y, 0f), new Vector3(mw * 0.96f, 0.02f * k, md * 0.88f), stainless);
                        if (lv == 0)
                            for (int sk = 0; sk < 2; sk++)
                            {
                                var bag = Cube("RiceSack", u, new Vector3((-0.27f + sk * 0.55f) * k, y + 0.16f * k, 0f), new Vector3(0.42f * k, 0.3f * k, 0.5f * k), sack);
                                bag.transform.localRotation = Quaternion.Euler(0f, sk * 8f - 4f, 0f);
                            }
                        else if (lv == 1)
                            for (int cn = 0; cn < 8; cn++)
                                Cyl("Can", u, new Vector3((-0.45f + (cn % 4) * 0.3f) * k, y + 0.07f * k, ((cn / 4) - 0.5f) * 0.2f * k), new Vector3(0.1f * k, 0.065f * k, 0.1f * k), tinMat);
                        else
                            for (int bx3 = 0; bx3 < 3; bx3++)
                                Cube("Box", u, new Vector3((-0.38f + bx3 * 0.38f) * k, y + (0.1f + (bx3 % 2) * 0.03f) * k, 0f), new Vector3(0.33f * k, (0.2f + (bx3 % 2) * 0.06f) * k, 0.4f * k), cardboard);
                    }
                    break;
            }
            // Solid, world-aligned blocker so the player and the customers' path finder treat it as furniture.
            var blk = new GameObject("Blocker", typeof(BoxCollider));
            blk.transform.SetParent(u, false);
            blk.transform.localPosition = new Vector3(0f, unitH * 0.5f, 0f);
            blk.GetComponent<BoxCollider>().size = new Vector3(mw, unitH, md);
            units++;
        }
        // Splashback runs: one per wall, from the first to the last unit on it.
        foreach (var grp in System.Linq.Enumerable.GroupBy(slots, sl => sl.f))
        {
            float a0 = float.MaxValue, a1 = float.MinValue;
            foreach (var sl in grp) { a0 = Mathf.Min(a0, sl.along - mw * 0.5f); a1 = Mathf.Max(a1, sl.along + mw * 0.5f); }
            splash.Add((grp.Key, a0, a1));
        }

        // The pass: heat lamps and a ticket rail over the serving counter (no colliders, so the plate can still be picked up).
        if (serving != null)
        {
            var srs = serving.GetComponentsInChildren<Renderer>();
            if (srs.Length > 0)
            {
                Bounds sb = Encapsulate(srs);
                var passT = new GameObject("Pass").transform;
                passT.SetParent(kitchen, false);
                passT.position = new Vector3(sb.center.x, sb.max.y, sb.center.z);
                bool sx = sb.size.x >= sb.size.z;
                passT.rotation = Quaternion.LookRotation(sx ? Vector3.forward : Vector3.right);
                float lenP = (sx ? sb.size.x : sb.size.z) * 0.9f;
                float lampY = 0.78f * k;
                foreach (float px in new[] { -lenP * 0.5f, lenP * 0.5f })
                    Cube("LampPost", passT, new Vector3(px, lampY * 0.5f, 0f), new Vector3(0.03f * k, lampY, 0.03f * k), stainless);
                Cube("LampHousing", passT, new Vector3(0f, lampY, 0f), new Vector3(lenP, 0.06f * k, 0.18f * k), stainless);
                Cube("LampGlow", passT, new Vector3(0f, lampY - 0.035f * k, 0f), new Vector3(lenP - 0.06f * k, 0.01f * k, 0.12f * k), heatGlow);
                AddPoint(passT, "HeatLampLight", passT.TransformPoint(new Vector3(0f, lampY - 0.2f * k, 0f)), 1.6f * k, 1.4f, new Color(1f, 0.45f, 0.2f));
                Cube("TicketRail", passT, new Vector3(0f, lampY + 0.12f * k, -0.05f * k), new Vector3(lenP, 0.025f * k, 0.025f * k), stainless);
                for (int tk = 0; tk < 4; tk++)
                {
                    var ticket = Cube("OrderTicket", passT, new Vector3(-lenP * 0.35f + tk * lenP * 0.23f, lampY + 0.04f * k, -0.05f * k), new Vector3(0.09f * k, 0.15f * k, 0.002f * k), paper);
                    ticket.transform.localRotation = Quaternion.Euler(0f, 0f, (tk % 2 == 0 ? 3f : -4f));
                }
            }
        }

        // White tile splashback behind the units.
        foreach (var (f, a0, a1) in splash)
        {
            Vector3 c = f.center + f.along * ((a0 + a1) * 0.5f) + f.normal * 0.006f * k; c.y = floorY + 1.45f * k;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "TileSplashback"; q.transform.SetParent(kitchen, false);
            q.transform.position = c;
            q.transform.rotation = Quaternion.LookRotation(-f.normal);
            q.transform.localScale = new Vector3(a1 - a0, 1.1f * k, 1f);
            q.GetComponent<Renderer>().sharedMaterial = tiles;
        }

        // Hanging pot rack and two bulbs over the middle of the kitchen (off to one side of the fire point).
        bool kx = kz.size.x >= kz.size.z;
        Vector3 rackC = kz.center + (kx ? Vector3.right : Vector3.forward) * ((kx ? kz.size.x : kz.size.z) * 0.22f);
        rackC.y = floorY + 2.45f * k;
        var potMesh = Team12MeshKit.Lathe("Decor_Pot", ProfileOf(0f, 0f, 0.11f, 0f, 0.12f, 0.01f, 0.12f, 0.15f, 0.13f, 0.155f, 0.13f, 0.16f, 0.115f, 0.16f, 0.115f, 0.02f, 0f, 0.02f), 28);
        var panMesh = Team12MeshKit.Lathe("Decor_Pan", ProfileOf(0f, 0f, 0.12f, 0f, 0.15f, 0.045f, 0.16f, 0.05f, 0.145f, 0.05f, 0.11f, 0.012f, 0f, 0.012f), 28);
        var rack = new GameObject("PotRack").transform;
        rack.SetParent(kitchen, false);
        rack.position = rackC;
        rack.rotation = Quaternion.LookRotation(kx ? Vector3.right : Vector3.forward);
        foreach (float sx in new[] { -0.35f, 0.35f })
        {
            Cube("Rail", rack, new Vector3(sx * k, 0f, 0f), new Vector3(0.03f * k, 0.03f * k, 1.6f * k), black);
            Cube("Chain", rack, new Vector3(sx * k, (ceilY - rackC.y) * 0.5f, 0f), new Vector3(0.015f * k, ceilY - rackC.y, 0.015f * k), black);
        }
        foreach (float sz in new[] { -0.8f, 0.8f }) Cube("Rail", rack, new Vector3(0f, 0f, sz * k), new Vector3(0.73f * k, 0.03f * k, 0.03f * k), black);
        for (int i = 0; i < 5; i++)
        {
            Vector3 lp = new Vector3((i % 2 == 0 ? -0.35f : 0.35f) * k, -0.25f * k, (-0.6f + i * 0.3f) * k);
            Cube("Hook", rack, lp + Vector3.up * 0.12f * k, new Vector3(0.01f * k, 0.25f * k, 0.01f * k), black);
            // Hanging cookware (our own shapes: the kit's pots import at odd sizes).
            var mesh = i % 2 == 0 ? panMesh : potMesh;
            var item = Team12MeshKit.Place(i % 2 == 0 ? "HangingPan" : "HangingPot", rack, mesh, i % 2 == 0 ? black : stainless, Vector3.zero, k);
            item.transform.position = rack.TransformPoint(lp - Vector3.up * 0.12f * k);
            item.transform.rotation = rack.rotation * Quaternion.Euler(i % 2 == 0 ? 80f : 0f, i * 50f, 0f);
        }
        foreach (float off in new[] { -0.28f, 0.28f })
        {
            Vector3 p = kz.center + (kx ? Vector3.forward : Vector3.right) * ((kx ? kz.size.z : kz.size.x) * off); p.y = floorY + 2.6f * k;
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.name = "KitchenBulb"; bulb.transform.SetParent(kitchen, false);
            bulb.transform.position = p; bulb.transform.localScale = Vector3.one * 0.12f * k;
            bulb.GetComponent<Renderer>().sharedMaterial = bulbGlow;
            var cord = Cyl("Cord", kitchen, Vector3.zero, new Vector3(0.01f * k, (ceilY - p.y) * 0.5f, 0.01f * k), black);
            cord.transform.position = new Vector3(p.x, (p.y + ceilY) * 0.5f, p.z);
            AddPoint(kitchen, "KitchenLight", p - Vector3.up * 0.1f * k, 5f * k, 1.8f, new Color(1f, 0.85f, 0.65f));
        }

        // Two trash cans in the freed corner slot (out of the way of the door and the fire routes),
        // with a spill and cockroaches on the floor in front of them.
        Vector3 binC, binOut, binSide;
        if (binSlot >= 0)
        {
            binC = slots[binSlot].c;
            binOut = slots[binSlot].rot * Vector3.forward;          // into the room
            binSide = slots[binSlot].rot * Vector3.right;           // along the wall
            // Push the pair towards the corner end of the slot.
            Vector3 toCorner = binCorner - binC; toCorner.y = 0f;
            if (Vector3.Dot(toCorner, binSide) < 0f) binSide = -binSide;
        }
        else
        {
            binOut = new Vector3(Mathf.Sign(kz.center.x - binCorner.x), 0f, 0f);
            binSide = new Vector3(0f, 0f, Mathf.Sign(binCorner.z - kz.center.z));
            binC = binCorner + binOut * 1.0f * k - binSide * 0.9f * k;
        }
        binC.y = floorY;
        // The model is already a pair of cans with a lid, so one copy is enough (two copies overlapped).
        bool binsPlaced = false;
        var binModel = Model(manifest, "metal_trash_can");
        if (binModel != null)
        {
            var b = Instance(binModel, kitchen);
            b.name = "TrashCans";
            b.transform.position = binC;
            FitHeight(b, 0.75f * k);
            // Turn it so its long side runs along the wall.
            var brs = b.GetComponentsInChildren<Renderer>();
            if (brs.Length > 0)
            {
                Bounds bb = Encapsulate(brs);
                bool longX = bb.size.x >= bb.size.z;
                bool wallAlongX = Mathf.Abs(binSide.x) >= Mathf.Abs(binSide.z);
                if (longX != wallAlongX) b.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * b.transform.rotation;
                // Too wide for the gap? Shrink it to fit.
                bb = Encapsulate(brs);
                float along = wallAlongX ? bb.size.x : bb.size.z;
                if (along > mw - 0.1f * k) b.transform.localScale *= (mw - 0.1f * k) / along;
                // Centre it on the free slot and set it back against the wall.
                bb = Encapsulate(brs);
                Vector3 off = binC - bb.center; off.y = 0f;
                b.transform.position += off;
                bb = Encapsulate(brs);
                float depth = Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(binOut.x), 0f, Mathf.Abs(binOut.z))));
                Vector3 wallPt = binC - binOut * (md * 0.5f + 0.02f * k);
                b.transform.position += binOut * (Vector3.Dot(wallPt - bb.center, binOut) + depth + 0.04f * k);
            }
            PlaceBottomAt(b, floorY);
            ApplyMaterials(b, manifest, "metal_trash_can");
            binsPlaced = true;
        }
        Vector3 spot = binC + binOut * (md * 0.5f + 0.3f * k);
        spot.y = floorY;
        if (binsPlaced || binSlot >= 0)
        {
            var spill = Cube("Spill", kitchen, Vector3.zero, new Vector3(0.6f * k, 0.004f * k, 0.45f * k), Solid("Decor_Spill", new Color(0.18f, 0.12f, 0.06f), 0f, 0.9f));
            spill.transform.position = spot + Vector3.up * 0.003f * k;
            spill.transform.rotation = Quaternion.LookRotation(binOut);
            var shell = Solid("Decor_Roach", new Color(0.24f, 0.12f, 0.05f), 0.1f, 0.85f);
            for (int i = 0; i < 8; i++)
            {
                var roach = new GameObject("Cockroach").transform;
                roach.SetParent(kitchen, false);
                var off = Random.insideUnitCircle * 0.4f * k;
                roach.position = spot + new Vector3(off.x, 0.015f * k, off.y);
                roach.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float L = 0.11f * k;
                var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.name = "Body"; body.transform.SetParent(roach, false);
                body.transform.localScale = new Vector3(L * 0.55f, L * 0.22f, L);
                body.GetComponent<Renderer>().sharedMaterial = shell;
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(head.GetComponent<Collider>());
                head.name = "Head"; head.transform.SetParent(roach, false);
                head.transform.localPosition = new Vector3(0f, 0f, L * 0.5f);
                head.transform.localScale = new Vector3(L * 0.3f, L * 0.18f, L * 0.22f);
                head.GetComponent<Renderer>().sharedMaterial = shell;
                foreach (float sx in new[] { -1f, 1f })
                {
                    Cyl("Antenna", roach, new Vector3(sx * L * 0.15f, L * 0.05f, L * 0.95f), new Vector3(0.006f * k, L * 0.45f, 0.006f * k), black, Quaternion.Euler(75f, sx * 25f, 0f));
                    for (int lg = -1; lg <= 1; lg++)
                        Cyl("Leg", roach, new Vector3(sx * L * 0.33f, -L * 0.05f, lg * L * 0.28f), new Vector3(0.007f * k, L * 0.22f, 0.007f * k), black, Quaternion.Euler(0f, 0f, sx * 70f));
                }
                var cr = roach.gameObject.AddComponent<Cockroach>();
                cr.roamRadius = 0.55f * k; cr.speed = 0.5f * k; cr.fleeDistance = 1.6f * k;
                roachCount++;
            }
        }

        log.Add($"廚房：依出餐動線分區（回收洗碗 → 烹飪線 → 備料 → 冷藏倉儲），{units} 組設備、出餐保溫燈與出單夾、白磁磚牆、吊鍋架、{roachCount} 隻蟑螂");
    }

    /// <summary>
    /// Cat lounge in the free part of the counter area: a cat tree (sisal posts, carpeted platforms,
    /// a hideaway box), a cat bed, toys, a round rug and a little sign. Placed on the biggest open bit
    /// of floor that keeps clear of the exit, alarm, start point, route point and the bar.
    /// </summary>
    static void CatLounge(Transform root, Dictionary<string, Bounds> zones, float floorY, float k, Material black, List<string> log)
    {
        if (!zones.TryGetValue("PayArea", out var pay)) return;
        var avoid = new List<Vector3> { pay.center };
        foreach (var n in new[] { "ExitPoint", "FireAlarm", "RestaurantSpawn" })
        {
            var g = GameObject.Find(n);
            if (g != null) avoid.Add(g.transform.position);
        }
        foreach (var stool in root.GetComponentsInChildren<Transform>())
            if (stool.name == "BarStool") avoid.Add(stool.position);   // leave the bar seats free
        Vector3 best = default; float bestScore = -1f;
        for (float x = pay.min.x + 0.9f * k; x < pay.max.x - 0.9f * k; x += 0.35f * k)
            for (float z = pay.min.z + 0.9f * k; z < pay.max.z - 0.9f * k; z += 0.35f * k)
            {
                var p = new Vector3(x, floorY, z);
                if (!FreeFloor(p, 0.95f * k, 1.7f * k, k)) continue;
                float score = float.MaxValue;
                foreach (var q in avoid) { Vector3 d = q - p; d.y = 0f; score = Mathf.Min(score, d.magnitude); }
                if (score < 1.8f * k) continue;
                if (score > bestScore) { bestScore = score; best = p; }
            }
        if (bestScore < 0f) { log.Add("貓咪休息區：櫃檯區沒有足夠的空地"); return; }

        // Back the lounge onto the nearest wall, facing into the room.
        Vector3 origin = best + Vector3.up * 1.0f * k, wallN = Vector3.zero; float wallD = float.MaxValue; Vector3 wallP = default;
        Physics.SyncTransforms();
        foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            if (Physics.Raycast(origin, dir, out var hit, 4f * k, ~0, QueryTriggerInteraction.Ignore) && hit.distance < wallD)
            { wallD = hit.distance; wallN = -dir; wallP = hit.point; }
        var lounge = new GameObject("CatLounge").transform;
        lounge.SetParent(root, false);
        if (wallD < float.MaxValue)
        {
            Vector3 against = new Vector3(wallP.x, floorY, wallP.z) + wallN * 0.55f * k;
            lounge.position = FreeFloor(against + wallN * 0.6f * k, 0.6f * k, 1.4f * k, k) ? against : best;
            lounge.rotation = Quaternion.LookRotation(wallN);
        }
        else { lounge.position = best; lounge.rotation = Quaternion.identity; }
        float wallZ = -0.55f * k;   // the wall, in lounge-local z (only meaningful when backed onto a wall)

        var sisal = Solid("Decor_Sisal", new Color(0.78f, 0.66f, 0.47f), 0f, 0.1f);
        var carpet = Solid("Decor_CatCarpet", new Color(0.55f, 0.53f, 0.5f), 0f, 0.05f);
        var cushion = Solid("Decor_CatCushion", new Color(0.86f, 0.55f, 0.42f), 0f, 0.15f);
        var rugMat = Solid("Decor_LoungeRug", new Color(0.82f, 0.78f, 0.7f), 0f, 0.05f);
        var oak = Solid("Decor_Oak", new Color(0.62f, 0.42f, 0.25f), 0f, 0.45f);
        var pouf = Solid("Decor_Pouf", new Color(0.35f, 0.45f, 0.4f), 0f, 0.15f);
        var water = Solid("Decor_Water", new Color(0.35f, 0.6f, 0.85f), 0.1f, 0.95f);
        var kibble = Solid("Decor_Kibble", new Color(0.45f, 0.28f, 0.14f), 0f, 0.3f);
        var toyColors = new[] { new Color(0.95f, 0.3f, 0.35f), new Color(0.3f, 0.65f, 0.95f), new Color(0.98f, 0.8f, 0.25f) };
        var bowlMesh = Team12MeshKit.Lathe("Decor_Bowl", ProfileOf(0f, 0f, 0.06f, 0f, 0.13f, 0.07f, 0.14f, 0.08f, 0.125f, 0.08f, 0.055f, 0.012f, 0f, 0.012f), 28);
        var poufMesh = Team12MeshKit.Lathe("Decor_PoufShape", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.24f, 0f));
            Team12MeshKit.Arc(p, 0.24f, 0.2f, 0.2f, -90f, 90f, 10);
            p.Add(new Vector2(0.2f, 0.41f)); p.Add(new Vector2(0f, 0.42f));
        }), 32);
        var rim = Team12MeshKit.Torus("Decor_CatBedRim", 1f, 0.22f, 32, 10);

        GameObject Ball(string n, Vector3 lp, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = n; go.transform.SetParent(lounge, false);
            go.transform.localPosition = lp; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        // Round rug, cat bed, toys, food and water bowls.
        Cyl("Rug", lounge, new Vector3(0.2f * k, 0.006f * k, 0.55f * k), new Vector3(2.1f * k, 0.006f * k, 2.1f * k), rugMat);
        Team12MeshKit.Place("CatBed", lounge, rim, cushion, new Vector3(0.45f * k, 0.06f * k, 0.55f * k), 0.28f * k);
        Cyl("CatBedPad", lounge, new Vector3(0.45f * k, 0.03f * k, 0.55f * k), new Vector3(0.48f * k, 0.03f * k, 0.48f * k), carpet);
        for (int i = 0; i < 4; i++)
            Ball("Toy", new Vector3((-0.5f + i * 0.35f) * k, 0.04f * k, (1.0f - (i % 2) * 0.25f) * k),
                 new Vector3(0.08f, i == 3 ? 0.05f : 0.08f, i == 3 ? 0.13f : 0.08f) * k, Solid("Decor_Toy" + (i % 3), toyColors[i % 3], 0f, 0.4f));
        foreach (var (x, fill) in new[] { (1.05f, water), (1.35f, kibble) })
        {
            Team12MeshKit.Place("PetBowl", lounge, bowlMesh, Solid("Decor_PetBowl", new Color(0.9f, 0.9f, 0.88f), 0.6f, 0.7f), new Vector3(x * k, 0f, wallZ + 0.3f * k), k);
            Cyl("Fill", lounge, new Vector3(x * k, 0.055f * k, wallZ + 0.3f * k), new Vector3(0.2f * k, 0.005f * k, 0.2f * k), fill);
        }
        // Two poufs for guests who want to sit with the cats.
        foreach (float x in new[] { -0.55f, 0.95f })
            Team12MeshKit.Place("Pouf", lounge, poufMesh, pouf, new Vector3(x * k, 0f, 1.25f * k), k);

        // Cat tree against the wall: base, three sisal posts, hideaway box, platforms, a top bed and a hammock.
        var tree = new GameObject("CatTree").transform;
        tree.SetParent(lounge, false);
        tree.localPosition = new Vector3(-0.55f * k, 0f, wallZ + 0.4f * k);
        Cube("Base", tree, new Vector3(0f, 0.04f * k, 0f), new Vector3(0.85f * k, 0.08f * k, 0.65f * k), carpet);
        Cyl("Post", tree, new Vector3(-0.28f * k, 0.5f * k, -0.15f * k), new Vector3(0.11f * k, 0.45f * k, 0.11f * k), sisal);
        Cyl("Post", tree, new Vector3(0.28f * k, 0.95f * k, -0.15f * k), new Vector3(0.11f * k, 0.9f * k, 0.11f * k), sisal);
        Cyl("Post", tree, new Vector3(0f, 0.75f * k, 0.18f * k), new Vector3(0.1f * k, 0.7f * k, 0.1f * k), sisal);
        Cube("Box", tree, new Vector3(-0.15f * k, 0.3f * k, 0.05f * k), new Vector3(0.45f * k, 0.42f * k, 0.42f * k), carpet);
        Cyl("BoxDoor", tree, new Vector3(-0.15f * k, 0.3f * k, 0.262f * k), new Vector3(0.22f * k, 0.004f * k, 0.22f * k), black, Quaternion.Euler(90f, 0f, 0f));
        Cube("Platform", tree, new Vector3(-0.2f * k, 0.98f * k, -0.05f * k), new Vector3(0.5f * k, 0.05f * k, 0.45f * k), carpet);
        Cube("Platform", tree, new Vector3(0.1f * k, 1.45f * k, 0.1f * k), new Vector3(0.45f * k, 0.05f * k, 0.4f * k), carpet);
        Cyl("TopBed", tree, new Vector3(0.28f * k, 1.86f * k, -0.15f * k), new Vector3(0.5f * k, 0.04f * k, 0.5f * k), carpet);
        Team12MeshKit.Place("TopBedRim", tree, rim, cushion, new Vector3(0.28f * k, 1.9f * k, -0.15f * k), 0.21f * k);
        var hammock = Cube("Hammock", tree, new Vector3(0.05f * k, 0.62f * k, 0.02f * k), new Vector3(0.45f * k, 0.03f * k, 0.3f * k), cushion);
        hammock.transform.localRotation = Quaternion.Euler(0f, 0f, 6f);
        Cyl("ToyString", tree, new Vector3(-0.38f * k, 0.8f * k, 0.12f * k), new Vector3(0.006f * k, 0.15f * k, 0.006f * k), black);
        var toy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(toy.GetComponent<Collider>());
        toy.name = "ToyBall"; toy.transform.SetParent(tree, false);
        toy.transform.localPosition = new Vector3(-0.38f * k, 0.63f * k, 0.12f * k);
        toy.transform.localScale = Vector3.one * 0.07f * k;
        toy.GetComponent<Renderer>().sharedMaterial = Solid("Decor_Toy0", toyColors[0], 0f, 0.4f);
        var blocker = new GameObject("CatTreeBlocker", typeof(BoxCollider));
        blocker.transform.SetParent(tree, false);
        blocker.transform.localPosition = new Vector3(0f, 1.0f * k, 0f);
        blocker.GetComponent<BoxCollider>().size = new Vector3(0.9f * k, 2.0f * k, 0.7f * k);

        if (wallD < float.MaxValue)
        {
            // Wall-mounted climbing steps zig-zagging up the wall, with a little bridge at the top.
            var steps = new[] { (0.35f, 0.75f), (0.85f, 1.15f), (0.35f, 1.55f), (0.85f, 1.95f), (0.4f, 2.35f) };
            foreach (var (x, y) in steps)
            {
                Cube("CatStep", lounge, new Vector3(x * k, y * k, wallZ + 0.13f * k), new Vector3(0.42f * k, 0.04f * k, 0.26f * k), oak);
                Cube("StepBracket", lounge, new Vector3(x * k, (y - 0.06f) * k, wallZ + 0.05f * k), new Vector3(0.3f * k, 0.08f * k, 0.03f * k), black);
            }
            Cube("CatBridge", lounge, new Vector3(1.05f * k, 2.35f * k, wallZ + 0.13f * k), new Vector3(0.9f * k, 0.03f * k, 0.22f * k), oak);
            foreach (float bx in new[] { 0.65f, 1.45f })
                Cyl("BridgeRope", lounge, new Vector3(bx * k, 2.55f * k, wallZ + 0.13f * k), new Vector3(0.012f * k, 0.2f * k, 0.012f * k), black);

            // Wall plaque above the tree, facing the room.
            var plaque = Cube("Plaque", lounge, new Vector3(-0.5f * k, 2.55f * k, wallZ + 0.02f * k), new Vector3(1.0f * k, 0.42f * k, 0.03f * k), oak);
            var cgo = new GameObject("PlaqueText", typeof(RectTransform));
            cgo.transform.SetParent(lounge, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)cgo.transform;
            float unit = 0.002f * k;
            rt.localPosition = new Vector3(-0.5f * k, 2.55f * k, wallZ + 0.04f * k);
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);   // canvases face their -z: turn to face the room (+z)
            rt.localScale = Vector3.one * unit;
            rt.sizeDelta = new Vector2(1.0f * k / unit, 0.42f * k / unit);
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
            t.transform.SetParent(cgo.transform, false);
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = "CAT LOUNGE  =^.^=\n貓咪休息區"; t.fontSize = 56; t.fontStyle = FontStyle.Bold; t.lineSpacing = 1.1f;
            t.color = new Color(0.98f, 0.94f, 0.85f); t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
        AddPoint(lounge, "LoungeLight", lounge.TransformPoint(new Vector3(0.2f * k, 2.4f * k, 0.6f * k)), 3.2f * k, 1.2f, LampColor);

        log.Add("貓咪休息區：靠牆擺放，貓跳台（含吊床、貓屋）、牆面攀爬跳板與小橋、牆上招牌、貓床、碗、玩具、客人用軟墊");
    }


    // Shared Edison bulb parts, set by Build so helpers can hang bulbs too.
    static Mesh sBulbMesh, sSocketMesh;
    static Material sBulbMat;
    static float sCeilY;

    /// <summary>One Edison bulb on a black cord from the ceiling, bottom of the glass at bottomPos.</summary>
    static void HangBulb(Transform parent, Vector3 bottomPos, float k, Material brass, Material black)
    {
        if (sBulbMesh == null) return;
        float bulbH = 0.15f * k * 1.3f, sockH = 0.075f * k * 1.3f;
        var g = new GameObject("Bulb").transform;
        g.SetParent(parent, true);
        g.position = bottomPos;
        g.rotation = Quaternion.identity;
        Team12MeshKit.Place("Glass", g, sBulbMesh, sBulbMat, Vector3.zero, k * 1.3f).transform.position = bottomPos;
        Team12MeshKit.Place("Socket", g, sSocketMesh, brass, Vector3.zero, k * 1.3f).transform.position = bottomPos + Vector3.up * bulbH * 0.92f;
        float top = bottomPos.y + bulbH + sockH;
        var cord = Cyl("Cord", g, Vector3.zero, new Vector3(0.01f * k, (sCeilY - top) * 0.5f, 0.01f * k), black);
        cord.transform.position = new Vector3(bottomPos.x, (top + sCeilY) * 0.5f, bottomPos.z);
        cord.transform.rotation = Quaternion.identity;
        cord.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ============================== Poly Haven models ==============================

    [System.Serializable] class MatEntry { public string name, match, albedo, normal, ms; public bool cutout; }
    [System.Serializable] class ModelEntry { public string fbx; public MatEntry[] materials; }

    /// <summary>Reads manifest.json (written by Tools/polyhaven_fetch.py) into id -> entry.</summary>
    static Dictionary<string, ModelEntry> LoadManifest()
    {
        var result = new Dictionary<string, ModelEntry>();
        string path = Path.Combine(PH, "manifest.json");
        if (!File.Exists(path)) return result;
        // JsonUtility can't read dictionaries: pull each model block out by hand.
        string json = File.ReadAllText(path);
        int modelsAt = json.IndexOf("\"models\"");
        int texturesAt = json.IndexOf("\"textures\"");
        if (modelsAt < 0) return result;
        string models = json.Substring(modelsAt, (texturesAt > modelsAt ? texturesAt : json.Length) - modelsAt);
        foreach (System.Text.RegularExpressions.Match mm in System.Text.RegularExpressions.Regex.Matches(models, "\"(\\w+)\"\\s*:\\s*\\{\\s*\"fbx\""))
        {
            string id = mm.Groups[1].Value;
            int at = models.IndexOf("\"" + id + "\"");
            if (at < 0) continue;
            int open = models.IndexOf('{', at), depth = 0, end = open;
            for (; end < models.Length; end++)
            {
                if (models[end] == '{') depth++;
                else if (models[end] == '}' && --depth == 0) break;
            }
            result[id] = JsonUtility.FromJson<ModelEntry>(models.Substring(open, end - open + 1));
        }
        return result;
    }

    static GameObject Model(Dictionary<string, ModelEntry> manifest, string id)
    {
        if (!manifest.TryGetValue(id, out var e)) return null;
        return AssetDatabase.LoadAssetAtPath<GameObject>($"{PH}/{id}/{e.fbx}");
    }

    static GameObject Instance(GameObject model, Transform parent)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return go;
    }

    /// <summary>Gives every renderer of a Poly Haven model Standard materials made from its converted textures.</summary>
    static void ApplyMaterials(GameObject go, Dictionary<string, ModelEntry> manifest, string id)
    {
        if (!manifest.TryGetValue(id, out var e) || e.materials == null || e.materials.Length == 0) return;
        var mats = new Dictionary<string, Material>();
        foreach (var m in e.materials) mats[m.match ?? ""] = ModelMat(id, m);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                Material pick = null;
                string slotName = slots[i] != null ? slots[i].name.ToLowerInvariant() : "";
                foreach (var kv in mats) if (kv.Key != "" && slotName.Contains(kv.Key)) pick = kv.Value;
                if (pick == null) pick = mats.TryGetValue("", out var single) ? single : (r.name.ToLowerInvariant().Contains("leaves") && mats.ContainsKey("leaves") ? mats["leaves"] : FirstValue(mats));
                slots[i] = pick;
            }
            r.sharedMaterials = slots;
        }
    }

    static Material FirstValue(Dictionary<string, Material> d) { foreach (var v in d.Values) return v; return null; }

    static Material ModelMat(string id, MatEntry m)
    {
        string dir = $"{PH}/{id}";
        string path = $"{dir}/{m.name}_mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetTexture("_MainTex", Tex($"{dir}/{m.albedo}", TextureImporterType.Default, true));
        if (!string.IsNullOrEmpty(m.normal))
        {
            mat.SetTexture("_BumpMap", Tex($"{dir}/{m.normal}", TextureImporterType.NormalMap, false));
            mat.EnableKeyword("_NORMALMAP");
        }
        if (!string.IsNullOrEmpty(m.ms))
        {
            mat.SetTexture("_MetallicGlossMap", Tex($"{dir}/{m.ms}", TextureImporterType.Default, false));
            mat.EnableKeyword("_METALLICGLOSSMAP");
            mat.SetFloat("_GlossMapScale", 1f);
        }
        if (m.cutout)
        {
            mat.SetFloat("_Mode", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.doubleSidedGI = true;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture2D Tex(string path, TextureImporterType type, bool srgb)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.textureType != type || ti.sRGBTexture != srgb))
        {
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null && File.Exists(path))
        {
            // Just pulled and not imported as a texture yet: import it now and try again.
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(path) is TextureImporter t2 && (t2.textureType != type || t2.sRGBTexture != srgb))
            {
                t2.textureType = type;
                t2.sRGBTexture = srgb;
                t2.SaveAndReimport();
            }
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) Debug.LogWarning("[Team12] 讀不到貼圖：" + path);
        }
        return tex;
    }

    // ============================== materials ==============================

    static Material GetMat(string name, Shader shader)
    {
        if (!AssetDatabase.IsValidFolder(MatDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Team12/Materials")) AssetDatabase.CreateFolder("Assets/_Team12", "Materials");
            AssetDatabase.CreateFolder("Assets/_Team12/Materials", "Decor");
        }
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != shader) m.shader = shader;
        return m;
    }

    static Material Tri(string name, Texture2D tex, Color tint, float tile, float smooth)
    {
        var shader = Shader.Find("Team12/WorldTriplanar") ?? Shader.Find("Standard");
        var m = GetMat(name, shader);
        m.SetTexture("_MainTex", tex);
        m.SetColor("_Color", tint);
        m.SetFloat("_Tile", tile);
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_SplitY", -100000f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Solid(string name, Color c, float metallic, float smooth)
    {
        var m = GetMat(name, Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Glow(string name, Color c, float intensity)
    {
        var m = Solid(name, c, 0f, 0.3f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * intensity);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material PosterMat(Texture2D tex)
    {
        var m = GetMat("Decor_" + tex.name, Shader.Find("Standard"));
        m.SetTexture("_MainTex", tex);
        m.color = Color.white;
        m.SetFloat("_Glossiness", 0.25f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material[] Fill(int n, Material m)
    {
        var a = new Material[Mathf.Max(1, n)];
        for (int i = 0; i < a.Length; i++) a[i] = m;
        return a;
    }

    // ============================== helpers ==============================

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    /// <summary>Primitive without a collider, at a world position and world size.</summary>
    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 worldPos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Bounds Encapsulate(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void FitHeight(GameObject go, float height)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        float h = Encapsulate(rs).size.y;
        if (h > 0.0001f) go.transform.localScale *= height / h;
    }

    /// <summary>
    /// The Poly Haven cat statue's face is not along its +Z: turned with LookRotation alone it looked
    /// sideways along the wall. This extra turn makes it face where it is told to look.
    /// </summary>
    const float CatStatueFaceYaw = 90f;

    static void PlaceBottomAt(GameObject go, float y)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        go.transform.position += Vector3.up * (y - Encapsulate(rs).min.y);
    }
}
#endif
