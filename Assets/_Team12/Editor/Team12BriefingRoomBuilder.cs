#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Team12 > Build Briefing Room (開場準備室)
///
/// Builds the room the player starts in, away from the restaurant: wall boards with the
/// mission briefing, game flow, controls and tips, and a green "開始訓練" door. Pressing E
/// at the door fades the screen and moves the player to the restaurant, where the shift starts.
/// Also adds an H help overlay, the fade and "R to restart" to the existing HUD.
///
/// Run "Setup Fire Scenario" first (this needs its GameManager and HUD). Safe to run again:
/// the room is rebuilt, but a hand-moved RestaurantSpawn keeps its position.
/// Re-running "Setup Fire Scenario" later re-links the room automatically.
/// </summary>
public static class Team12BriefingRoomBuilder
{
    public const string RootName = "Team12_BriefingRoom";
    const string ScenarioRootName = "Team12_FireScenario";
    const string MatDir = "Assets/_Team12/Materials";
    const float CanvasUnit = 0.002f; // metres (real-world size) per canvas unit on the wall boards

    // Room size in real-world metres (multiplied by the scene scale k).
    const float RoomW = 10f, RoomD = 11f, RoomH = 4.2f;
    const string LampPrefab = "Assets/LeartesStudios/CoffeeShopInterior/HDRP/Prefabs/SM_CeilingLamp_14.prefab";
    const string PlantPrefab = "Assets/LeartesStudios/CoffeeShopInterior/HDRP/Prefabs/SM_PlantPot_74.prefab";
    const string CatPrefab = "Assets/Realistic Cat Demo/Prefabs/Built-in/HD/Cat_05.prefab";

    static readonly Color Ink = new Color(0.08f, 0.1f, 0.14f, 0.96f);
    static readonly Color FireRed = new Color(0.82f, 0.16f, 0.1f);
    static readonly Color SafeGreen = new Color(0.12f, 0.62f, 0.3f);
    static readonly Color Amber = new Color(0.95f, 0.62f, 0.12f);
    static readonly Color SkyBlue = new Color(0.2f, 0.5f, 0.85f);

    [MenuItem("Tools/Team12/Build Briefing Room (開場準備室)")]
    public static void BuildMenu()
    {
        var log = new List<string>();
        if (GameObject.Find(ScenarioRootName) == null)
        {
            EditorUtility.DisplayDialog("Team12", "請先執行 Tools → Team12 → Setup Fire Scenario (current scene)，再建立準備室。", "OK");
            return;
        }
        var room = Build(log);
        if (room == null) { EditorUtility.DisplayDialog("Team12", string.Join("\n", log), "OK"); return; }
        Link(room, log);
        EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
        Selection.activeGameObject = room.gameObject;

        string msg = "開場準備室已建立。按 Play 會先出現在準備室，走到綠色的門前按 E 進入餐廳。\n\n" + string.Join("\n", log);
        Debug.Log("[Team12] " + msg);
        EditorUtility.DisplayDialog("Team12", msg, "OK");
    }

    // ======================= room =======================

    static Transform Build(List<string> log)
    {
        var staff = GameObject.Find("Staff");
        if (staff == null) { log.Add("找不到 Staff（玩家），無法建立準備室"); return null; }
        var cam = staff.GetComponentInChildren<Camera>();
        var col = staff.GetComponent<Collider>();
        Physics.SyncTransforms();

        // Same scene-scale measurement as the fire scenario tool.
        float feetToCenter = col != null ? staff.transform.position.y - col.bounds.min.y : 0.5f;
        float eyeH = cam != null && col != null ? cam.transform.position.y - col.bounds.min.y : 1.6f;
        float k = Mathf.Clamp(eyeH / 1.6f, 0.6f, 3f);

        var pay = GameObject.Find("PayArea");
        Vector3 anchor = pay != null && pay.TryGetComponent<Renderer>(out var pr)
            ? new Vector3(pr.bounds.center.x, pr.bounds.max.y, pr.bounds.center.z)
            : new Vector3(staff.transform.position.x, staff.transform.position.y - feetToCenter, staff.transform.position.z);

        // Keep a hand-moved restaurant spawn; otherwise use where Staff stands in the scene now.
        var old = GameObject.Find(RootName);
        Pose? oldSpawn = null;
        if (old != null)
        {
            var s = old.transform.Find("RestaurantSpawn");
            if (s != null) oldSpawn = new Pose(s.position, s.rotation);
            Undo.DestroyObjectImmediate(old);
        }

        var root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Team12 Briefing Room");
        // Far to the side of the restaurant, at the same floor height. Nothing else is out there,
        // and the pocket map / smoke / nav mesh only cover the restaurant.
        root.position = anchor + new Vector3(-200f, 0f, 0f);

        var restSpawn = Child(root, "RestaurantSpawn");
        if (oldSpawn.HasValue) restSpawn.SetPositionAndRotation(oldSpawn.Value.position, oldSpawn.Value.rotation);
        else restSpawn.SetPositionAndRotation(staff.transform.position, Quaternion.Euler(0f, staff.transform.eulerAngles.y, 0f));

        float W = RoomW * k, D = RoomD * k, H = RoomH * k, t = 0.2f * k;

        // ---- materials: warm cat-café palette (cream walls, walnut, brass, emerald, burgundy velvet) ----
        var wallMat   = Solid("Briefing_Wall.mat",    new Color(0.93f, 0.89f, 0.80f), 0f, 0.12f);
        var floorMat  = Solid("Briefing_Floor.mat",   new Color(0.45f, 0.29f, 0.18f), 0f, 0.38f);
        var ceilMat   = Solid("Briefing_Ceiling.mat", new Color(0.13f, 0.14f, 0.18f), 0f, 0.1f);
        var walnutMat = Solid("Briefing_Walnut.mat",  new Color(0.21f, 0.12f, 0.07f), 0f, 0.45f);
        var brassMat  = Solid("Briefing_Brass.mat",   new Color(0.86f, 0.66f, 0.32f), 0.75f, 0.72f);
        var emeraldMat= Solid("Briefing_Green.mat",   new Color(0.04f, 0.30f, 0.21f), 0.1f, 0.78f);
        var emerald2  = Solid("Briefing_Green2.mat",  new Color(0.03f, 0.23f, 0.16f), 0.1f, 0.7f);
        var velvetMat = Solid("Briefing_Velvet.mat",  new Color(0.42f, 0.06f, 0.11f), 0f, 0.08f);
        var pinkMat   = Solid("Briefing_EarPink.mat", new Color(0.86f, 0.55f, 0.58f), 0f, 0.2f);
        var redMat    = Solid("Briefing_Red.mat",     FireRed, 0f, 0.5f);
        var darkMat   = Solid("Briefing_Dark.mat",    new Color(0.14f, 0.15f, 0.17f), 0.3f, 0.5f);
        var coveMat   = Glowing("Briefing_Cove.mat",  new Color(1f, 0.78f, 0.52f), 1.6f);
        var pawMat    = Glowing("Briefing_Paw.mat",   new Color(0.95f, 0.68f, 0.3f), 0.9f);

        // ---- shell ----
        var shell = Child(root, "Room");
        Prim(PrimitiveType.Cube, "Floor", shell, new Vector3(0f, -t * 0.5f, 0f), new Vector3(W + 2 * t, t, D + 2 * t), floorMat, true);
        Prim(PrimitiveType.Cube, "Ceiling", shell, new Vector3(0f, H + t * 0.5f, 0f), new Vector3(W + 2 * t, t, D + 2 * t), ceilMat, true);
        Prim(PrimitiveType.Cube, "Wall_South", shell, new Vector3(0f, H * 0.5f, -D * 0.5f - t * 0.5f), new Vector3(W + 2 * t, H, t), wallMat, true);
        Prim(PrimitiveType.Cube, "Wall_West", shell, new Vector3(-W * 0.5f - t * 0.5f, H * 0.5f, 0f), new Vector3(t, H, D), wallMat, true);
        Prim(PrimitiveType.Cube, "Wall_East", shell, new Vector3(W * 0.5f + t * 0.5f, H * 0.5f, 0f), new Vector3(t, H, D), wallMat, true);

        // North wall with an opening for the start door.
        float doorW = 1.8f * k, doorH = 2.7f * k;
        float sideW = (W - doorW) * 0.5f;
        float nz = D * 0.5f + t * 0.5f;
        Prim(PrimitiveType.Cube, "Wall_North_L", shell, new Vector3(-(doorW + sideW) * 0.5f, H * 0.5f, nz), new Vector3(sideW + t, H, t), wallMat, true);
        Prim(PrimitiveType.Cube, "Wall_North_R", shell, new Vector3((doorW + sideW) * 0.5f, H * 0.5f, nz), new Vector3(sideW + t, H, t), wallMat, true);
        Prim(PrimitiveType.Cube, "Wall_North_Top", shell, new Vector3(0f, (H + doorH) * 0.5f, nz), new Vector3(doorW, H - doorH, t), wallMat, true);

        // Walnut wainscoting with a brass rail, all round the room (north wall: either side of the door).
        float wh = 1.15f * k, wd = 0.04f * k, rh = 0.05f * k, rd = 0.06f * k;
        void Wainscot(string n, Vector3 center, Vector3 along, float len)
        {
            bool alongX = Mathf.Abs(along.x) > 0.5f;
            Vector3 size = alongX ? new Vector3(len, wh, wd) : new Vector3(wd, wh, len);
            Vector3 rail = alongX ? new Vector3(len, rh, rd) : new Vector3(rd, rh, len);
            Prim(PrimitiveType.Cube, "Wainscot_" + n, shell, center + Vector3.up * (wh * 0.5f), size, walnutMat, false);
            Prim(PrimitiveType.Cube, "Rail_" + n, shell, center + Vector3.up * (wh + rh * 0.5f), rail, brassMat, false);
        }
        Wainscot("South", new Vector3(0f, 0f, -D * 0.5f + wd * 0.5f), Vector3.right, W);
        Wainscot("West", new Vector3(-W * 0.5f + wd * 0.5f, 0f, 0f), Vector3.forward, D);
        Wainscot("East", new Vector3(W * 0.5f - wd * 0.5f, 0f, 0f), Vector3.forward, D);
        Wainscot("North_L", new Vector3(-(doorW + sideW) * 0.5f, 0f, D * 0.5f - wd * 0.5f), Vector3.right, sideW);
        Wainscot("North_R", new Vector3((doorW + sideW) * 0.5f, 0f, D * 0.5f - wd * 0.5f), Vector3.right, sideW);

        // Glowing cove strips along the ceiling edges + a brass crown line.
        float ci = 0.1f * k, cs = 0.05f * k;
        Prim(PrimitiveType.Cube, "Cove_S", shell, new Vector3(0f, H - cs, -D * 0.5f + ci), new Vector3(W - 2 * ci, cs, cs), coveMat, false);
        Prim(PrimitiveType.Cube, "Cove_N", shell, new Vector3(0f, H - cs, D * 0.5f - ci), new Vector3(W - 2 * ci, cs, cs), coveMat, false);
        Prim(PrimitiveType.Cube, "Cove_W", shell, new Vector3(-W * 0.5f + ci, H - cs, 0f), new Vector3(cs, cs, D - 2 * ci), coveMat, false);
        Prim(PrimitiveType.Cube, "Cove_E", shell, new Vector3(W * 0.5f - ci, H - cs, 0f), new Vector3(cs, cs, D - 2 * ci), coveMat, false);

        // Round burgundy rug with a brass rim in front of the door.
        float rugR = 2.1f * k, rugZ = D * 0.5f - 2.3f * k;
        Prim(PrimitiveType.Cylinder, "Rug_Rim", shell, new Vector3(0f, 0.003f * k, rugZ), new Vector3(rugR * 2f + 0.16f * k, 0.003f * k, rugR * 2f + 0.16f * k), brassMat, false);
        Prim(PrimitiveType.Cylinder, "Rug", shell, new Vector3(0f, 0.007f * k, rugZ), new Vector3(rugR * 2f, 0.004f * k, rugR * 2f), velvetMat, false);
        Paw(shell, "Rug_Paw", new Vector3(0f, 0.016f * k, rugZ), Quaternion.identity, 1.6f * k, pawMat);

        // Glowing paw prints leading from the spawn point to the door.
        float spawnZ = -D * 0.5f + 1.8f * k;
        var steps = Child(shell, "PawTrail");
        int stepCount = 0;
        for (float z = spawnZ + 0.9f * k; z < rugZ - rugR - 0.2f * k; z += 0.7f * k, stepCount++)
        {
            float x = (stepCount % 2 == 0 ? -0.16f : 0.16f) * k;
            Paw(steps, $"Paw_{stepCount + 1}", new Vector3(x, 0.006f * k, z), Quaternion.Euler(0f, stepCount % 2 == 0 ? -8f : 8f, 0f), 0.32f * k, pawMat);
        }

        // Pendant lamps (from the restaurant asset pack) with warm light, no shadows.
        var lampAsset = AssetDatabase.LoadAssetAtPath<GameObject>(LampPrefab);
        float[] lampZ = { -0.3f * D, 0f, 0.28f * D };
        for (int i = 0; i < lampZ.Length; i++)
        {
            float lampBottom = H - 0.9f * k;
            if (lampAsset != null)
            {
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampAsset, shell);
                lamp.name = $"Pendant_{i + 1}";
                lamp.transform.localPosition = new Vector3(0f, 0f, lampZ[i]);
                lamp.transform.localRotation = Quaternion.identity;
                lampBottom = HangFromCeiling(lamp, 0.9f * k, root.position.y + H) - root.position.y;
                foreach (var c in lamp.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }
            else Prim(PrimitiveType.Sphere, $"Pendant_{i + 1}", shell, new Vector3(0f, lampBottom, lampZ[i]), Vector3.one * 0.3f * k, coveMat, false);
            var l = Child(shell, $"Light_{i + 1}").gameObject.AddComponent<Light>();
            l.transform.localPosition = new Vector3(0f, lampBottom - 0.15f * k, lampZ[i]);
            l.type = LightType.Point;
            l.range = 7.5f * k;
            l.intensity = 1.25f;
            l.color = new Color(1f, 0.84f, 0.64f);
            l.shadows = LightShadows.None;
        }

        // Plants in the corners.
        var plantAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlantPrefab);
        if (plantAsset != null)
        {
            Vector3[] corners = { new Vector3(-W * 0.5f + 0.5f * k, 0f, -D * 0.5f + 0.5f * k), new Vector3(W * 0.5f - 0.5f * k, 0f, -D * 0.5f + 0.5f * k) };
            for (int i = 0; i < corners.Length; i++)
            {
                var plant = (GameObject)PrefabUtility.InstantiatePrefab(plantAsset, shell);
                plant.name = $"Plant_{i + 1}";
                plant.transform.localPosition = corners[i];
                plant.transform.localRotation = Quaternion.Euler(0f, i * 70f, 0f);
                FitHeightOnFloor(plant, 1.3f * k, root.position.y);
            }
        }

        // A large brass paw emblem with two warm sconces on the back wall.
        Paw(shell, "Wall_Paw", new Vector3(0f, 2.3f * k, -D * 0.5f + 0.03f * k), Quaternion.Euler(-90f, 0f, 0f), 1.5f * k, brassMat);
        foreach (float sx in new[] { -1.6f * k, 1.6f * k })
        {
            Prim(PrimitiveType.Cube, "Sconce_Plate", shell, new Vector3(sx, 2.3f * k, -D * 0.5f + 0.02f * k), new Vector3(0.14f * k, 0.32f * k, 0.03f * k), brassMat, false);
            Prim(PrimitiveType.Cylinder, "Sconce_Glow", shell, new Vector3(sx, 2.42f * k, -D * 0.5f + 0.1f * k), new Vector3(0.12f * k, 0.09f * k, 0.12f * k), coveMat, false);
        }

        // Real-time reflections once at start so the brass and lacquer look shiny.
        var probe = Child(shell, "ReflectionProbe").gameObject.AddComponent<ReflectionProbe>();
        probe.transform.localPosition = new Vector3(0f, H * 0.5f, 0f);
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
        probe.size = new Vector3(W, H, D);
        probe.boxProjection = true;
        probe.resolution = 128;

        // ---- start door: emerald lacquer, brass frame, cat ears on top ----
        var door = Child(root, "StartDoor");
        door.localPosition = new Vector3(0f, 0f, D * 0.5f);
        float ft = 0.14f * k, fd = t + 0.08f * k, fz = -0.03f * k;
        Prim(PrimitiveType.Cube, "Frame_L", door, new Vector3(-doorW * 0.5f + ft * 0.5f, doorH * 0.5f, fz), new Vector3(ft, doorH, fd), brassMat, true);
        Prim(PrimitiveType.Cube, "Frame_R", door, new Vector3(doorW * 0.5f - ft * 0.5f, doorH * 0.5f, fz), new Vector3(ft, doorH, fd), brassMat, true);
        Prim(PrimitiveType.Cube, "Frame_Top", door, new Vector3(0f, doorH - ft * 0.5f, fz), new Vector3(doorW, ft, fd), brassMat, true);
        // Cat ears: squares turned 45 degrees, their lower half hidden in the top of the frame.
        float earS = 0.4f * k, earX = doorW * 0.5f - 0.32f * k, earY = doorH + 0.16f * k, earZ = -0.09f * k;
        foreach (float sx in new[] { -1f, 1f })
        {
            var ear = Prim(PrimitiveType.Cube, "Ear", door, new Vector3(sx * earX, earY, earZ), new Vector3(earS, earS, 0.12f * k), brassMat, false);
            ear.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var inner = Prim(PrimitiveType.Cube, "EarInner", door, new Vector3(sx * earX, earY - 0.03f * k, earZ - 0.065f * k), new Vector3(earS * 0.55f, earS * 0.55f, 0.01f * k), pinkMat, false);
            inner.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        float pw = doorW - 2 * ft, ph = doorH - ft;
        var panel = Prim(PrimitiveType.Cube, "DoorPanel", door, new Vector3(0f, ph * 0.5f, 0f), new Vector3(pw, ph, 0.08f * k), emeraldMat, true);
        var startDoor = panel.AddComponent<BriefingStartDoor>();
        // Raised inset panels, brass paw emblem and handle.
        Prim(PrimitiveType.Cube, "Inset_Top", door, new Vector3(0f, ph * 0.72f, -0.045f * k), new Vector3(pw * 0.74f, ph * 0.38f, 0.01f * k), emerald2, false);
        Prim(PrimitiveType.Cube, "Inset_Bottom", door, new Vector3(0f, ph * 0.24f, -0.045f * k), new Vector3(pw * 0.74f, ph * 0.3f, 0.01f * k), emerald2, false);
        Paw(door, "Door_Paw", new Vector3(0f, ph * 0.74f, -0.055f * k), Quaternion.Euler(-90f, 0f, 0f), 0.55f * k, brassMat);
        Prim(PrimitiveType.Cylinder, "Handle", door, new Vector3(pw * 0.38f, ph * 0.47f, -0.07f * k), new Vector3(0.045f * k, 0.09f * k, 0.045f * k), brassMat, false)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        var glow = Child(door, "DoorGlow").gameObject.AddComponent<Light>();
        glow.transform.localPosition = new Vector3(0f, doorH * 0.85f, -1.0f * k);
        glow.type = LightType.Point;
        glow.range = 4f * k;
        glow.intensity = 1.4f;
        glow.color = new Color(1f, 0.85f, 0.55f);
        glow.shadows = LightShadows.None;
        startDoor.glow = glow;

        var doorSign = Canvas3D(door, "DoorSign", new Vector3(0f, ph * 0.43f, -0.06f * k), 0f, pw * 0.74f, 0.55f * k, k);
        Label(doorSign, "開始訓練", 96, FontStyle.Bold, new Color(1f, 0.85f, 0.5f), TextAnchor.MiddleCenter, new Vector2(0f, 0.4f), new Vector2(1f, 1f));
        Label(doorSign, "按 E 進入餐廳", 44, FontStyle.Normal, new Color(0.85f, 0.95f, 0.88f), TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0.4f));

        // ---- the two cats you'll rescue, sitting on velvet cushions either side of the door ----
        var catAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CatPrefab);
        float plinthH = 0.55f * k, plinthW = 0.6f * k;
        foreach (float sx in new[] { -1f, 1f })
        {
            var p = Child(root, sx < 0 ? "CatPlinth_L" : "CatPlinth_R");
            p.localPosition = new Vector3(sx * (doorW * 0.5f + 0.55f * k), 0f, D * 0.5f - 0.65f * k);
            Prim(PrimitiveType.Cube, "Plinth", p, new Vector3(0f, plinthH * 0.5f, 0f), new Vector3(plinthW, plinthH, plinthW), walnutMat, true);
            Prim(PrimitiveType.Cube, "Trim", p, new Vector3(0f, plinthH - 0.02f * k, 0f), new Vector3(plinthW + 0.04f * k, 0.04f * k, plinthW + 0.04f * k), brassMat, false);
            Prim(PrimitiveType.Cylinder, "Cushion", p, new Vector3(0f, plinthH + 0.05f * k, 0f), new Vector3(plinthW * 0.92f, 0.05f * k, plinthW * 0.92f), velvetMat, false);
            if (catAsset == null) continue;
            var cat = (GameObject)PrefabUtility.InstantiatePrefab(catAsset, p);
            cat.name = "DisplayCat";
            cat.transform.localPosition = Vector3.zero;
            // Face the player's start point, turned slightly towards the walkway.
            Vector3 toSpawn = new Vector3(0f, 0f, spawnZ) - p.localPosition; toSpawn.y = 0f;
            cat.transform.localRotation = Quaternion.LookRotation(toSpawn.normalized);
            FitWidth(cat, 0.62f * k);
            FitHeightOnFloor(cat, -1f, root.position.y + plinthH + 0.1f * k);
            foreach (var c in cat.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            cat.AddComponent<BriefingCat>();
        }

        // ---- title above the door ----
        var title = Canvas3D(root, "Title", new Vector3(0f, H - 0.55f * k, D * 0.5f - 0.03f * k), 0f, W - 0.6f * k, 0.8f * k, k);
        Label(title, "餐廳火災應變訓練", 120, FontStyle.Bold, new Color(0.62f, 0.13f, 0.1f), TextAnchor.MiddleCenter, new Vector2(0f, 0.36f), new Vector2(1f, 1f));
        Label(title, "Find the Grumpy Cat in the Restaurant Fire", 50, FontStyle.Italic, new Color(0.45f, 0.33f, 0.18f), TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0.36f));

        // ---- boards ----
        float boardY = 1.8f * k, boardOff = 0.07f * k;
        float frontW = 3.0f * k;
        float sideX = W * 0.5f - 0.3f * k - frontW * 0.5f;

        Board(root, "Board_Briefing", new Vector3(-sideX, boardY, D * 0.5f - boardOff), 0f, frontW, 2.1f * k, k,
              FireRed, "任務簡報", 46,
              "你是這間餐廳的員工。今天照常營業，\n" +
              "店裡有客人在用餐，店長養的兩隻貓\n" +
              "也在店裡走來走去。\n\n" +
              "營業到一半，<color=#FF7A5C><b>廚房會突然起火</b></color>。\n" +
              "請做出正確的火災應變：通報、關瓦斯、\n" +
              "疏散客人，最後把嚇得躲起來的\n" +
              "<color=#FFD36B><b>兩隻貓咪</b></color>救出餐廳。\n\n" +
              "起火後限時 <b>150 秒</b>，冷靜行動！");

        Board(root, "Board_Tips", new Vector3(sideX, boardY, D * 0.5f - boardOff), 0f, frontW, 2.1f * k, k,
              Amber, "注意事項", 46,
              "• 準心（畫面中央的 +）對準物品，\n   靠近一點才會出現按鍵提示\n" +
              "• 濃煙會從天花板慢慢往下降，\n   <b>頭在煙裡會受傷 → 按住 C 蹲低</b>\n" +
              "• 太靠近火焰也會受傷\n" +
              "• 抱貓需要兩隻手，會先放下手上的東西\n" +
              "• 迷路時按 M 看地圖\n" +
              "• <color=#FF7A5C>失敗：超過時限，或熱度累積滿</color>");

        Board(root, "Board_Flow", new Vector3(-W * 0.5f + boardOff, 2.0f * k, 0.4f * k), -90f, 6.2f * k, 3.1f * k, k,
              SkyBlue, "遊戲流程", 50,
              "<color=#7FB8FF><b>第一階段　營業（60 秒）</b></color>\n" +
              "   1. 廚房出餐台的<b>餐點</b> → 送到<b>用餐區</b>的桌上\n" +
              "   2. VIP 區的<b>空盤</b> → 收回廚房出餐台\n" +
              "   地上的<color=#6BE38C>綠色標記</color>就是要放的位置。完成兩項，或 60 秒後就會起火。\n\n" +
              "<color=#FF7A5C><b>第二階段　火災（限時 150 秒）</b></color>\n" +
              "   1. 到<b>櫃檯</b>按下<b>火災警報</b>　<color=#FFD36B>← 一定要先做！按了客人才會開始逃生</color>\n" +
              "   2. 到<b>廚房</b>關閉<b>瓦斯總開關</b>\n" +
              "   3. 火還小時可以拿<b>滅火器</b>撲滅；燃燒點 3 個以上就放棄，立即疏散\n" +
              "   4. 找到<b>兩隻躲起來的貓咪</b>，一次抱一隻，走到<b>大門</b>就算救出\n\n" +
              "<color=#6BE38C><b>過關條件</b></color>　貓咪全部救出 ＋ 客人全部離開 ＋ 你站在大門\n" +
              "畫面左上角會有檢查清單，隨時告訴你還差哪一步。");

        ControlsBoard(root, new Vector3(W * 0.5f - boardOff, 2.0f * k, 0.4f * k), 90f, 5.2f * k, 3.1f * k, k);

        // A display extinguisher next to the tips board (decoration only).
        var ext = Child(root, "Display_Extinguisher");
        ext.localPosition = new Vector3(W * 0.5f - 0.4f * k, 0f, D * 0.5f - 0.4f * k);
        Prim(PrimitiveType.Cylinder, "Body", ext, new Vector3(0f, 0.3f * k, 0f), new Vector3(0.22f * k, 0.3f * k, 0.22f * k), redMat, true);
        Prim(PrimitiveType.Cylinder, "Head", ext, new Vector3(0f, 0.65f * k, 0f), new Vector3(0.08f * k, 0.05f * k, 0.08f * k), darkMat, false);
        Prim(PrimitiveType.Cube, "Handle", ext, new Vector3(0.06f * k, 0.71f * k, 0f), new Vector3(0.16f * k, 0.03f * k, 0.04f * k), darkMat, false);

        // ---- player spawn: back of the room, facing the door ----
        var spawn = Child(root, "BriefingSpawn");
        spawn.localPosition = new Vector3(0f, feetToCenter + 0.05f * k, spawnZ);
        spawn.localRotation = Quaternion.identity;

        log.Add($"準備室位置：餐廳旁 200 m 處（場景比例 {k:0.0} 倍）");
        log.Add("進入餐廳的位置：RestaurantSpawn（可在 Scene 視窗拖動，重建時會保留）");
        return root;
    }

    static void ControlsBoard(Transform root, Vector3 localPos, float yaw, float w, float h, float k)
    {
        var body = Board(root, "Board_Controls", localPos, yaw, w, h, k, SafeGreen, "操作按鍵", 44, "");
        string[,] rows =
        {
            { "W A S D", "移動" },
            { "滑鼠", "轉動視角" },
            { "Space", "跳躍" },
            { "E", "撿起 / 互動（按警報、關瓦斯、抱貓、開門）" },
            { "Q", "放下手上的東西 / 把貓咪放下" },
            { "滑鼠左鍵", "按住：使用物品（噴滅火器）" },
            { "C", "按住：蹲下，躲在濃煙下方（移動變慢）" },
            { "M", "開關地圖（進入餐廳後）" },
            { "H", "遊戲中隨時再看一次操作說明" },
            { "Esc", "放開滑鼠游標" },
        };
        int n = rows.GetLength(0);
        for (int i = 0; i < n; i++)
        {
            float top = 1f - (float)i / n, bottom = 1f - (float)(i + 1) / n;
            // Key cap: a dark rounded-looking box with the key name on top of it.
            var cell = Rect($"Key_{i + 1}", body);
            cell.anchorMin = new Vector2(0f, bottom); cell.anchorMax = new Vector2(0.27f, top);
            cell.offsetMin = cell.offsetMax = Vector2.zero;
            var cap = Rect("Cap", cell);
            cap.anchorMin = new Vector2(0.04f, 0.1f); cap.anchorMax = new Vector2(0.96f, 0.9f);
            cap.offsetMin = cap.offsetMax = Vector2.zero;
            var capImg = cap.gameObject.AddComponent<Image>();
            capImg.color = new Color(0.22f, 0.27f, 0.34f);
            capImg.raycastTarget = false;
            Label(cell, rows[i, 0], 46, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            Label(body, rows[i, 1], 44, FontStyle.Normal, new Color(0.9f, 0.92f, 0.95f), TextAnchor.MiddleLeft, new Vector2(0.31f, bottom), new Vector2(1f, top));
        }
    }

    /// <summary>A wall board: dark panel, coloured header with the title, body text. Returns the body area.</summary>
    static RectTransform Board(Transform parent, string name, Vector3 localPos, float yaw, float w, float h, float k,
                               Color accent, string title, int bodySize, string body)
    {
        // Brass frame just behind the board (the board faces along +z of its rotation).
        var rot = Quaternion.Euler(0f, yaw, 0f);
        var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frame.name = name + "_Frame";
        frame.transform.SetParent(parent, false);
        frame.transform.localPosition = localPos + rot * Vector3.forward * (0.015f * k);
        frame.transform.localRotation = rot;
        frame.transform.localScale = new Vector3(w + 0.12f * k, h + 0.12f * k, 0.02f * k);
        frame.GetComponent<Renderer>().sharedMaterial = Solid("Briefing_Brass.mat", new Color(0.86f, 0.66f, 0.32f), 0.75f, 0.72f);
        Object.DestroyImmediate(frame.GetComponent<Collider>());

        var canvas = Canvas3D(parent, name, localPos, yaw, w, h, k);
        var bg = canvas.gameObject.AddComponent<Image>();
        bg.color = Ink;
        bg.raycastTarget = false;

        float headerH = 0.3f * k / (CanvasUnit * k);
        var header = Rect("Header", canvas);
        header.anchorMin = new Vector2(0f, 1f); header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(0f, headerH);
        header.anchoredPosition = Vector2.zero;
        header.gameObject.AddComponent<Image>().color = accent;
        Label(header, title, 70, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one)
            .offsetMin = new Vector2(40f, 0f);

        var area = Rect("Body", canvas);
        area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(48f, 36f);
        area.offsetMax = new Vector2(-40f, -headerH - 28f);
        if (!string.IsNullOrEmpty(body))
        {
            var t = Label(area, body, bodySize, FontStyle.Normal, new Color(0.92f, 0.93f, 0.95f), TextAnchor.UpperLeft, Vector2.zero, Vector2.one);
            var text = t.GetComponent<Text>();
            text.lineSpacing = 1.15f;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }
        return area;
    }

    /// <summary>World-space canvas of w x h metres (scene scale k), facing the direction yaw (player looks along +z for yaw 0).</summary>
    static RectTransform Canvas3D(Transform parent, string name, Vector3 localPos, float yaw, float w, float h, float k)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f; // sharper text
        var rt = (RectTransform)go.transform;
        rt.localPosition = localPos;
        rt.localRotation = Quaternion.Euler(0f, yaw, 0f);
        float unit = CanvasUnit * k;
        rt.localScale = Vector3.one * unit;
        rt.sizeDelta = new Vector2(w / unit, h / unit);
        return rt;
    }

    static RectTransform Label(Transform parent, string text, int size, FontStyle style, Color color, TextAnchor align, Vector2 anchorMin, Vector2 anchorMax)
    {
        var rt = Rect("Text", parent);
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return rt;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // ======================= link to GameManager + HUD =======================

    /// <summary>
    /// Points the GameManager at the room's spawn points and adds the help overlay, fade and
    /// restart hint to the HUD. Also called by the fire scenario tool after it rebuilds.
    /// </summary>
    public static void Link(Transform room, List<string> log)
    {
        var scenario = GameObject.Find(ScenarioRootName);
        var gm = scenario != null ? scenario.GetComponentInChildren<GameManager>() : null;
        if (gm == null) { log.Add("找不到 GameManager，準備室沒有連上遊戲流程"); return; }

        Undo.RecordObject(gm, "Link briefing room");
        gm.briefingSpawn = room.Find("BriefingSpawn");
        gm.restaurantSpawn = room.Find("RestaurantSpawn");
        gm.startInBriefing = true;
        gm.hidePlayerBody = true;
        EditorUtility.SetDirty(gm);

        var hud = scenario.transform.Find("HUD");
        var ui = hud != null ? hud.GetComponent<GameUI>() : null;
        if (ui == null) { log.Add("找不到 HUD，沒有加上 H 說明與淡出效果"); return; }

        foreach (var n in new[] { "HelpPanel", "HelpHint", "Fade" })
        {
            var oldChild = hud.Find(n);
            if (oldChild != null) Undo.DestroyObjectImmediate(oldChild.gameObject);
        }

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Small hint in the bottom-left corner.
        var hint = ScreenText(hud, "HelpHint", font, "H：操作說明", 26, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.75f));
        hint.anchorMin = hint.anchorMax = hint.pivot = Vector2.zero;
        hint.anchoredPosition = new Vector2(40f, 30f);
        hint.sizeDelta = new Vector2(400f, 40f);

        // H overlay.
        var panel = Rect("HelpPanel", hud);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(1240f, 780f);
        var pimg = panel.gameObject.AddComponent<Image>();
        pimg.color = new Color(0.05f, 0.06f, 0.09f, 0.92f);
        pimg.raycastTarget = false;

        var head = ScreenText(panel, "Title", font, "操作說明　<size=26><color=#AAB4C0>（再按一次 H 關閉）</color></size>", 46, TextAnchor.UpperLeft, Color.white);
        head.anchorMin = new Vector2(0f, 1f); head.anchorMax = new Vector2(1f, 1f); head.pivot = new Vector2(0.5f, 1f);
        head.sizeDelta = new Vector2(-80f, 70f); head.anchoredPosition = new Vector2(0f, -30f);

        var left = ScreenText(panel, "Controls", font,
            "<color=#6BE38C><b>按鍵</b></color>\n" +
            "<b>W A S D</b>　移動\n" +
            "<b>滑鼠</b>　轉動視角\n" +
            "<b>Space</b>　跳躍\n" +
            "<b>E</b>　撿起 / 互動\n" +
            "<b>Q</b>　放下\n" +
            "<b>左鍵（按住）</b>　噴滅火器\n" +
            "<b>C（按住）</b>　蹲下躲濃煙\n" +
            "<b>M</b>　地圖\n" +
            "<b>Esc</b>　放開滑鼠", 30, TextAnchor.UpperLeft, Color.white);
        left.anchorMin = new Vector2(0f, 0f); left.anchorMax = new Vector2(0.4f, 1f);
        left.offsetMin = new Vector2(50f, 40f); left.offsetMax = new Vector2(0f, -120f);

        var right = ScreenText(panel, "Flow", font,
            "<color=#7FB8FF><b>營業（60 秒）</b></color>\n" +
            "餐點送到用餐區、空盤收回廚房（綠色標記）\n\n" +
            "<color=#FF7A5C><b>火災（限時 150 秒）</b></color>\n" +
            "1. 櫃檯按火災警報（客人才會逃生）\n" +
            "2. 廚房關瓦斯總開關\n" +
            "3. 火小可滅火，燃燒點 3 個以上就放棄\n" +
            "4. 兩隻貓咪一次抱一隻到大門\n\n" +
            "<color=#6BE38C><b>過關</b></color>　貓咪全救出 ＋ 客人全離開 ＋ 你在大門\n" +
            "<color=#FFD36B><b>小心</b></color>　頭在濃煙裡或靠近火焰會受傷", 30, TextAnchor.UpperLeft, Color.white);
        right.anchorMin = new Vector2(0.4f, 0f); right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(20f, 40f); right.offsetMax = new Vector2(-50f, -120f);
        panel.gameObject.SetActive(false);

        // Full-screen fade, on top of everything.
        var fade = Rect("Fade", hud);
        fade.anchorMin = Vector2.zero; fade.anchorMax = Vector2.one; fade.offsetMin = fade.offsetMax = Vector2.zero;
        var fimg = fade.gameObject.AddComponent<Image>();
        fimg.color = new Color(0f, 0f, 0f, 0f);
        fimg.raycastTarget = false;
        fimg.enabled = false;
        fade.SetAsLastSibling();

        Undo.RecordObject(ui, "Link briefing room");
        ui.helpPanel = panel.gameObject;
        ui.fadeImage = fimg;
        EditorUtility.SetDirty(ui);
        log.Add("HUD 已加上：H 操作說明、進入餐廳的淡出效果、結束後按 R 重新開始");
    }

    static RectTransform ScreenText(Transform parent, string name, Font font, string text, int size, TextAnchor align, Color color)
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.lineSpacing = 1.2f;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        rt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
        return rt;
    }

    // ======================= small helpers =======================

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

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

    static Material GetMat(string file, System.Func<Material> make)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Team12", "Materials");
        string path = MatDir + "/" + file;
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = make();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>Standard material; its colour and finish are refreshed on every rebuild.</summary>
    static Material Solid(string file, Color c, float metallic = 0f, float smoothness = 0.3f)
    {
        var m = GetMat(file, () => new Material(Shader.Find("Standard")));
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Standard material that glows (no real light: looks lit, costs nothing).</summary>
    static Material Glowing(string file, Color c, float intensity)
    {
        var m = Solid(file, c, 0f, 0.3f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * intensity);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>A cat paw print lying flat (XZ plane, toes towards +z), made of flattened spheres.</summary>
    static void Paw(Transform parent, string name, Vector3 localPos, Quaternion rot, float size, Material mat)
    {
        var p = new GameObject(name).transform;
        p.SetParent(parent, false);
        p.localPosition = localPos;
        p.localRotation = rot;
        float th = 0.02f * size;
        Prim(PrimitiveType.Sphere, "Pad", p, new Vector3(0f, 0f, -0.12f * size), new Vector3(0.5f * size, th, 0.42f * size), mat, false);
        Vector2[] toes = { new Vector2(-0.33f, 0.16f), new Vector2(-0.12f, 0.31f), new Vector2(0.12f, 0.31f), new Vector2(0.33f, 0.16f) };
        foreach (var toe in toes)
            Prim(PrimitiveType.Sphere, "Toe", p, new Vector3(toe.x * size, 0f, toe.y * size), new Vector3(0.18f * size, th, 0.22f * size), mat, false);
    }

    /// <summary>Uniformly rescales an object so its renderer height is targetHeight (skipped if negative), then sets its bottom on floorY.</summary>
    static void FitHeightOnFloor(GameObject go, float targetHeight, float floorY)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = Encapsulate(rs);
        if (targetHeight > 0f && b.size.y > 0.0001f) go.transform.localScale *= targetHeight / b.size.y;
        b = Encapsulate(rs);
        go.transform.position += Vector3.up * (floorY - b.min.y);
    }

    /// <summary>Scales a hanging lamp to `height` and hangs its top from ceilingY. Returns the world y of its bottom.</summary>
    static float HangFromCeiling(GameObject go, float height, float ceilingY)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return ceilingY - height;
        Bounds b = Encapsulate(rs);
        if (b.size.y > 0.0001f) go.transform.localScale *= height / b.size.y;
        b = Encapsulate(rs);
        go.transform.position += Vector3.up * (ceilingY - b.max.y);
        return Encapsulate(rs).min.y;
    }

    /// <summary>Uniformly rescales an object so its widest horizontal size is `width`.</summary>
    static void FitWidth(GameObject go, float width)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = Encapsulate(rs);
        float wMax = Mathf.Max(b.size.x, b.size.z);
        if (wMax > 0.0001f) go.transform.localScale *= width / wMax;
    }

    static Bounds Encapsulate(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

}
#endif
