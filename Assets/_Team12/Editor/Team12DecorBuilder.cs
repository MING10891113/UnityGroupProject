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
public static class Team12DecorBuilder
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
        }
        foreach (var z in new[] { "SeatArea", "VIPArea", "PayArea", "Kichen", "StorageArea" }) FloorMat(z, floorMat);
        FloorMat("BathroomArea", marbleMat);

        // ---------- walls extended up to the raised ceiling ----------
        var raise = Child(root.transform, "WallExtensions");
        var tops = new List<Bounds>();
        foreach (var w in walls) tops.Add(w.bounds);
        var door = GameObject.Find("WallsAndFloors_SM_Wall_Windows_3m_Door_11");   // the entrance wall piece
        if (door != null) { var drs = door.GetComponentsInChildren<Renderer>(); if (drs.Length > 0) tops.Add(Encapsulate(drs)); }
        foreach (var b in tops)
        {
            if (b.max.y >= wallTop - 0.01f) continue;
            float h = wallTop - b.max.y + 0.05f * k;
            Prim(PrimitiveType.Cube, "Extension", raise, new Vector3(b.center.x, b.max.y - 0.05f * k + h * 0.5f, b.center.z),
                 new Vector3(Mathf.Max(b.size.x, 0.05f * k), h, Mathf.Max(b.size.z, 0.05f * k)), wallMat);
        }

        // ---------- entrance: re-skin the door wall piece to match, and an EXIT sign above it ----------
        if (door != null)
        {
            foreach (var r in door.GetComponentsInChildren<Renderer>())
            {
                backup.Record(r); Undo.RecordObject(r, "Decor");
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string n = ms[i] != null ? ms[i].name.ToLowerInvariant() : "";
                    if (n.Contains("wallpaint")) ms[i] = wallMat;
                    else if (n.Contains("woodtrim") || n.Contains("metal")) ms[i] = black;
                }
                r.sharedMaterials = ms;
            }
            var exitT = GameObject.Find("ExitPoint");
            Bounds db = Encapsulate(door.GetComponentsInChildren<Renderer>());
            Vector3 inward = building.center - db.center; inward.y = 0f;
            bool doorThinX = db.size.x < db.size.z;
            inward = doorThinX ? new Vector3(Mathf.Sign(inward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(inward.z));
            Vector3 sc2 = exitT != null ? exitT.transform.position : db.center;
            Vector3 signPos = new Vector3(doorThinX ? db.center.x : sc2.x, floorY + 2.6f * k, doorThinX ? sc2.z : db.center.z)
                              + inward * ((doorThinX ? db.size.x : db.size.z) * 0.5f + 0.05f * k);
            ExitSign(root.transform, signPos, inward, k);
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
        {
            Bounds pay = zones["PayArea"];
            var cl = Child(ceiling, "BulbRow_Counter");
            bool payX = pay.size.x >= pay.size.z;
            float len = (payX ? pay.size.x : pay.size.z) * 0.6f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = pay.center + (payX ? Vector3.right : Vector3.forward) * (-len * 0.5f + len * i / 4f);
                Bulb(cl, new Vector3(p.x, floorY + 2.55f * k + (i % 2) * 0.18f * k, p.z));
            }
            AddPoint(cl, "Light", new Vector3(pay.center.x, floorY + 2.5f * k, pay.center.z), 5.5f * k, 2f, LampColor);
        }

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
            var exit = GameObject.Find("ExitPoint");
            if (exit != null)
            {
                Vector3 inward = building.center - exit.transform.position; inward.y = 0f; inward.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, inward);
                spots.Add((exit.transform.position + inward * 1.4f * k + side * 1.3f * k, building.center));
                spots.Add((exit.transform.position + inward * 1.4f * k - side * 1.3f * k, building.center));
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
                if (look.sqrMagnitude > 0.001f) cat.transform.rotation = Quaternion.LookRotation(look.normalized) * cat.transform.rotation;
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
        float aisle = 1.05f * k, depth = 0.65f * k, height = 1.08f * k;

        WallFace face = null; float len = 0f; Vector3 center = default;
        foreach (var f in faces)
        {
            if (f.zone != "PayArea") continue;
            float l = Mathf.Min(f.length - 1.2f * k, 4.2f * k);
            if (l < 2.4f * k) continue;
            Vector3 c = f.center + f.normal * (aisle + depth * 0.5f); c.y = floorY;
            var rot = Quaternion.LookRotation(f.normal);
            bool ok = true;
            // Whole footprint (plus the stools in front) inside the counter area.
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                Vector3 p = c + rot * new Vector3(corner.x * l * 0.5f, 0f, corner.y * (depth * 0.5f + (corner.y > 0 ? 0.6f * k : 0f)));
                if (p.x < pay.min.x || p.x > pay.max.x || p.z < pay.min.z || p.z > pay.max.z) ok = false;
            }
            // Keep clear of the exit, the alarm, the start point and the customers' route point (centre of the area).
            float Clear(Vector3 p)
            {
                Vector3 local = Quaternion.Inverse(rot) * (p - c);
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - l * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(local.z) - depth * 0.5f);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
            if (exitT != null && Clear(exitT.transform.position) < 2.2f * k) ok = false;
            if (alarmT != null && Clear(alarmT.transform.position) < 1.6f * k) ok = false;
            if (spawnT != null && Clear(spawnT.transform.position) < 0.9f * k) ok = false;
            if (Clear(pay.center) < 0.8f * k) ok = false;
            // Nothing else standing there.
            Physics.SyncTransforms();
            foreach (var col in Physics.OverlapBox(c + Vector3.up * 0.7f * k, new Vector3(l * 0.5f, 0.5f * k, depth * 0.5f + aisle * 0.4f), rot, ~0, QueryTriggerInteraction.Ignore))
                if (col.gameObject != f.wall.gameObject) { ok = false; break; }
            if (!ok) continue;
            face = f; len = l; center = c;
            break;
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
        MenuBoard(bar, new Vector3(0f, 2.95f * k, wallZ + 0.03f * k), Mathf.Min(len * 0.7f, 2.6f * k), 0.85f * k, k, black);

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
        AddPoint(bar, "BarLight", bar.TransformPoint(new Vector3(0f, 2.2f * k, -aisle * 0.5f)), 5f * k, 1.6f, LampColor);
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
    static bool Bookshelf(Transform root, WallFace f, float along, float floorY, float k, Dictionary<string, ModelEntry> manifest, string id)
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
        shelf.name = "Bookshelf";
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
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = b.center + f.along * (s * width * 0.22f); p.y = y;
                bool usePlant = (n % 3 == 2) && pot != null;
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
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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

    static void PlaceBottomAt(GameObject go, float y)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        go.transform.position += Vector3.up * (y - Encapsulate(rs).min.y);
    }
}
#endif
