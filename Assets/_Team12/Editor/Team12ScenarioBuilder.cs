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
    const string PlatePrefab = "Assets/TMI - Kitchen/Prefabs/plate.prefab";
    const string AnimDir = "Assets/EEJANAI_Team/CookingAnimations/Animations/Animator/";

    // Top-level groups under the root whose children keep their hand-placed positions on rebuild.
    static readonly string[] PreservedGroups =
    {
        "FireNodes", "CatHideSpots", "NPCs", "Interactables", "ShiftTasks", "EvacRoute",
        "ExitPoint", "FireExtinguisher", "Kitchen_Oven_FireOrigin",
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

        // ---------- Fire ----------
        var flameMat = GetFlameMaterial();
        var fireRoot = Child(root.transform, "FireNodes");

        Vector3 kc = Top(kitchen);
        var n1 = MakeFireNode(fireRoot, "Fire_1_KitchenStove", kc, flameMat);
        var n2 = MakeFireNode(fireRoot, "Fire_2_KitchenWest", new Vector3(kitchen.min.x + 2.5f, kc.y, kitchen.center.z), flameMat);
        var n3 = MakeFireNode(fireRoot, "Fire_3_SeatCorner", new Vector3(seat.max.x - 3f, Top(seat).y, seat.max.z - 3f), flameMat);
        var n4 = MakeFireNode(fireRoot, "Fire_4_VIPNorth", new Vector3(vip.center.x, Top(vip).y, vip.max.z - 3f), flameMat);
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
            FitHeightOnFloor(oven, 0.95f, kc.y);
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
        var hideSpots = new[]
        {
            HideSpot(hideRoot, "HideSpot_Bathroom", new Vector3(bath.center.x + 2f, bath.max.y, bath.center.z + 2f)),
            HideSpot(hideRoot, "HideSpot_Storage",  new Vector3(storage.center.x, storage.max.y, storage.center.z)),
            HideSpot(hideRoot, "HideSpot_VIPCorner", new Vector3(vip.min.x + 2f, vip.max.y, vip.min.z + 2f)),
            HideSpot(hideRoot, "HideSpot_SeatCorner", new Vector3(seat.min.x + 2f, seat.max.y, seat.min.z + 2f)),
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
        npcs.Add(MakeNPC(npcRoot, "NPC_Coworker_Cooking", new Vector3(kitchen.max.x - 3f, kitchen.max.y, kitchen.center.z + 3f), "cook using pan.controller", -90f, log));
        npcs.Add(MakeNPC(npcRoot, "NPC_Customer_Eating", new Vector3(seat.center.x - 4f, seat.max.y, seat.center.z), "eating food.controller", 0f, log));

        // ---------- Fire extinguisher (E pick up / Q drop / hold left click) ----------
        MakeExtinguisher(root.transform, new Vector3(pay.center.x, pay.max.y + 0.35f, pay.center.z));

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
        MakeFireAlarm(interRoot, root.transform, Top(pay), pay.max.y, log);
        MakeGasValve(interRoot, root.transform, kc + Vector3.right * 1.5f, kitchen.max.y, log);

        // ---------- Shift tasks: serve food, clear a table ----------
        var taskRoot = Child(root.transform, "ShiftTasks");
        var food = MakePlate(taskRoot, "FoodPlate", kc + Vector3.right * 2.5f + Vector3.up * 1.2f, "餐點", true);
        var dirty = MakePlate(taskRoot, "DirtyPlate", Top(vip) + Vector3.up * 1.2f, "空盤", false);
        MakeTaskZone(taskRoot, "Task_ServeFood", Top(seat), "端菜", food);
        MakeTaskZone(taskRoot, "Task_ClearTable", kc + new Vector3(2.5f, 0f, -2f), "收桌", dirty);

        // ---------- Smoke layer ----------
        float floorY = pay.max.y;
        float eyeH = 1.6f;
        Camera playerCam = staff != null ? staff.GetComponentInChildren<Camera>() : null;
        if (playerCam != null && Physics.Raycast(playerCam.transform.position, Vector3.down, out RaycastHit floorHit, 5f,
                ~0, QueryTriggerInteraction.Ignore) && !floorHit.transform.IsChildOf(staff.transform))
            eyeH = Mathf.Clamp(playerCam.transform.position.y - floorHit.point.y, 1f, 2.2f);
        else if (playerCam != null)
            eyeH = Mathf.Clamp(playerCam.transform.position.y - floorY, 1f, 2.2f);

        float ceilingY = floorY + 3f;
        Vector3 probe = Top(seat) + Vector3.up * 0.5f;
        if (Physics.Raycast(probe, Vector3.up, out RaycastHit ceilHit, 10f, ~0, QueryTriggerInteraction.Ignore))
            ceilingY = ceilHit.point.y;

        Bounds building = kitchen;
        foreach (var z in new[] { seat, vip, storage, bath, pay }) building.Encapsulate(z);
        var smoke = MakeSmokeLayer(root.transform, building, ceilingY - 0.15f, floorY + eyeH * 0.8f, playerCam);

        // ---------- Crouch (C) ----------
        if (staff != null)
        {
            var crouch = staff.GetComponent<PlayerCrouch>();
            if (crouch == null) crouch = Undo.AddComponent<PlayerCrouch>(staff);
            crouch.cameraTransform = playerCam != null ? playerCam.transform : null;
            crouch.cameraDrop = Mathf.Clamp(eyeH * 0.45f, 0.4f, 0.9f);
            EditorUtility.SetDirty(crouch);
        }

        // ---------- GameManager ----------
        var gm = Child(root.transform, "GameManager").gameObject.AddComponent<GameManager>();
        gm.fireManager = fm;
        gm.player = staff != null ? staff.transform : null;
        gm.exitPoint = exit;
        gm.smokeLayer = smoke;
        gm.useShiftPhase = true;

        // ---------- HUD ----------
        BuildHUD(root.transform, gm, interaction);

        int restored = RestorePoses(root.transform, saved);
        if (restored > 0) log.Add($"保留了 {restored} 個手動調整過的位置");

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

    static FireNode MakeFireNode(Transform parent, string name, Vector3 pos, Material flameMat)
    {
        var go = Child(parent, name).gameObject;
        go.transform.position = pos;
        var node = go.AddComponent<FireNode>();
        node.spreadDelay = 25f;
        node.dangerRadius = 1.8f;
        node.maxHeat = 1f;

        var fx = Child(go.transform, "VisualEffect").gameObject;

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
        light.range = 7f;
        light.intensity = 1.5f;
        light.shadows = LightShadows.None;

        var vfx = fx.AddComponent<FireVisualEffect>();
        vfx.flame = ps;
        vfx.smoke = smoke;
        vfx.flickerLight = light;
        vfx.lightOnDistance = 14f;
        vfx.baseIntensity = 1.5f;

        node.visualEffect = vfx;
        fx.SetActive(false);
        return node;
    }

    static NPCEvacuate MakeNPC(Transform parent, string name, Vector3 pos, string controllerFile, float yaw, List<string> log)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(BotModel);
        if (model == null) { log.Add("找不到 NPC 模型 EEJANAIbot.fbx，略過 " + name); return null; }
        var npc = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        npc.name = name;
        npc.transform.position = pos;
        npc.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        FitHeightOnFloor(npc, 1.75f, pos.y);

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

    static void MakeExtinguisher(Transform parent, Vector3 pos)
    {
        var ext = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ext.name = "FireExtinguisher";
        ext.transform.SetParent(parent, false);
        ext.transform.position = pos;
        ext.transform.localScale = new Vector3(0.25f, 0.3f, 0.25f);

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

    static void MakeFireAlarm(Transform parent, Transform root, Vector3 zoneTop, float floorY, List<string> log)
    {
        var go = Child(parent, "FireAlarm").gameObject;
        Vector3 probe = new Vector3(zoneTop.x, floorY + 1.4f, zoneTop.z);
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

        var alarm = go.AddComponent<FireAlarm>();
        alarm.flashLight = l;
    }

    static void MakeGasValve(Transform parent, Transform root, Vector3 kitchenTop, float floorY, List<string> log)
    {
        var go = Child(parent, "GasValve").gameObject;
        Vector3 probe = new Vector3(kitchenTop.x, floorY + 1.2f, kitchenTop.z);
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

        var valve = go.AddComponent<GasValve>();
        valve.handle = handle;
    }

    // ---------- shift tasks ----------

    static HoldableItem MakePlate(Transform parent, string name, Vector3 pos, string label, bool withFood)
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

        // HoldableItem switches the ROOT collider off while carried, so use a single box
        // collider on the root (a dynamic Rigidbody can't use a concave MeshCollider anyway).
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        FitBoxCollider(go);
        var box = go.GetComponent<BoxCollider>();
        if (box != null) box.size = new Vector3(box.size.x, Mathf.Max(box.size.y, 0.03f), box.size.z);

        if (withFood)
        {
            var food = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            food.name = "Food";
            Object.DestroyImmediate(food.GetComponent<Collider>());
            food.GetComponent<Renderer>().sharedMaterial = Solid("Food_Orange.mat", new Color(0.9f, 0.45f, 0.1f));
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(pos, Vector3.one * 0.25f);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            food.transform.position = new Vector3(b.center.x, b.max.y + 0.03f, b.center.z);
            food.transform.localScale = new Vector3(b.size.x * 0.5f, 0.06f, b.size.z * 0.5f);
            food.transform.SetParent(go.transform, true);
        }

        var rb = go.GetComponent<Rigidbody>();
        if (rb == null) rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var item = go.AddComponent<HoldableItem>();
        item.itemName = label;
        return item;
    }

    static void MakeTaskZone(Transform parent, string name, Vector3 floorPoint, string task, HoldableItem item)
    {
        var go = Child(parent, name).gameObject;
        go.transform.position = floorPoint;
        var zone = go.AddComponent<TaskDropZone>();
        zone.taskName = task;
        zone.requiredItem = item;
        zone.size = new Vector3(3f, 2.5f, 3f);
        zone.marker = Prim(PrimitiveType.Cylinder, "Marker", go.transform, new Vector3(0f, 0.02f, 0f),
                           new Vector3(2.4f, 0.01f, 2.4f), Glow("Marker_Green.mat", new Color(0.2f, 1f, 0.35f, 0.35f)), false);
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
