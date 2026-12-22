#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Team12 > Setup Fire Scenario (current scene)
///
/// Wires the "fire emergency + find the lost cat" scenario into the team's
/// existing restaurant scene (group.unity) by finding objects by name:
///   Staff (player), Main Camera, Kichen / SeatArea / VIPArea / StorageArea /
///   BathroomArea / PayArea (floor zones), cat_5 and cat_5 (1) (the two cats), the door prefab.
/// Safe to run again: it deletes its own previous root and rebuilds, but objects the
/// team has moved (fire nodes, hide spots, NPCs, alarm, gas valve, shift-task items and
/// zones, evacuation route, exit, extinguisher) keep their positions.
/// "Reset positions" rebuilds everything at the default spots.
/// </summary>
public static class Team12ScenarioBuilder
{
    const string RootName = "Team12_FireScenario";
    const string MatDir = "Assets/_Team12/Materials";
    const string SmokePrefab = "Assets/msVFX_Free Smoke Effects Pack/Prefabs/msVFX_Stylized Smoke 1.prefab";
    const string OvenPrefab = "Assets/TMI - Kitchen/Prefabs/oven_1.prefab";
    const string BotModel = "Assets/EEJANAI_Team/Commons/Model/EEJANAIbot.fbx";
    const string StandPrefab = "Assets/TMI - Kitchen/Prefabs/kitchen_stand.prefab";
    const string PanPrefab = "Assets/TMI - Kitchen/Prefabs/frying_pan.prefab";
    const string PotPrefab = "Assets/TMI - Kitchen/Prefabs/cooking_pot.prefab";
    const string KnifePrefab = "Assets/TMI - Kitchen/Prefabs/knife.prefab";
    const string PlatePrefab = "Assets/TMI - Kitchen/Prefabs/plate.prefab";
    const string AnimDir = "Assets/EEJANAI_Team/CookingAnimations/Animations/Animator/";

    // Top-level groups under the root whose children keep their hand-placed positions on rebuild.
    static readonly string[] PreservedGroups =
    {
        "FireNodes", "CatHideSpots", "NPCs", "Interactables", "ShiftTasks", "EvacRoute",
        "ExitPoint", "FireExtinguisher", "Kitchen_Oven_FireOrigin", "Kitchen_ServingCounter", "Kitchen_CookingCounter", "MapLabels",
    };

    [MenuItem("Tools/Team12/Setup Fire Scenario (current scene)")]
    public static void Setup() => Build(true);

    [MenuItem("Tools/Team12/Setup Fire Scenario (reset positions)")]
    public static void SetupReset()
    {
        if (EditorUtility.DisplayDialog("Team12", "所有情境物件會回到預設位置，手動調整過的位置會遺失。確定嗎？", "重設", "取消"))
            Build(false);
    }

    static void Build(bool keepPositions)
    {
        var log = new List<string>();

        var old = GameObject.Find(RootName);
        var saved = keepPositions && old != null ? SavePoses(old.transform) : new Dictionary<string, Pose>();
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Team12 Fire Scenario");

        // ---------- Zones ----------
        Bounds kitchen = ZoneBounds("Kichen", log);
        Bounds seat = ZoneBounds("SeatArea", log);
        Bounds vip = ZoneBounds("VIPArea", log);
        Bounds storage = ZoneBounds("StorageArea", log);
        Bounds bath = ZoneBounds("BathroomArea", log);
        Bounds pay = ZoneBounds("PayArea", log);

        // ---------- Player ----------
        var staff = GameObject.Find("Staff");
        InteractionController interaction = null;
        if (staff == null) log.Add("找不到 Staff（玩家）");
        else
        {
            var moves = staff.GetComponents<PlayerMovement>();
            for (int i = 1; i < moves.Length; i++) Undo.DestroyObjectImmediate(moves[i]);
            if (moves.Length > 1) log.Add($"移除了 Staff 上重複的 PlayerMovement（{moves.Length - 1} 個）");

            var cam = staff.GetComponentInChildren<Camera>();
            interaction = staff.GetComponent<InteractionController>();
            if (interaction == null) interaction = Undo.AddComponent<InteractionController>(staff);
            interaction.eye = cam;
            interaction.interactRange = 3f;

            if (cam != null)
            {
                var hp = cam.transform.Find("HoldPoint");
                if (hp == null)
                {
                    hp = new GameObject("HoldPoint").transform;
                    Undo.RegisterCreatedObjectUndo(hp.gameObject, "HoldPoint");
                    hp.SetParent(cam.transform, false);
                }
                hp.localPosition = new Vector3(0.25f, -0.25f, 0.6f);
                hp.localRotation = Quaternion.identity;
                interaction.holdPoint = hp;
            }
            EditorUtility.SetDirty(interaction);
        }

        // ---------- Scale of the scene ----------
        // The restaurant isn't built at real-world size, so measure the player's eye height and
        // size everything (equipment height, zones, smoke, crouch) relative to it.
        float floorY = pay.max.y;
        float eyeH = 1.6f;
        Camera playerCam = staff != null ? staff.GetComponentInChildren<Camera>() : null;
        Physics.SyncTransforms();
        if (playerCam != null)
        {
            eyeH = playerCam.transform.position.y - floorY;
            float nearest = float.MaxValue;
            foreach (var h in Physics.RaycastAll(playerCam.transform.position, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(staff.transform) && h.distance < nearest)
                { nearest = h.distance; eyeH = h.distance; floorY = h.point.y; }
            // In edit mode the player may be floating above the floor (it drops when Play starts),
            // so measure the eye from the bottom of the player's collider instead.
            var staffCol = staff.GetComponent<Collider>();
            if (staffCol != null) eyeH = playerCam.transform.position.y - staffCol.bounds.min.y;
            eyeH = Mathf.Clamp(eyeH, 1f, 5f);
        }
        float k = eyeH / 1.6f; // 1 = real-world size
        log.Add($"玩家眼睛高度 {eyeH:0.00} m（場景比例約 {k:0.0} 倍）");
        if (interaction != null) { interaction.interactRange = 2.2f * k; EditorUtility.SetDirty(interaction); }

        // ---------- Fire ----------
        var flameMat = GetFlameMaterial();
        var fireRoot = Child(root.transform, "FireNodes");

        Vector3 kc = Top(kitchen);
        var n1 = MakeFireNode(fireRoot, "Fire_1_KitchenStove", kc, flameMat, k);
        var n2 = MakeFireNode(fireRoot, "Fire_2_KitchenWest", new Vector3(kitchen.min.x + 2.5f, kc.y, kitchen.center.z), flameMat, k);
        var n3 = MakeFireNode(fireRoot, "Fire_3_SeatCorner", new Vector3(seat.max.x - 3f, Top(seat).y, seat.max.z - 3f), flameMat, k);
        var n4 = MakeFireNode(fireRoot, "Fire_4_VIPNorth", new Vector3(vip.center.x, Top(vip).y, vip.max.z - 3f), flameMat, k);
        n1.connectedNodes.Add(n2); n1.connectedNodes.Add(n4);
        n2.connectedNodes.Add(n3);
        n2.spreadDelay = 20f;
        n3.blocksPath = true;

        // An oven as the visible origin of the fire.
        var ovenAsset = AssetDatabase.LoadAssetAtPath<GameObject>(OvenPrefab);
        if (ovenAsset != null)
        {
            var oven = (GameObject)PrefabUtility.InstantiatePrefab(ovenAsset, root.transform);
            oven.name = "Kitchen_Oven_FireOrigin";
            oven.transform.position = kc + Vector3.back * 1.2f;
            FitHeightOnFloor(oven, 0.95f * k, kc.y);
        }

        var fireManagerGO = Child(root.transform, "FireManager").gameObject;
        var fm = fireManagerGO.AddComponent<FireManager>();
        fm.allNodes.AddRange(new[] { n1, n2, n3, n4 });
        fm.originNode = n1;
        fm.startDelay = 15f;
        fm.autoStart = false;   // GameManager's shift phase starts the fire
        fm.allowSpread = true;  // untick for fixed fire points if the PC struggles
        fm.maxBurning = 4;

        // ---------- Cats (two of them; each hides in a different spot) ----------
        var hideRoot = Child(root.transform, "CatHideSpots");
        // Preferred corners (from the current restaurant layout); the search moves each one to the
        // nearest open bit of floor big enough for a cat. Drag them in the scene to change.
        float catH = 1.4f * k * 0.6f, catR = 0.35f * k;
        var hideSpots = new[]
        {
            HideSpot(hideRoot, "HideSpot_Bathroom",   FindFreeFloor(bath,    new Vector3(-16.5f, 0f, -33.5f), floorY, catR, catH, root.transform)),
            HideSpot(hideRoot, "HideSpot_Storage",    FindFreeFloor(storage, new Vector3(-24.5f, 0f, 23f),    floorY, catR, catH, root.transform)),
            HideSpot(hideRoot, "HideSpot_VIPCorner",  FindFreeFloor(vip,     new Vector3(35f, 0f, -9f),       floorY, catR, catH, root.transform)),
            HideSpot(hideRoot, "HideSpot_SeatCorner", FindFreeFloor(seat,    new Vector3(-17f, 0f, -10.5f),   floorY, catR, catH, root.transform)),
        };
        var cats = FindCats();
        if (cats.Count == 0) log.Add("找不到貓咪（cat_5 / cat_5 (1)）");
        else if (cats.Count != 2) log.Add($"找到 {cats.Count} 隻貓咪（預期 2 隻），過關需要救出全部");
        foreach (var catGO in cats)
        {
            if (catGO.GetComponentInChildren<Collider>() == null) FitBoxCollider(catGO);
            var cat = catGO.GetComponent<CatAI>();
            if (cat == null) cat = Undo.AddComponent<CatAI>(catGO);
            Undo.RecordObject(cat, "Cat hide spots");
            cat.hideSpots = hideSpots;
            EditorUtility.SetDirty(cat);
        }

        // ---------- NPCs ----------
        var npcRoot = Child(root.transform, "NPCs");
        var npcs = new List<NPCEvacuate>();
        // The cook, at a counter with a pan and a pot.
        var chefPos = new Vector3(kitchen.max.x - 3f, floorY, kitchen.center.z + 3f);
        var chef = MakeNPC(npcRoot, "NPC_Staff_Cook", chefPos, "cook using pan.controller", -90f, k, log);
        if (chef != null) { chef.isStaff = true; npcs.Add(chef); }
        MakeCookingCounter(root.transform, chefPos, Quaternion.Euler(0f, -90f, 0f), floorY, k);

        // Customers sitting in booths at different tables, eating / drinking.
        string[] customerAnims = { "eating food.controller", "drinking.controller", "stir.controller", "eating food.controller", "drinking.controller" };
        int count = Team12NpcSkinner.CustomerCount;
        var seats = FindCustomerSeats(count, Top(seat), floorY, k);
        if (seats.Count < count) log.Add($"只找到 {seats.Count} 個適合的座位，客人人數 {seats.Count} 位");
        for (int i = 0; i < seats.Count; i++)
        {
            var c = MakeNPC(npcRoot, $"NPC_Customer_{i + 1}", seats[i].position, customerAnims[i % customerAnims.Length],
                            seats[i].rotation.eulerAngles.y, k, log);
            if (c == null) continue;
            c.gameObject.AddComponent<SitPose>();
            npcs.Add(c);
        }

        // ---------- Fire extinguisher (E pick up / Q drop / hold left click) ----------
        MakeExtinguisher(root.transform, new Vector3(pay.center.x, floorY + 0.35f * k, pay.center.z), k);

        // ---------- Exit ----------
        var exit = Child(root.transform, "ExitPoint");
        var door = GameObject.Find("WallsAndFloors_SM_Wall_Windows_3m_Door_11");
        if (door != null) exit.position = new Vector3(door.transform.position.x, pay.max.y, door.transform.position.z);
        else { exit.position = Top(pay); log.Add("找不到大門 prefab，出口先放在 PayArea 中央"); }

        // ---------- Evacuation route (customers walk these points in order, then the exit) ----------
        var routeRoot = Child(root.transform, "EvacRoute");
        var r1 = Child(routeRoot, "Route_1_Counter"); r1.position = Top(pay);
        // Points the team added by hand under EvacRoute survive a rebuild.
        foreach (var kv in saved)
        {
            if (!kv.Key.StartsWith("EvacRoute/") || kv.Key.Split('/').Length != 2) continue;
            string pointName = kv.Key.Substring("EvacRoute/".Length);
            if (routeRoot.Find(pointName) != null) continue;
            Child(routeRoot, pointName).SetPositionAndRotation(kv.Value.position, kv.Value.rotation);
        }
        // Walk the points in name order (Route_1, Route_2, ...), then the exit.
        var routePoints = new List<Transform>();
        foreach (Transform c in routeRoot) routePoints.Add(c);
        routePoints.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        routePoints.Add(exit);
        var route = routePoints.ToArray();
        foreach (var npc in npcs) if (npc != null) npc.route = route;

        // ---------- Alarm (counter wall) + gas valve (kitchen wall) ----------
        Physics.SyncTransforms();
        var interRoot = Child(root.transform, "Interactables");
        MakeFireAlarm(interRoot, root.transform, Top(pay), floorY, eyeH * 0.85f, k, log);
        MakeGasValve(interRoot, root.transform, kc + Vector3.right * 1.5f, floorY, eyeH * 0.75f, k, log);

        // ---------- Shift tasks: serve food, clear a table ----------
        var taskRoot = Child(root.transform, "ShiftTasks");
        // The kitchen has no counter yet: add a serving counter (出餐台) near the kitchen's dining side.
        Vector3 counterPos = new Vector3(26f, floorY, 15f);
        var standAsset = AssetDatabase.LoadAssetAtPath<GameObject>(StandPrefab);
        if (standAsset != null)
        {
            var stand = (GameObject)PrefabUtility.InstantiatePrefab(standAsset, root.transform);
            stand.name = "Kitchen_ServingCounter";
            stand.transform.position = counterPos;
            FitHeightOnFloor(stand, 0.9f * k, floorY);
            var saved0 = saved.TryGetValue("Kitchen_ServingCounter", out var sp) ? sp : (Pose?)null;
            if (saved0.HasValue) stand.transform.SetPositionAndRotation(saved0.Value.position, saved0.Value.rotation);
            Physics.SyncTransforms();
            counterPos = stand.transform.position;
        }
        Vector3 foodSpot = FindTableTop(kitchen, counterPos, floorY, k, root.transform, log, "廚房出餐台", true);
        Vector3 dirtySpot = FindTableTop(vip, new Vector3(31.5f, 0f, -1f), floorY, k, root.transform, log, "VIP 區桌子");
        Vector3 serveSpot = FindTableTop(seat, Top(seat), floorY, k, root.transform, log, "用餐區桌子");
        var food = MakePlate(taskRoot, "FoodPlate", foodSpot + Vector3.up * 0.05f, "餐點", true, k);
        var dirty = MakePlate(taskRoot, "DirtyPlate", dirtySpot + Vector3.up * 0.05f, "空盤", false, k);
        MakeTaskZone(taskRoot, "Task_ServeFood", new Vector3(serveSpot.x, floorY, serveSpot.z), "端菜", food, k);
        MakeTaskZone(taskRoot, "Task_ClearTable", new Vector3(foodSpot.x, floorY, foodSpot.z), "收桌", dirty, k);

        // ---------- Smoke layer ----------
        float ceilingY = floorY + eyeH * 1.4f; // no ceiling in the scene: start a bit above head height

        Bounds building = kitchen;
        foreach (var z in new[] { seat, vip, storage, bath, pay }) building.Encapsulate(z);
        var smoke = MakeSmokeLayer(root.transform, building, ceilingY - 0.15f, floorY + eyeH * 0.8f, playerCam);

        // ---------- Walkable map for evacuating customers ----------
        var navGO = Child(root.transform, "EvacNavMesh").gameObject;
        var nav = navGO.AddComponent<EvacNavMesh>();
        var navArea = building;
        navArea.SetMinMax(new Vector3(building.min.x - 3f, floorY - 1f, building.min.z - 3f),
                          new Vector3(building.max.x + 3f, floorY + eyeH * 1.5f, building.max.z + 3f));
        nav.area = navArea;
        nav.agentRadius = 0.3f * k;
        nav.agentHeight = 1.7f * k;
        nav.agentClimb = 0.3f * k;
        foreach (var npc in npcs) if (npc != null) npc.walkSpeed = 1.6f * k;

        // ---------- Crouch (C) ----------
        if (staff != null)
        {
            var crouch = staff.GetComponent<PlayerCrouch>();
            if (crouch == null) crouch = Undo.AddComponent<PlayerCrouch>(staff);
            crouch.cameraTransform = playerCam != null ? playerCam.transform : null;
            crouch.cameraDrop = Mathf.Clamp(eyeH * 0.45f, 0.4f, 2.5f);
            EditorUtility.SetDirty(crouch);
        }

        // ---------- GameManager ----------
        var gm = Child(root.transform, "GameManager").gameObject.AddComponent<GameManager>();
        gm.fireManager = fm;
        gm.player = staff != null ? staff.transform : null;
        gm.exitPoint = exit;
        gm.exitRadius = 2.5f * k;
        gm.smokeLayer = smoke;
        smoke.sinkDuration = gm.timeLimit - 20f; // smoke reaches its lowest shortly before time runs out
        gm.useShiftPhase = true;

        // ---------- HUD ----------
        BuildHUD(root.transform, gm, interaction);

        // ---------- Pocket map (M) ----------
        var labels = Child(root.transform, "MapLabels");
        Child(labels, "廚房").position = Top(kitchen);
        Child(labels, "用餐區").position = Top(seat);
        Child(labels, "VIP 區").position = new Vector3(vip.center.x, floorY, Mathf.Min(vip.center.z + 4f, kitchen.min.z - 2f));
        Child(labels, "倉庫").position = Top(storage);
        Child(labels, "廁所").position = Top(bath);
        Child(labels, "櫃檯").position = Top(pay);
        var hud = root.transform.Find("HUD");
        if (hud != null)
        {
            var mapGO = new GameObject("MiniMap", typeof(RectTransform));
            mapGO.transform.SetParent(hud, false);
            var mrt = (RectTransform)mapGO.transform;
            mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one; mrt.offsetMin = mrt.offsetMax = Vector2.zero;
            var map = mapGO.AddComponent<MiniMap>();
            map.center = new Vector3(building.center.x, floorY, building.center.z);
            map.size = Mathf.Max(building.size.x, building.size.z) + 6f;
            map.floorY = floorY;
            map.player = staff != null ? staff.transform : null;
            map.labelRoot = labels;
            string[,] pois =
            {
                { "ExitPoint", "出口" }, { "Interactables/FireAlarm", "警報器" }, { "Interactables/GasValve", "瓦斯開關" },
                { "FireExtinguisher", "滅火器" }, { "Kitchen_ServingCounter", "出餐台" },
            };
            for (int i = 0; i < pois.GetLength(0); i++)
            {
                var t = root.transform.Find(pois[i, 0]);
                if (t != null) { map.pointsOfInterest.Add(t); map.pointLabels.Add(pois[i, 1]); }
            }
        }

        int restored = RestorePoses(root.transform, saved);
        if (restored > 0) log.Add($"保留了 {restored} 個手動調整過的位置");

        // Real people instead of the red test dummy (Mixamo characters in Assets/_Team12/Characters).
        Team12NpcSkinner.ApplyAll(npcRoot, log);

        // The briefing room lives outside this root: re-link it to the new GameManager and HUD.
        var briefing = GameObject.Find(Team12BriefingRoomBuilder.RootName);
        if (briefing != null) Team12BriefingRoomBuilder.Link(briefing.transform, log);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        string msg = "火災情境已建置完成。\n\n" + (log.Count > 0 ? string.Join("\n", log) : "所有物件都找到了。");
        Debug.Log("[Team12] " + msg);
        EditorUtility.DisplayDialog("Team12", msg, "OK");
    }

    // ================= helpers =================

    static Bounds ZoneBounds(string name, List<string> log)
    {
        var go = GameObject.Find(name);
        if (go == null) { log.Add("找不到區域 " + name); return new Bounds(Vector3.zero, Vector3.one * 10f); }
        var r = go.GetComponent<Renderer>();
        return r != null ? r.bounds : new Bounds(go.transform.position, Vector3.one * 10f);
    }

    /// <summary>Uniformly rescales an object so its renderer height is targetHeight, then sets its feet on floorY.</summary>
    static void FitHeightOnFloor(GameObject go, float targetHeight, float floorY)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        if (b.size.y > 0.0001f) go.transform.localScale *= targetHeight / b.size.y;

        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        go.transform.position += Vector3.up * (floorY - b.min.y);
    }

    /// <summary>Uniformly rescales an object so its widest horizontal size is `width` metres.</summary>
    static void FitWidth(GameObject go, float width)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float w = Mathf.Max(b.size.x, b.size.z);
        if (w > 0.0001f) go.transform.localScale *= width / w;
    }

    static Vector3 Top(Bounds b) => new Vector3(b.center.x, b.max.y, b.center.z);

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static Transform HideSpot(Transform parent, string name, Vector3 pos)
    {
        var t = Child(parent, name);
        t.position = pos;
        t.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        return t;
    }

    static Material GetFlameMaterial()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Team12")) AssetDatabase.CreateFolder("Assets", "_Team12");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Team12", "Materials");

        string path = MatDir + "/Flame_Additive.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
        var def = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
        if (def != null) mat.mainTexture = def.mainTexture;
        mat.SetColor("_TintColor", new Color(1f, 0.6f, 0.25f, 0.6f));
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static FireNode MakeFireNode(Transform parent, string name, Vector3 pos, Material flameMat, float k)
    {
        var go = Child(parent, name).gameObject;
        go.transform.position = pos;
        var node = go.AddComponent<FireNode>();
        node.spreadDelay = 25f;
        node.dangerRadius = 1.8f * k;
        node.maxHeat = 1f;

        var fx = Child(go.transform, "VisualEffect").gameObject;
        fx.transform.localScale = Vector3.one * k; // the restaurant is bigger than real size

        // --- flame (Shuriken, small budget) ---
        var flameGO = Child(fx.transform, "Flame").gameObject;
        flameGO.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // emit upward
        var ps = flameGO.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.1f));
        main.maxParticles = 40;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.playOnAwake = true;

        var em = ps.emission; em.rateOverTime = 35f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.45f;

        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.05f), 0.5f), new GradientColorKey(new Color(0.5f, 0.05f, 0f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        var pr = flameGO.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = flameMat;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;

        // --- smoke (team's msVFX smoke pack, made to loop with a capped budget) ---
        ParticleSystem smoke = null;
        var smokeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SmokePrefab);
        if (smokeAsset != null)
        {
            var smokeGO = (GameObject)PrefabUtility.InstantiatePrefab(smokeAsset, fx.transform);
            smokeGO.name = "Smoke";
            smokeGO.transform.localPosition = Vector3.up * 2.0f;
            smoke = smokeGO.GetComponent<ParticleSystem>();
            if (smoke != null)
            {
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var sm = smoke.main;
                sm.loop = true;
                sm.duration = 1.5f;
                sm.maxParticles = 15;
                sm.scalingMode = ParticleSystemScalingMode.Hierarchy;
                sm.playOnAwake = true;
                sm.startSizeMultiplier *= 0.45f;                       // the pack's clouds are huge
                sm.startColor = new Color(0.22f, 0.21f, 0.2f, 0.55f);  // dark, semi-transparent smoke
                var spr = smokeGO.GetComponent<ParticleSystemRenderer>();
                if (spr != null) { spr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; spr.receiveShadows = false; }
            }
        }

        // --- distance-gated flicker light, no shadows ---
        var lightGO = Child(fx.transform, "FlickerLight").gameObject;
        lightGO.transform.localPosition = Vector3.up * 0.8f;
        var light = lightGO.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.55f, 0.2f);
        light.range = 7f * k;
        light.intensity = 1.5f;
        light.shadows = LightShadows.None;

        var vfx = fx.AddComponent<FireVisualEffect>();
        vfx.flame = ps;
        vfx.smoke = smoke;
        vfx.flickerLight = light;
        vfx.lightOnDistance = 14f * k;
        vfx.baseIntensity = 1.5f;

        node.visualEffect = vfx;
        fx.SetActive(false);
        return node;
    }


    // ---------- customers & cook ----------

    // Upgrade an existing room without rebuilding its fire scenario, HUD or hand-placed actors.
    [MenuItem("Tools/Team12/Fill Dining Booths")]
    public static void FillDiningBooths()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root = GameObject.Find(RootName)?.transform;
        var actors = root?.Find("NPCs");
        var tables = root?.Find(Team12DecorBuilder.NpcTablePropsName);
        var template = actors?.Find("NPC_Customer_1")?.GetComponent<NPCEvacuate>();
        var floor = GameObject.Find("SeatArea")?.GetComponent<Renderer>();
        if (!template || !tables || !floor) { Debug.LogWarning("Run Setup Fire Scenario first."); return; }

        var log = new List<string>();
        float k = template.walkSpeed / 1.6f; // same scale as Build
        // Every free booth seat, spread out; each missing customer takes the next seat whose table
        // nobody sits at yet (existing customers may have been moved by hand, so check their real places).
        var seats = FindCustomerSeats(200, Top(floor.bounds), floor.bounds.max.y, k);
        var missing = new List<string>();
        for (int i = 1; i <= Team12NpcSkinner.CustomerCount; i++)
            if (!actors.Find($"NPC_Customer_{i}")) missing.Add($"NPC_Customer_{i}");
        int next = 0;
        while (next < missing.Count && seats.Count > 0)
        {
            // The seat farthest from everyone already sitting, so new guests spread over the room.
            int best = -1; float bestD = -1f;
            for (int si = 0; si < seats.Count; si++)
            {
                float d = float.MaxValue;
                foreach (Transform other in actors)
                {
                    Vector3 o = other.position - seats[si].position; o.y = 0f;
                    d = Mathf.Min(d, o.magnitude);
                }
                if (d > bestD) { bestD = d; best = si; }
            }
            if (best < 0 || bestD < 2.2f * k) { log.Add($"沒有空的卡座了，少放 {missing.Count - next} 位客人"); break; }
            var p = seats[best];
            seats.RemoveAt(best);
            string name = missing[next++];
            var npc = MakeNPC(actors, name, p.position, "eating food.controller", p.rotation.eulerAngles.y, k, log);
            if (!npc) continue;
            Undo.RegisterCreatedObjectUndo(npc.gameObject, "Seat customer");
            npc.route = template.route;
            npc.walkSpeed = template.walkSpeed;
            if (!Team12NpcSkinner.DressCustomer(npc.transform, tables, log))
            {
                Undo.DestroyObjectImmediate(npc.gameObject);
                continue;
            }
            Team12DecorBuilder.ClearUnusedSettings(npc.transform, tables);
            EditorSceneManager.MarkSceneDirty(actors.gameObject.scene);
        }
        Debug.Log("[Dining] " + string.Join("\n", log));
    }

    /// <summary>Booth seats at different tables, spread over the dining areas. Returns where the
    /// customer's feet go (just in front of the seat) and the rotation facing the table.</summary>
    static List<Pose> FindCustomerSeats(int count, Vector3 diningCenter, float floorY, float k)
    {
        var booths = new List<Renderer>();
        var tables = new List<Renderer>();
        foreach (var go in SceneManagerRoots())
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                string n = r.name.StartsWith("BoothsChairsTables_") ? r.name : NamedAncestor(r.transform);
                if (n.StartsWith("BoothsChairsTables_SM_Booth")) booths.Add(r);
                else if (n.StartsWith("BoothsChairsTables_SM_Table")) tables.Add(r);
            }

        // One candidate per table: the booth nearest to it.
        var candidates = new List<(Pose pose, Renderer table)>();
        var usedTables = new HashSet<Renderer>();
        foreach (var b in booths)
        {
            Vector3 bc = b.bounds.center;
            Renderer near = null; float nd = 2.6f * k;
            foreach (var t in tables)
            {
                float d = Vector2.Distance(new Vector2(bc.x, bc.z), new Vector2(t.bounds.center.x, t.bounds.center.z));
                if (d < nd) { nd = d; near = t; }
            }
            if (near == null) continue;
            Vector3 dir = near.bounds.center - bc; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) continue;
            dir.Normalize();
            // Skip diagonal end seats: they put one knee through the adjacent bench.
            if (Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)) < 0.97f) continue;
            Vector3 ext = b.bounds.extents;
            float halfDepth = Mathf.Abs(dir.x) * ext.x + Mathf.Abs(dir.z) * ext.z;
            Vector3 feet = bc + dir * (halfDepth + 0.15f * k);
            feet.y = floorY;
            candidates.Add((new Pose(feet, Quaternion.LookRotation(dir)), near));
        }

        // Spread them out: start nearest the dining centre, then always take the one farthest
        // from those already chosen, one customer per table.
        var chosen = new List<Pose>();
        candidates.Sort((a, c) => (a.pose.position - diningCenter).sqrMagnitude.CompareTo((c.pose.position - diningCenter).sqrMagnitude));
        while (chosen.Count < count && candidates.Count > 0)
        {
            int pick = 0;
            if (chosen.Count > 0)
            {
                float bestMin = -1f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (usedTables.Contains(candidates[i].table)) continue;
                    float m = float.MaxValue;
                    foreach (var p in chosen) m = Mathf.Min(m, (candidates[i].pose.position - p.position).sqrMagnitude);
                    if (m > bestMin) { bestMin = m; pick = i; }
                }
                if (bestMin < 0f) break;
            }
            usedTables.Add(candidates[pick].table);
            chosen.Add(candidates[pick].pose);
            candidates.RemoveAt(pick);
        }
        return chosen;
    }

    /// <summary>Name of the top object of a prefab instance (e.g. "BoothsChairsTables_SM_Table (3)").</summary>
    static string NamedAncestor(Transform t)
    {
        var root = PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject);
        return root != null ? root.name : t.name;
    }

    /// <summary>A counter in front of the cook with a frying pan and a pot on it.</summary>
    static void MakeCookingCounter(Transform root, Vector3 chefFeet, Quaternion chefRot, float floorY, float k)
    {
        var standAsset = AssetDatabase.LoadAssetAtPath<GameObject>(StandPrefab);
        if (standAsset == null) return;
        var counter = (GameObject)PrefabUtility.InstantiatePrefab(standAsset, root);
        counter.name = "Kitchen_CookingCounter";
        Vector3 fwd = chefRot * Vector3.forward;
        counter.transform.SetPositionAndRotation(chefFeet + fwd * 0.75f * k, chefRot);
        FitHeightOnFloor(counter, 0.9f * k, floorY);
        Physics.SyncTransforms();

        var rs = counter.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 right = chefRot * Vector3.right;
        // Keep every prop inside the counter's top surface.
        Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);
        float halfW = Mathf.Abs(right.x) * b.extents.x + Mathf.Abs(right.z) * b.extents.z;
        float halfD = Mathf.Abs(fwd.x) * b.extents.x + Mathf.Abs(fwd.z) * b.extents.z;
        float size = Mathf.Min(halfW, halfD) * 2f;

        Prop(counter.transform, PanPrefab, "FryingPan", top - fwd * halfD * 0.35f, chefRot, Mathf.Min(0.32f * k, size * 0.55f));
        Prop(counter.transform, PotPrefab, "CookingPot", top + fwd * halfD * 0.35f + right * halfW * 0.4f, chefRot, Mathf.Min(0.28f * k, size * 0.45f));
        Prop(counter.transform, KnifePrefab, "Knife", top + fwd * halfD * 0.3f - right * halfW * 0.5f,
             chefRot * Quaternion.Euler(0f, 90f, 0f), Mathf.Min(0.25f * k, size * 0.45f));
    }

    static void Prop(Transform parent, string path, string name, Vector3 bottomCenter, Quaternion rot, float width)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.name = name;
        go.transform.SetPositionAndRotation(bottomCenter, rot);
        FitWidth(go, width);
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += Vector3.up * (bottomCenter.y - b.min.y);
        }
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
        go.transform.SetParent(parent, true);
    }

    static NPCEvacuate MakeNPC(Transform parent, string name, Vector3 pos, string controllerFile, float yaw, float npcScale, List<string> log)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(BotModel);
        if (model == null) { log.Add("找不到 NPC 模型 EEJANAIbot.fbx，略過 " + name); return null; }
        var npc = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        npc.name = name;
        npc.transform.position = pos;
        npc.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        FitHeightOnFloor(npc, 1.75f * npcScale, pos.y);

        var anim = npc.GetComponent<Animator>();
        if (anim == null) anim = npc.AddComponent<Animator>();
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimDir + controllerFile);
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        else log.Add("找不到動畫 " + controllerFile);

        // Keep the Animator writing the (frozen) pose every frame so PanicMotion has a clean base.
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var evac = npc.AddComponent<NPCEvacuate>();
        npc.AddComponent<PanicMotion>(); // procedural panic: look around, tremble, hands up, walk cycle
        return evac;
    }

    static void MakeExtinguisher(Transform parent, Vector3 pos, float k)
    {
        var ext = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ext.name = "FireExtinguisher";
        ext.transform.SetParent(parent, false);
        ext.transform.position = pos;
        ext.transform.localScale = new Vector3(0.25f, 0.3f, 0.25f) * k;

        string path = MatDir + "/Extinguisher_Red.mat";
        var red = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (red == null)
        {
            red = new Material(Shader.Find("Standard")) { color = new Color(0.8f, 0.05f, 0.05f) };
            AssetDatabase.CreateAsset(red, path);
        }
        ext.GetComponent<Renderer>().sharedMaterial = red;

        var rb = ext.AddComponent<Rigidbody>();
        rb.mass = 2f;
        var fe = ext.AddComponent<FireExtinguisher>();
        fe.itemName = "滅火器";
    }


    // ---------- position keeping ----------

    static Dictionary<string, Pose> SavePoses(Transform root)
    {
        var d = new Dictionary<string, Pose>();
        foreach (var g in PreservedGroups)
        {
            var t = root.Find(g);
            if (t == null) continue;
            foreach (var c in t.GetComponentsInChildren<Transform>(true))
                d[PathUnder(root, c)] = new Pose(c.position, c.rotation);
        }
        return d;
    }

    static int RestorePoses(Transform root, Dictionary<string, Pose> saved)
    {
        if (saved.Count == 0) return 0;
        int n = 0;
        foreach (var g in PreservedGroups)
        {
            var t = root.Find(g);
            if (t == null) continue;
            // Parents before children (GetComponentsInChildren is depth-first), so moving a parent
            // first and then the child's own saved pose gives the exact old layout.
            foreach (var c in t.GetComponentsInChildren<Transform>(true))
            {
                if (!saved.TryGetValue(PathUnder(root, c), out var p)) continue;
                if ((c.position - p.position).sqrMagnitude < 1e-6f && Quaternion.Angle(c.rotation, p.rotation) < 0.01f) continue;
                c.SetPositionAndRotation(p.position, p.rotation);
                n++;
            }
        }
        return n;
    }

    static string PathUnder(Transform root, Transform t)
    {
        string path = t.name;
        while (t.parent != null && t.parent != root) { t = t.parent; path = t.name + "/" + path; }
        return path;
    }

    // ---------- cats ----------

    static List<GameObject> FindCats()
    {
        var list = new List<GameObject>();
        foreach (var go in SceneManagerRoots())
            if (go.name.StartsWith("cat_5")) list.Add(go);
        foreach (var c in Object.FindObjectsByType<CatAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!list.Contains(c.gameObject)) list.Add(c.gameObject);
        return list;
    }

    static GameObject[] SceneManagerRoots() =>
        UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();

    static void FitBoxCollider(GameObject go)
    {
        var box = Undo.AddComponent<BoxCollider>(go);
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var s = go.transform.lossyScale;
        box.center = go.transform.InverseTransformPoint(b.center);
        box.size = new Vector3(b.size.x / Mathf.Max(0.0001f, s.x), b.size.y / Mathf.Max(0.0001f, s.y), b.size.z / Mathf.Max(0.0001f, s.z));
    }

    // ---------- surface search ----------

    static bool Ours(Transform t, Transform root) => (root != null && t.IsChildOf(root)) || t.GetComponentInParent<Rigidbody>() != null;

    /// <summary>A flat surface at table/counter height inside `zone`, as close to `prefer` as possible.</summary>
    static Vector3 FindTableTop(Bounds zone, Vector3 prefer, float floorY, float k, Transform root, List<string> log, string what, bool allowOurs = false)
    {
        var ignore = allowOurs ? null : root;
        float minH = 0.55f * k, maxH = 1.1f * k;
        float best = float.MaxValue; Vector3 found = Vector3.zero; bool ok = false;
        for (float x = zone.min.x + 0.5f; x <= zone.max.x - 0.5f; x += 0.5f)
        for (float z = zone.min.z + 0.5f; z <= zone.max.z - 0.5f; z += 0.5f)
        {
            float d = (new Vector2(x, z) - new Vector2(prefer.x, prefer.z)).sqrMagnitude;
            if (d >= best) continue;
            if (!TopAt(x, z, floorY, maxH, ignore, out float y) || y < floorY + minH) continue;
            // flat and at least ~30 cm (scaled) across, so it's a table and not a chair back
            float e = 0.15f * k; bool flat = true;
            foreach (var o in new[] { new Vector2(e, 0), new Vector2(-e, 0), new Vector2(0, e), new Vector2(0, -e) })
                if (!TopAt(x + o.x, z + o.y, floorY, maxH, ignore, out float y2) || Mathf.Abs(y2 - y) > 0.03f) { flat = false; break; }
            if (!flat) continue;
            best = d; found = new Vector3(x, y, z); ok = true;
        }
        if (!ok)
        {
            log.Add($"找不到{what}，物品先放在地上，請手動移到桌上");
            return new Vector3(prefer.x, floorY, prefer.z);
        }
        return found;
    }

    static bool TopAt(float x, float z, float floorY, float maxH, Transform root, out float y)
    {
        y = 0f;
        var origin = new Vector3(x, floorY + maxH + 0.5f, z);
        float nearest = float.MaxValue; bool hitAny = false;
        foreach (var h in Physics.RaycastAll(origin, Vector3.down, maxH + 1f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (Ours(h.transform, root) || h.normal.y < 0.9f) continue;
            if (h.distance < nearest) { nearest = h.distance; y = h.point.y; hitAny = true; }
        }
        return hitAny;
    }

    /// <summary>Open floor inside `zone` near `prefer` with room for a cat (nothing above it up to clearH).</summary>
    static Vector3 FindFreeFloor(Bounds zone, Vector3 prefer, float floorY, float radius, float clearH, Transform root)
    {
        float best = float.MaxValue; Vector3 found = new Vector3(zone.center.x, floorY, zone.center.z);
        for (float x = zone.min.x + 0.5f; x <= zone.max.x - 0.5f; x += 0.5f)
        for (float z = zone.min.z + 0.5f; z <= zone.max.z - 0.5f; z += 0.5f)
        {
            float d = (new Vector2(x, z) - new Vector2(prefer.x, prefer.z)).sqrMagnitude;
            if (d >= best) continue;
            if (!TopAt(x, z, floorY, clearH + 0.5f, root, out float y) || Mathf.Abs(y - floorY) > 0.1f) continue;
            var p = new Vector3(x, floorY, z);
            bool blocked = false;
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * (radius + 0.05f), p + Vector3.up * Mathf.Max(radius + 0.06f, clearH - radius),
                                                     radius, ~0, QueryTriggerInteraction.Ignore))
                if (!Ours(c.transform, root)) { blocked = true; break; }
            if (blocked) continue;
            best = d; found = p;
        }
        return found;
    }

    // ---------- wall-mounted things ----------

    /// <summary>Nearest wall around `from` (ignoring our own objects): point on it and its normal.</summary>
    static bool NearestWall(Vector3 from, Transform ignoreRoot, out Vector3 point, out Vector3 normal)
    {
        point = from; normal = Vector3.forward;
        float best = 12f; bool found = false;
        for (int i = 0; i < 8; i++)
        {
            var dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            foreach (var h in Physics.RaycastAll(from, dir, best, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.transform.IsChildOf(ignoreRoot) || h.distance >= best) continue;
                if (Mathf.Abs(h.normal.y) > 0.3f) continue; // not a wall
                best = h.distance; point = h.point; normal = h.normal; found = true;
            }
        }
        normal.y = 0f; normal.Normalize();
        return found;
    }

    static Material GetMat(string file, System.Func<Material> make)
    {
        string path = MatDir + "/" + file;
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = make();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Solid(string file, Color c) =>
        GetMat(file, () => new Material(Shader.Find("Standard")) { color = c });

    static Material Glow(string file, Color c) => GetMat(file, () =>
    {
        var m = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
        m.SetColor("_TintColor", c);
        return m;
    });

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void MakeFireAlarm(Transform parent, Transform root, Vector3 zoneTop, float floorY, float height, float k, List<string> log)
    {
        var go = Child(parent, "FireAlarm").gameObject;
        Vector3 probe = new Vector3(zoneTop.x, floorY + height, zoneTop.z);
        if (NearestWall(probe, root, out var p, out var nrm))
            go.transform.SetPositionAndRotation(p + nrm * 0.05f, Quaternion.LookRotation(nrm));
        else { go.transform.position = probe; log.Add("櫃檯附近找不到牆面，火災警報器先放在櫃檯中央，請手動移到牆上"); }

        var red = Solid("Alarm_Red.mat", new Color(0.85f, 0.05f, 0.05f));
        Prim(PrimitiveType.Cube, "Box", go.transform, Vector3.zero, new Vector3(0.28f, 0.28f, 0.08f), red, true);
        Prim(PrimitiveType.Cube, "Button", go.transform, new Vector3(0f, 0f, 0.05f), new Vector3(0.12f, 0.12f, 0.03f),
             Solid("Alarm_White.mat", new Color(0.95f, 0.95f, 0.92f)), false);

        var lightGO = Child(go.transform, "FlashLight").gameObject;
        lightGO.transform.localPosition = new Vector3(0f, 0.3f, 0.2f);
        var l = lightGO.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.1f, 0.05f); l.range = 6f; l.shadows = LightShadows.None;

        go.transform.localScale = Vector3.one * k;
        l.range = 6f * k;
        var alarm = go.AddComponent<FireAlarm>();
        alarm.flashLight = l;
    }

    static void MakeGasValve(Transform parent, Transform root, Vector3 kitchenTop, float floorY, float height, float k, List<string> log)
    {
        var go = Child(parent, "GasValve").gameObject;
        Vector3 probe = new Vector3(kitchenTop.x, floorY + height, kitchenTop.z);
        if (NearestWall(probe, root, out var p, out var nrm))
            go.transform.SetPositionAndRotation(p + nrm * 0.12f, Quaternion.LookRotation(nrm));
        else { go.transform.position = probe; log.Add("廚房找不到牆面，瓦斯開關先放在廚房中央，請手動移到牆上"); }

        var yellow = Solid("Valve_Yellow.mat", new Color(0.95f, 0.75f, 0.1f));
        var red = Solid("Alarm_Red.mat", new Color(0.85f, 0.05f, 0.05f));
        Prim(PrimitiveType.Cylinder, "Pipe", go.transform, new Vector3(0f, 0f, -0.06f), new Vector3(0.08f, 0.6f, 0.08f), yellow, true);

        var handle = Child(go.transform, "Handle");
        handle.localPosition = new Vector3(0f, 0f, 0.04f);
        handle.localRotation = Quaternion.Euler(90f, 0f, 0f); // local Y now points out of the wall
        Prim(PrimitiveType.Cylinder, "Wheel", handle, Vector3.zero, new Vector3(0.3f, 0.02f, 0.3f), red, true);
        Prim(PrimitiveType.Cube, "Lever", handle, new Vector3(0f, 0.03f, 0f), new Vector3(0.34f, 0.03f, 0.05f), red, false);

        go.transform.localScale = Vector3.one * k;
        var valve = go.AddComponent<GasValve>();
        valve.handle = handle;
    }

    // ---------- shift tasks ----------

    static HoldableItem MakePlate(Transform parent, string name, Vector3 pos, string label, bool withFood, float k)
    {
        GameObject go;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PlatePrefab);
        if (asset != null)
        {
            go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(0.25f, 0.012f, 0.25f);
            go.GetComponent<Renderer>().sharedMaterial = Solid("Plate_White.mat", new Color(0.95f, 0.95f, 0.92f));
        }
        go.name = name;
        go.transform.position = pos;
        FitWidth(go, 0.26f * k); // a dinner plate is about 26 cm across (scaled like the scene)

        // HoldableItem switches the ROOT collider off while carried, so use a single box
        // collider on the root (a dynamic Rigidbody can't use a concave MeshCollider anyway).
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        FitBoxCollider(go);
        var box = go.GetComponent<BoxCollider>();
        if (box != null) box.size = new Vector3(box.size.x, Mathf.Max(box.size.y, 0.03f), box.size.z);

        // Ceramic plate with a navy rim; croissants and jam on the food plate, knife, fork and crumbs on the empty one.
        Team12DecorBuilder.StylePlate(go, withFood, k);

        var rb = go.GetComponent<Rigidbody>();
        if (rb == null) rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var item = go.AddComponent<HoldableItem>();
        item.itemName = label;
        return item;
    }

    static void MakeTaskZone(Transform parent, string name, Vector3 floorPoint, string task, HoldableItem item, float k)
    {
        var go = Child(parent, name).gameObject;
        go.transform.position = floorPoint;
        var zone = go.AddComponent<TaskDropZone>();
        zone.taskName = task;
        zone.requiredItem = item;
        zone.size = new Vector3(3f * k, 2.5f * k, 3f * k);
        zone.marker = Prim(PrimitiveType.Cylinder, "Marker", go.transform, new Vector3(0f, 0.02f, 0f),
                           new Vector3(2.4f * k, 0.01f, 2.4f * k), Glow("Marker_Green.mat", new Color(0.2f, 1f, 0.35f, 0.35f)), false);
        zone.marker.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---------- smoke ----------

    static SmokeLayer MakeSmokeLayer(Transform root, Bounds building, float ceilingY, float lowestY, Camera viewer)
    {
        var go = Child(root, "SmokeLayer").gameObject;
        var layer = go.AddComponent<SmokeLayer>();
        layer.ceilingY = ceilingY;
        layer.lowestY = Mathf.Min(lowestY, ceilingY - 0.3f);
        layer.viewer = viewer;

        var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
        sheet.name = "SmokeSheet";
        Object.DestroyImmediate(sheet.GetComponent<Collider>());
        sheet.transform.SetParent(go.transform, false);
        sheet.transform.position = new Vector3(building.center.x, ceilingY, building.center.z);
        sheet.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        sheet.transform.localScale = new Vector3(building.size.x + 6f, building.size.z + 6f, 1f);
        var r = sheet.GetComponent<Renderer>();
        r.sharedMaterial = Glow("Smoke_Sheet.mat", new Color(0.12f, 0.11f, 0.11f, 0.85f));
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false; // hidden in the editor; SmokeLayer shows it when the fire starts
        layer.sheet = r;
        return layer;
    }

    static void BuildHUD(Transform root, GameManager gm, InteractionController interaction)
    {
        var canvasGO = Child(root, "HUD").gameObject;
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var ui = canvasGO.AddComponent<GameUI>();
        ui.gameManager = gm;
        ui.interaction = interaction;
        ui.objectiveText = MakeText(canvasGO.transform, "Objective", font, 34, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(1200, 60), Color.white);
        ui.checklistText = MakeText(canvasGO.transform, "Checklist", font, 28, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -100), new Vector2(700, 220), Color.white);
        ui.checklistText.verticalOverflow = VerticalWrapMode.Overflow;
        ui.noticeText = MakeText(canvasGO.transform, "Notice", font, 38, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(1200, 60), new Color(1f, 0.9f, 0.35f));
        ui.timerText = MakeText(canvasGO.transform, "Timer", font, 48, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(-40, -30), new Vector2(300, 70), new Color(1f, 0.8f, 0.3f));
        ui.promptText = MakeText(canvasGO.transform, "Prompt", font, 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(1000, 50), Color.white);
        ui.warningText = MakeText(canvasGO.transform, "HeatWarning", font, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 160), new Vector2(1000, 60), new Color(1f, 0.3f, 0.2f));
        MakeText(canvasGO.transform, "Crosshair", font, 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40), Color.white).text = "+";

        var panel = Child(canvasGO.transform, "EndPanel").gameObject;
        var img = panel.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.75f);
        var prt = img.rectTransform;
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = prt.offsetMax = Vector2.zero;
        ui.endText = MakeText(panel.transform, "EndText", font, 64, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 300), Color.white);
        ui.endPanel = panel;
        panel.SetActive(false);
    }

    static Text MakeText(Transform parent, string name, Font font, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 sizeDelta, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, 0.8f);
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        return t;
    }
}
#endif
