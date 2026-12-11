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
/// Modern luxury cat-café look for the restaurant in group.unity:
///   - walls: warm plaster above, smoked-walnut panelling below, thin brass line between
///     (world-space shader, so the stretched wall cubes don't smear the texture)
///   - floors: herringbone parquet (dining, VIP, counter), marble (toilets)
///   - a ceiling with linear light strips, a modern pendant over every table, LED halo rings
///     over the VIP area and the counter, soft fill lights and reflection probes
///   - cat posters and large mirrors on the walls, concrete cat statues, potted plants
/// Kitchen and storage floors are left for phase 2 (industrial kitchen, storage shelves).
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

    const float CeilingRaise = 1.5f; // ceiling height = original wall height x this

    // "Latte x caramel walnut x brass": warm mid tones, with the lamps adding the glow.
    static readonly Color WallTint = new Color(0.80f, 0.68f, 0.56f);    // latte plaster
    static readonly Color PanelTint = new Color(0.58f, 0.42f, 0.31f);   // caramel walnut panelling
    static readonly Color FloorTint = new Color(0.86f, 0.72f, 0.58f);   // honey oak herringbone
    static readonly Color MarbleTint = new Color(0.90f, 0.84f, 0.76f);  // warm stone (toilets)
    static readonly Color CeilingTint = new Color(0.72f, 0.66f, 0.58f); // warm oat
    static readonly Color LampColor = new Color(1f, 0.78f, 0.55f);      // ~2700 K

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

        // ---------- materials ----------
        var manifest = LoadManifest();
        Texture2D Surf(string id) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{PH}/Surfaces/{id}_albedo.jpg");

        var wallMat = Tri("Decor_Wall", Surf("plastered_wall_02"), WallTint, 2.6f * k, 0.2f);
        wallMat.SetTexture("_LowerTex", Surf("smoked_walnut_veneer"));
        wallMat.SetColor("_LowerColor", PanelTint);
        wallMat.SetFloat("_LowerTile", 1.8f * k);
        wallMat.SetFloat("_LowerGloss", 0.5f);
        wallMat.SetFloat("_SplitY", floorY + 1.05f * k);
        wallMat.SetFloat("_BandWidth", 0.035f * k);
        var parquetMat = Tri("Decor_FloorParquet", Surf("herringbone_parquet"), FloorTint, 2.2f * k, 0.5f);
        var marbleMat = Tri("Decor_FloorMarble", Surf("marble_01"), MarbleTint, 3.2f * k, 0.65f);
        var ceilingMat = Tri("Decor_Ceiling", Surf("painted_plaster_wall"), CeilingTint, 3.5f * k, 0.08f);

        var brass = Solid("Decor_Brass", new Color(0.83f, 0.65f, 0.36f), 0.85f, 0.75f);
        var black = Solid("Decor_MatteBlack", new Color(0.08f, 0.08f, 0.09f), 0.2f, 0.45f);
        var mirror = Solid("Decor_Mirror", new Color(0.96f, 0.97f, 0.98f), 1f, 0.97f);
        var stripGlow = Glow("Decor_LightStrip", new Color(1f, 0.9f, 0.76f), 1.8f);
        var bulbGlow = Glow("Decor_Bulb", new Color(1f, 0.85f, 0.62f), 2.4f);
        var haloGlow = Glow("Decor_Halo", new Color(1f, 0.88f, 0.7f), 2.6f);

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
        FloorMat("SeatArea", parquetMat); FloorMat("VIPArea", parquetMat); FloorMat("PayArea", parquetMat);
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

        // ---------- ceiling (hidden from the pocket map). It blocks the sun, so the inside is lit by the lamps. ----------
        var ceiling = Child(root.transform, "Ceiling");
        ceiling.gameObject.AddComponent<HideFromMiniMap>();
        float ct = 0.15f * k;
        var slab = Prim(PrimitiveType.Cube, "CeilingSlab", ceiling,
            new Vector3(building.center.x, wallTop + ct * 0.5f, building.center.z),
            new Vector3(building.size.x + 1f * k, ct, building.size.z + 1f * k), ceilingMat);
        slab.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.TwoSided;

        // Linear light strips across every area (emissive only: they look lit and cost nothing).
        int strips = 0;
        foreach (var kv in zones)
        {
            Bounds b = kv.Value;
            bool alongX = b.size.x >= b.size.z;
            float across = alongX ? b.size.z : b.size.x, len = (alongX ? b.size.x : b.size.z) * 0.75f;
            int n = Mathf.Max(1, Mathf.FloorToInt(across / (2.6f * k)));
            for (int i = 0; i < n; i++)
            {
                float off = (i + 0.5f) / n - 0.5f;
                Vector3 c = new Vector3(b.center.x + (alongX ? 0f : off * across), wallTop - 0.015f * k, b.center.z + (alongX ? off * across : 0f));
                Vector3 size = alongX ? new Vector3(len, 0.03f * k, 0.07f * k) : new Vector3(0.07f * k, 0.03f * k, len);
                Prim(PrimitiveType.Cube, $"Strip_{kv.Key}_{i}", ceiling, c, size, stripGlow).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                strips++;
            }
        }

        // ---------- pendants over the tables ----------
        var lampModel = Model(manifest, "modern_ceiling_lamp_01");
        int pendants = 0;
        var tables = new List<Bounds>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.StartsWith("BoothsChairsTables_SM_Table") && (t.parent == null || !t.parent.name.StartsWith("BoothsChairsTables_SM_Table")))
            {
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) tables.Add(Encapsulate(rs));
            }
        foreach (var tb in tables)
        {
            float lampH = 0.42f * k;
            float bottom = Mathf.Min(tb.max.y + 1.75f * k, wallTop - 0.8f * k);
            var hang = Child(ceiling, $"Pendant_{pendants + 1}");
            hang.position = new Vector3(tb.center.x, bottom, tb.center.z);
            if (lampModel != null)
            {
                var lamp = Instance(lampModel, hang);
                FitHeight(lamp, lampH);
                PlaceBottomAt(lamp, bottom);
                ApplyMaterials(lamp, manifest, "modern_ceiling_lamp_01");
            }
            else Prim(PrimitiveType.Sphere, "Shade", hang, hang.position + Vector3.up * lampH * 0.5f, Vector3.one * 0.35f * k, black);
            Prim(PrimitiveType.Sphere, "Bulb", hang, hang.position + Vector3.up * 0.06f * k, Vector3.one * 0.09f * k, bulbGlow);
            AddPoint(hang, "Light", hang.position - Vector3.up * 0.1f * k, 4.5f * k, 1.9f, LampColor);
            var cord = Prim(PrimitiveType.Cylinder, "Cord", hang, new Vector3(hang.position.x, (bottom + lampH + wallTop) * 0.5f, hang.position.z),
                            new Vector3(0.012f * k, (wallTop - bottom - lampH) * 0.5f, 0.012f * k), black);
            cord.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            pendants++;
        }

        // ---------- LED halo rings: VIP (large, double) and counter ----------
        var mRing = Team12MeshKit.Torus("Decor_HaloBrass", 1f, 0.035f, 96, 12);
        var mGlow = Team12MeshKit.Torus("Decor_HaloGlow", 1f, 0.018f, 96, 8);
        void Halo(string name, Vector3 center, float radius, float heightAboveFloor)
        {
            float dropBelowCeiling = wallTop - (floorY + heightAboveFloor);
            var h = Child(ceiling, name);
            h.position = new Vector3(center.x, floorY + heightAboveFloor, center.z);
            AddPoint(h, "Light", h.position - Vector3.up * 0.2f * k, radius * 3.2f, 1.5f, LampColor);
            Team12MeshKit.Place("Ring", h, mRing, brass, Vector3.zero, radius);
            Team12MeshKit.Place("Glow", h, mGlow, haloGlow, new Vector3(0f, -0.03f * k, 0f), radius * 0.985f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                Vector3 p = new Vector3(Mathf.Cos(a) * radius, dropBelowCeiling * 0.5f, Mathf.Sin(a) * radius);
                Prim(PrimitiveType.Cylinder, "Cable", h, h.position + p, new Vector3(0.008f * k, dropBelowCeiling * 0.5f, 0.008f * k), black)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        if (zones.TryGetValue("VIPArea", out var vip))
        {
            Halo("Halo_VIP_Outer", vip.center, 1.25f * k, 3.15f * k);
            Halo("Halo_VIP_Inner", vip.center, 0.75f * k, 2.75f * k);
        }
        Halo("Halo_Counter", zones["PayArea"].center, 0.7f * k, 3.0f * k);

        // ---------- soft fill lights + reflection probes, one per area ----------
        var lights = Child(root.transform, "Lighting");
        foreach (var kv in zones)
        {
            Bounds b = kv.Value;
            var l = Child(lights, "Fill_" + kv.Key).gameObject.AddComponent<Light>();
            l.transform.position = new Vector3(b.center.x, wallTop - 0.5f * k, b.center.z);
            l.type = LightType.Point;
            l.range = Mathf.Max(b.size.x, b.size.z) * 0.85f + 2f * k;
            l.intensity = 0.9f;
            l.color = LampColor;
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

        float panelTop = floorY + 1.05f * k;   // the brass line between plaster and panelling
        foreach (var want in new[] { ("SeatArea", 4f, 1.9f, 2.0f), ("BathroomArea", 2f, 1.3f, 1.6f), ("VIPArea", 4f, 1.9f, 2.0f) })
        {
            foreach (var f in faces)
            {
                if (f.zone != want.Item1 || f.length < want.Item2 * k) continue;
                float my = panelTop + 0.35f * k + want.Item4 * k * 0.5f;   // bottom edge 0.35 m above the line
                if (!FreeSpot(f, 0f, want.Item3 * k, want.Item4 * k, my, f.wall)) continue;
                Framed(art, $"Mirror_{want.Item1}", f, 0f, want.Item3 * k, want.Item4 * k, my, mirror, brass, k);
                used.Add((f, 0f)); mirrors++;
                break;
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
                if (f.zone == "Kichen" || f.zone == "StorageArea") continue;   // phase 2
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
                if (look.sqrMagnitude > 0.001f) cat.transform.rotation = Quaternion.LookRotation(look.normalized);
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
                plant.transform.rotation = Quaternion.Euler(0f, plants * 67f, 0f);
                FitHeight(plant, (id == "potted_plant_02" ? 1.4f : 1.1f) * k);
                PlaceBottomAt(plant, floorY);
                ApplyMaterials(plant, manifest, id);
                plants++;
            }
        }

        log.Add($"天花板燈帶 {strips} 條、吊燈 {pendants} 盞（每張桌子上方）、光環吊燈 3 圈");
        log.Add($"壁畫 {posters} 幅、大鏡子 {mirrors} 面、貓咪雕像 {statues} 座、盆栽 {plants} 盆");
        log.Add("廚房與倉庫地板留到第二階段（工業風廚房、倉庫貨架）");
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
                faces.Add(new WallFace { wall = w, center = new Vector3(c.x, 0f, c.z), normal = n, along = thinX ? Vector3.forward : Vector3.right, length = len, zone = zone });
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

    static bool FreeFloor(Vector3 p, float radius, float height, float k)
    {
        Physics.SyncTransforms();
        return !Physics.CheckCapsule(p + Vector3.up * (radius + 0.08f * k), p + Vector3.up * Mathf.Max(height, radius * 2f + 0.1f), radius, ~0, QueryTriggerInteraction.Ignore);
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
        foreach (var id in new[] { "modern_ceiling_lamp_01", "concrete_cat_statue", "potted_plant_04", "potted_plant_02" })
        {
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
