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
///   BathroomArea / PayArea (floor zones), cat_5 (the cat), the door prefab.
/// Safe to run again: it deletes its own previous root and rebuilds.
/// </summary>
public static class Team12ScenarioBuilder
{
    const string RootName = "Team12_FireScenario";
    const string MatDir = "Assets/_Team12/Materials";
    const string SmokePrefab = "Assets/msVFX_Free Smoke Effects Pack/Prefabs/msVFX_Stylized Smoke 1.prefab";
    const string OvenPrefab = "Assets/TMI - Kitchen/Prefabs/oven_1.prefab";
    const string BotModel = "Assets/EEJANAI_Team/Commons/Model/EEJANAIbot.fbx";
    const string AnimDir = "Assets/EEJANAI_Team/CookingAnimations/Animations/Animator/";

    [MenuItem("Tools/Team12/Setup Fire Scenario (current scene)")]
    public static void Setup()
    {
        var log = new List<string>();

        var old = GameObject.Find(RootName);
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

        // ---------- Cat ----------
        var catGO = GameObject.Find("cat_5");
        if (catGO == null) log.Add("找不到 cat_5（貓咪）");
        else
        {
            var r = catGO.GetComponent<Renderer>();
            float pivotAboveFeet = r != null ? catGO.transform.position.y - r.bounds.min.y : 0f;

            if (catGO.GetComponent<Collider>() == null) Undo.AddComponent<BoxCollider>(catGO);
            var cat = catGO.GetComponent<CatAI>();
            if (cat == null) cat = Undo.AddComponent<CatAI>(catGO);

            var hideRoot = Child(root.transform, "CatHideSpots");
            cat.hideSpots = new[]
            {
                HideSpot(hideRoot, "Hide_Bathroom", new Vector3(bath.center.x + 2f, bath.max.y + pivotAboveFeet, bath.center.z + 2f)),
                HideSpot(hideRoot, "Hide_Storage",  new Vector3(storage.center.x, storage.max.y + pivotAboveFeet, storage.center.z)),
                HideSpot(hideRoot, "Hide_VIPCorner", new Vector3(vip.min.x + 2f, vip.max.y + pivotAboveFeet, vip.min.z + 2f)),
            };
            EditorUtility.SetDirty(cat);
        }

        // ---------- NPCs ----------
        var npcRoot = Child(root.transform, "NPCs");
        MakeNPC(npcRoot, "NPC_Coworker_Cooking", new Vector3(kitchen.max.x - 3f, kitchen.max.y, kitchen.center.z + 3f), "cook using pan.controller", -90f, log);
        MakeNPC(npcRoot, "NPC_Customer_Eating", new Vector3(seat.center.x - 4f, seat.max.y, seat.center.z), "eating food.controller", 0f, log);

        // ---------- Fire extinguisher (E pick up / Q drop / hold left click) ----------
        MakeExtinguisher(root.transform, new Vector3(pay.center.x, pay.max.y + 0.35f, pay.center.z));

        // ---------- Exit ----------
        var exit = Child(root.transform, "ExitPoint");
        var door = GameObject.Find("WallsAndFloors_SM_Wall_Windows_3m_Door_11");
        if (door != null) exit.position = new Vector3(door.transform.position.x, pay.max.y, door.transform.position.z);
        else { exit.position = Top(pay); log.Add("找不到大門 prefab，出口先放在 PayArea 中央"); }

        // ---------- GameManager ----------
        var gm = Child(root.transform, "GameManager").gameObject.AddComponent<GameManager>();
        gm.fireManager = fm;
        gm.player = staff != null ? staff.transform : null;
        gm.exitPoint = exit;

        // ---------- HUD ----------
        BuildHUD(root.transform, gm, interaction);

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

    static void MakeNPC(Transform parent, string name, Vector3 pos, string controllerFile, float yaw, List<string> log)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(BotModel);
        if (model == null) { log.Add("找不到 NPC 模型 EEJANAIbot.fbx，略過 " + name); return; }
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

        npc.AddComponent<NPCEvacuate>();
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
