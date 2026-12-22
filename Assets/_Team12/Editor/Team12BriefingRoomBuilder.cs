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

        string msg = "開場準備室已建立。按 Play 會先出現在準備室，對著北牆前的難度按鈕按 E 就直接進入餐廳。\n\n" + string.Join("\n", log);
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

        // Where the player enters the restaurant: behind the counter, facing the dining room.
        // A spawn the team moved by hand is kept (the old default was Staff's own position).
        var restSpawn = Child(root, "RestaurantSpawn");
        bool movedByHand = oldSpawn.HasValue && (oldSpawn.Value.position - staff.transform.position).sqrMagnitude > 0.01f;
        if (movedByHand) restSpawn.SetPositionAndRotation(oldSpawn.Value.position, oldSpawn.Value.rotation);
        else if (CounterSpawn(staff, feetToCenter, eyeH, k, out var counterPose))
        {
            restSpawn.SetPositionAndRotation(counterPose.position, counterPose.rotation);
            log.Add("進入餐廳的位置：櫃檯，面向用餐區");
        }
        else
        {
            restSpawn.SetPositionAndRotation(staff.transform.position, Quaternion.Euler(0f, staff.transform.eulerAngles.y, 0f));
            log.Add("櫃檯附近找不到空位，進入位置先用 Staff 原本的位置");
        }

        float W = RoomW * k, D = RoomD * k, H = RoomH * k, t = 0.2f * k;

        // ---- materials: warm cat-café / hotel-lobby palette ----
        var wallMat   = Solid("Briefing_Wall.mat",    new Color(0.93f, 0.89f, 0.80f), 0f, 0.12f);
        var floorMat  = Solid("Briefing_Floor.mat",   new Color(0.40f, 0.26f, 0.16f), 0f, 0.4f);
        var plankA    = Solid("Briefing_PlankA.mat",  new Color(0.47f, 0.30f, 0.18f), 0f, 0.45f);
        var plankB    = Solid("Briefing_PlankB.mat",  new Color(0.41f, 0.26f, 0.15f), 0f, 0.45f);
        var plankC    = Solid("Briefing_PlankC.mat",  new Color(0.52f, 0.34f, 0.21f), 0f, 0.45f);
        var ceilMat   = Solid("Briefing_Ceiling.mat", new Color(0.13f, 0.14f, 0.18f), 0f, 0.1f);
        var walnutMat = Solid("Briefing_Walnut.mat",  new Color(0.21f, 0.12f, 0.07f), 0f, 0.5f);
        var walnut2   = Solid("Briefing_Walnut2.mat", new Color(0.27f, 0.16f, 0.09f), 0f, 0.55f);
        var brassMat  = Solid("Briefing_Brass.mat",   new Color(0.86f, 0.66f, 0.32f), 0.8f, 0.75f);
        var emeraldMat= Solid("Briefing_Green.mat",   new Color(0.04f, 0.30f, 0.21f), 0.1f, 0.8f);
        var emerald2  = Solid("Briefing_Green2.mat",  new Color(0.03f, 0.23f, 0.16f), 0.1f, 0.7f);
        var velvetMat = Solid("Briefing_Velvet.mat",  new Color(0.42f, 0.06f, 0.11f), 0f, 0.12f);
        var pinkMat   = Solid("Briefing_EarPink.mat", new Color(0.86f, 0.55f, 0.58f), 0f, 0.2f);
        var redMat    = Solid("Briefing_Red.mat",     FireRed, 0f, 0.5f);
        var darkMat   = Solid("Briefing_Dark.mat",    new Color(0.14f, 0.15f, 0.17f), 0.3f, 0.5f);
        var coveMat   = Glowing("Briefing_Cove.mat",  new Color(1f, 0.78f, 0.52f), 1.6f);
        var bulbMat   = Glowing("Briefing_Bulb.mat",  new Color(1f, 0.86f, 0.62f), 2.2f);
        var shadeIn   = Glowing("Briefing_ShadeIn.mat", new Color(1f, 0.9f, 0.72f), 1.1f);
        var pawMat    = Glowing("Briefing_Paw.mat",   new Color(0.95f, 0.68f, 0.3f), 0.9f);

        // ---- shell ----
        var shell = Child(root, "Room");
        Prim(PrimitiveType.Cube, "Floor", shell, new Vector3(0f, -t * 0.5f, 0f), new Vector3(W + 2 * t, t, D + 2 * t), floorMat, true);
        Prim(PrimitiveType.Cube, "Ceiling", shell, new Vector3(0f, H + t * 0.5f, 0f), new Vector3(W + 2 * t, t, D + 2 * t), ceilMat, true);
        Prim(PrimitiveType.Cube, "Wall_South", shell, new Vector3(0f, H * 0.5f, -D * 0.5f - t * 0.5f), new Vector3(W + 2 * t, H, t), wallMat, true);
        Prim(PrimitiveType.Cube, "Wall_West", shell, new Vector3(-W * 0.5f - t * 0.5f, H * 0.5f, 0f), new Vector3(t, H, D), wallMat, true);
        Prim(PrimitiveType.Cube, "Wall_East", shell, new Vector3(W * 0.5f + t * 0.5f, H * 0.5f, 0f), new Vector3(t, H, D), wallMat, true);

        // North wall: solid (the training starts from the launch pads in front of it, not a door).
        float nz = D * 0.5f + t * 0.5f;
        Prim(PrimitiveType.Cube, "Wall_North", shell, new Vector3(0f, H * 0.5f, nz), new Vector3(W + 2 * t, H, t), wallMat, true);

        // Wood plank floor in three tones.
        var planks = Child(shell, "FloorPlanks");
        Material[] plankMats = { plankA, plankB, plankC, plankB, plankA, plankC };
        float plankW = 0.3f * k;
        int plankN = Mathf.CeilToInt(W / plankW);
        for (int i = 0; i < plankN; i++)
        {
            float x = -W * 0.5f + plankW * (i + 0.5f);
            // Planks are split in two at a staggered point so the joints don't line up.
            float split = -D * 0.5f + D * (0.3f + 0.4f * ((i * 37) % 10) / 10f);
            float gap = 0.006f * k;
            Prim(PrimitiveType.Cube, $"Plank_{i}a", planks, new Vector3(x, 0.005f * k, (-D * 0.5f + split) * 0.5f),
                 new Vector3(plankW - gap, 0.01f * k, split + D * 0.5f - gap), plankMats[i % plankMats.Length], false);
            Prim(PrimitiveType.Cube, $"Plank_{i}b", planks, new Vector3(x, 0.005f * k, (split + D * 0.5f) * 0.5f),
                 new Vector3(plankW - gap, 0.01f * k, D * 0.5f - split - gap), plankMats[(i + 3) % plankMats.Length], false);
        }

        // Walnut wainscoting with raised panels and a brass rail, all round the room.
        float wh = 1.15f * k, wd = 0.04f * k, rh = 0.05f * k, rd = 0.06f * k;
        void Wainscot(string n, Vector3 center, bool alongX, float len)
        {
            Vector3 size = alongX ? new Vector3(len, wh, wd) : new Vector3(wd, wh, len);
            Vector3 rail = alongX ? new Vector3(len, rh, rd) : new Vector3(rd, rh, len);
            Prim(PrimitiveType.Cube, "Wainscot_" + n, shell, center + Vector3.up * (wh * 0.5f), size, walnutMat, false);
            Prim(PrimitiveType.Cube, "Rail_" + n, shell, center + Vector3.up * (wh + rh * 0.5f), rail, brassMat, false);
            // Raised panels, about 1 m wide each, standing slightly proud of the wainscot.
            int count = Mathf.Max(1, Mathf.RoundToInt(len / (1.1f * k)));
            float step = len / count;
            Vector3 dir = alongX ? Vector3.right : Vector3.forward;
            Vector3 outward = alongX ? new Vector3(0f, 0f, -Mathf.Sign(center.z)) : new Vector3(-Mathf.Sign(center.x), 0f, 0f);
            for (int i = 0; i < count; i++)
            {
                Vector3 c = center + dir * (-len * 0.5f + step * (i + 0.5f)) + Vector3.up * (wh * 0.5f) + outward * (wd * 0.5f + 0.008f * k);
                Vector3 ps = alongX ? new Vector3(step - 0.18f * k, wh - 0.3f * k, 0.016f * k) : new Vector3(0.016f * k, wh - 0.3f * k, step - 0.18f * k);
                Prim(PrimitiveType.Cube, $"Panel_{n}_{i}", shell, c, ps, walnut2, false);
            }
        }
        Wainscot("South", new Vector3(0f, 0f, -D * 0.5f + wd * 0.5f), true, W);
        Wainscot("West", new Vector3(-W * 0.5f + wd * 0.5f, 0f, 0f), false, D);
        Wainscot("East", new Vector3(W * 0.5f - wd * 0.5f, 0f, 0f), false, D);
        Wainscot("North", new Vector3(0f, 0f, D * 0.5f - wd * 0.5f), true, W);

        // Glowing cove strips along the ceiling edges.
        float ci = 0.1f * k, cs = 0.05f * k;
        Prim(PrimitiveType.Cube, "Cove_S", shell, new Vector3(0f, H - cs, -D * 0.5f + ci), new Vector3(W - 2 * ci, cs, cs), coveMat, false);
        Prim(PrimitiveType.Cube, "Cove_N", shell, new Vector3(0f, H - cs, D * 0.5f - ci), new Vector3(W - 2 * ci, cs, cs), coveMat, false);
        Prim(PrimitiveType.Cube, "Cove_W", shell, new Vector3(-W * 0.5f + ci, H - cs, 0f), new Vector3(cs, cs, D - 2 * ci), coveMat, false);
        Prim(PrimitiveType.Cube, "Cove_E", shell, new Vector3(W * 0.5f - ci, H - cs, 0f), new Vector3(cs, cs, D - 2 * ci), coveMat, false);

        // Coffered ceiling: walnut beams with a brass edge.
        float beamW = 0.22f * k, beamD = 0.16f * k;
        float[] beamX = { -1.7f * k, 1.7f * k };
        float[] beamZ = { -1.8f * k, 1.8f * k };
        foreach (float bx in beamX)
        {
            Prim(PrimitiveType.Cube, "Beam_Z", shell, new Vector3(bx, H - beamD * 0.5f, 0f), new Vector3(beamW, beamD, D), walnutMat, false);
            Prim(PrimitiveType.Cube, "BeamEdge_Z", shell, new Vector3(bx, H - beamD - 0.006f * k, 0f), new Vector3(beamW * 0.4f, 0.012f * k, D), brassMat, false);
        }
        foreach (float bz in beamZ)
        {
            Prim(PrimitiveType.Cube, "Beam_X", shell, new Vector3(0f, H - beamD * 0.5f, bz), new Vector3(W, beamD, beamW), walnutMat, false);
            Prim(PrimitiveType.Cube, "BeamEdge_X", shell, new Vector3(0f, H - beamD - 0.006f * k, bz), new Vector3(W, 0.012f * k, beamW * 0.4f), brassMat, false);
        }

        // ---- lathed shapes (real-world metres; placed with scale k) ----
        var mMedallion = Team12MeshKit.Lathe("Briefing_Medallion", Profile(p =>
        {
            p.Add(new Vector2(0.62f, 0f)); p.Add(new Vector2(0.62f, -0.02f));
            Team12MeshKit.Arc(p, 0.5f, -0.02f, 0.12f, 0f, -90f, 6);
            p.Add(new Vector2(0.3f, -0.14f)); Team12MeshKit.Arc(p, 0.3f, -0.1f, 0.04f, -90f, -180f, 4);
            p.Add(new Vector2(0.16f, -0.1f)); p.Add(new Vector2(0.12f, -0.16f)); p.Add(new Vector2(0f, -0.16f));
        }, true));
        var mRingBig = Team12MeshKit.Torus("Briefing_RingBig", 0.78f, 0.035f);
        var mRingSmall = Team12MeshKit.Torus("Briefing_RingSmall", 0.46f, 0.028f);
        var mChandBody = Team12MeshKit.Lathe("Briefing_ChandBody", Profile(p =>
        {
            p.Add(new Vector2(0f, -0.62f)); p.Add(new Vector2(0.03f, -0.6f));
            Team12MeshKit.Arc(p, 0f, -0.42f, 0.16f, -80f, 0f, 8);   // teardrop bottom
            p.Add(new Vector2(0.12f, -0.3f)); p.Add(new Vector2(0.06f, -0.2f)); p.Add(new Vector2(0.09f, -0.12f));
            p.Add(new Vector2(0.09f, -0.08f)); p.Add(new Vector2(0.04f, 0f)); p.Add(new Vector2(0f, 0f));
        }));
        var mCup = Team12MeshKit.Lathe("Briefing_CandleCup", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.02f, 0f)); p.Add(new Vector2(0.05f, 0.04f)); p.Add(new Vector2(0.055f, 0.05f));
            p.Add(new Vector2(0.03f, 0.05f)); p.Add(new Vector2(0.03f, 0.14f)); p.Add(new Vector2(0f, 0.14f));
        }), 24);
        var mFlame = Team12MeshKit.Lathe("Briefing_Flame", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); Team12MeshKit.Arc(p, 0f, 0.035f, 0.035f, -90f, 0f, 5);
            p.Add(new Vector2(0.025f, 0.075f)); p.Add(new Vector2(0f, 0.12f));
        }), 20);
        var mDomeOut = Team12MeshKit.Lathe("Briefing_DomeOut", Profile(p =>
        {
            p.Add(new Vector2(0.34f, 0f)); p.Add(new Vector2(0.36f, 0.015f));
            Team12MeshKit.Arc(p, 0f, 0.015f, 0.36f, 0f, 78f, 12);
            p.Add(new Vector2(0.05f, 0.4f)); p.Add(new Vector2(0.02f, 0.46f)); p.Add(new Vector2(0f, 0.46f));
        }));
        var mDomeIn = Team12MeshKit.Lathe("Briefing_DomeIn", Profile(p =>
        {
            p.Add(new Vector2(0f, 0.345f));
            Team12MeshKit.Arc(p, 0f, 0.015f, 0.335f, 80f, 0f, 12);
            p.Add(new Vector2(0.34f, 0f));
        }));
        var mEar = Team12MeshKit.Lathe("Briefing_LampEar", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.1f, 0f)); p.Add(new Vector2(0f, 0.16f));
        }), 3);
        var mColBase = Team12MeshKit.Lathe("Briefing_ColumnBase", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.24f, 0f)); p.Add(new Vector2(0.24f, 0.08f));
            Team12MeshKit.Arc(p, 0.2f, 0.12f, 0.04f, -90f, 90f, 6);
            p.Add(new Vector2(0.17f, 0.17f)); p.Add(new Vector2(0.17f, 0.2f)); p.Add(new Vector2(0f, 0.2f));
        }));
        var mColShaft = Team12MeshKit.Lathe("Briefing_ColumnShaft", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.15f, 0f)); p.Add(new Vector2(0.13f, 1f)); p.Add(new Vector2(0f, 1f));
        }));
        var mColCap = Team12MeshKit.Lathe("Briefing_ColumnCap", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.15f, 0f));
            Team12MeshKit.Arc(p, 0.15f, 0.05f, 0.05f, -90f, 90f, 6);
            p.Add(new Vector2(0.15f, 0.1f)); p.Add(new Vector2(0.25f, 0.18f)); p.Add(new Vector2(0.25f, 0.24f)); p.Add(new Vector2(0f, 0.24f));
        }));
        var mPedestal = Team12MeshKit.Lathe("Briefing_Pedestal", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.8f, 0f)); p.Add(new Vector2(0.8f, 0.05f));
            Team12MeshKit.Arc(p, 0.74f, 0.07f, 0.04f, -20f, 90f, 5);
            p.Add(new Vector2(0.66f, 0.12f)); p.Add(new Vector2(0.64f, 0.36f));
            Team12MeshKit.Arc(p, 0.72f, 0.4f, 0.04f, -90f, 20f, 5);
            p.Add(new Vector2(0.78f, 0.43f)); p.Add(new Vector2(0.78f, 0.46f)); p.Add(new Vector2(0f, 0.46f));
        }));
        var mPedRing = Team12MeshKit.Torus("Briefing_PedestalRing", 0.66f, 0.022f);
        var mCushion = Team12MeshKit.Lathe("Briefing_Cushion", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.6f, 0f));
            Team12MeshKit.Arc(p, 0.6f, 0.08f, 0.08f, -90f, 90f, 10);
            p.Add(new Vector2(0.45f, 0.17f)); p.Add(new Vector2(0f, 0.18f));
        }));
        var mCushionRim = Team12MeshKit.Torus("Briefing_CushionRim", 0.67f, 0.018f);
        var mRug = Team12MeshKit.Lathe("Briefing_Rug", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(1.8f, 0f)); p.Add(new Vector2(1.8f, 0.012f)); p.Add(new Vector2(0f, 0.012f));
        }), 72);
        var mRugRim = Team12MeshKit.Torus("Briefing_RugRim", 1.8f, 0.022f, 96, 10);
        var mPost = Team12MeshKit.Lathe("Briefing_Post", Profile(p =>
        {
            p.Add(new Vector2(0f, 0f)); p.Add(new Vector2(0.16f, 0f)); p.Add(new Vector2(0.16f, 0.02f));
            Team12MeshKit.Arc(p, 0.1f, 0.02f, 0.06f, 0f, 90f, 5);
            p.Add(new Vector2(0.025f, 0.1f)); p.Add(new Vector2(0.022f, 0.88f)); p.Add(new Vector2(0.04f, 0.9f));
            Team12MeshKit.Arc(p, 0f, 0.95f, 0.055f, -60f, 90f, 8);
        }), 32);

        // ---- grand brass chandelier in the centre coffer ----
        var chand = Child(shell, "Chandelier");
        chand.localPosition = new Vector3(0f, H, 0f);
        Team12MeshKit.Place("Medallion", chand, mMedallion, brassMat, Vector3.zero, k);
        Prim(PrimitiveType.Cylinder, "Rod", chand, new Vector3(0f, -0.45f * k, 0f), new Vector3(0.03f * k, 0.3f * k, 0.03f * k), brassMat, false);
        Team12MeshKit.Place("Body", chand, mChandBody, brassMat, new Vector3(0f, -0.75f * k, 0f), k);
        Team12MeshKit.Place("RingUpper", chand, mRingSmall, brassMat, new Vector3(0f, -0.95f * k, 0f), k);
        Team12MeshKit.Place("RingLower", chand, mRingBig, brassMat, new Vector3(0f, -1.15f * k, 0f), k);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            // Arm from the body out to the lower ring.
            var arm = Prim(PrimitiveType.Cylinder, $"Arm_{i}", chand, new Vector3(0f, -1.13f * k, 0f) + dir * 0.39f * k,
                           new Vector3(0.018f * k, 0.39f * k, 0.018f * k), brassMat, false);
            arm.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            Vector3 cupPos = new Vector3(0f, -1.15f * k, 0f) + dir * 0.78f * k;
            Team12MeshKit.Place($"Cup_{i}", chand, mCup, brassMat, cupPos, k);
            Team12MeshKit.Place($"Flame_{i}", chand, mFlame, bulbMat, cupPos + Vector3.up * 0.14f * k, k);
        }
        for (int i = 0; i < 6; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / 6f;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 cupPos = new Vector3(0f, -0.95f * k, 0f) + dir * 0.46f * k;
            Team12MeshKit.Place($"UpperCup_{i}", chand, mCup, brassMat, cupPos, k * 0.8f);
            Team12MeshKit.Place($"UpperFlame_{i}", chand, mFlame, bulbMat, cupPos + Vector3.up * 0.11f * k, k * 0.8f);
        }
        AddLight(chand, "ChandelierLight", new Vector3(0f, -1.05f * k, 0f), 9.5f * k, 1.45f, new Color(1f, 0.84f, 0.62f));

        // ---- "cat" pendant lamps: brass domes with ears. One at the back; at the front one each
        //      side (above the cats), so nothing hangs in front of the door and the title. ----
        var pendants = new[]
        {
            ("CatPendant_Back", new Vector3(0f, H, -3.65f * k)),
            ("CatPendant_FrontL", new Vector3(-3.0f * k, H, 3.65f * k)),
            ("CatPendant_FrontR", new Vector3(3.0f * k, H, 3.65f * k)),
        };
        foreach (var (pendName, pendPos) in pendants)
        {
            var pend = Child(shell, pendName);
            pend.localPosition = pendPos;
            Team12MeshKit.Place("Canopy", pend, mColCap, brassMat, Vector3.zero, k * 0.5f, Quaternion.Euler(180f, 0f, 0f));
            Prim(PrimitiveType.Cylinder, "Rod", pend, new Vector3(0f, -0.35f * k, 0f), new Vector3(0.02f * k, 0.35f * k, 0.02f * k), brassMat, false);
            var dome = Child(pend, "Dome");
            dome.localPosition = new Vector3(0f, -1.16f * k, 0f);
            Team12MeshKit.Place("Outer", dome, mDomeOut, brassMat, Vector3.zero, k);
            Team12MeshKit.Place("Inner", dome, mDomeIn, shadeIn, Vector3.zero, k);
            Team12MeshKit.Place("Bulb", dome, mFlame, bulbMat, new Vector3(0f, 0.02f * k, 0f), k * 1.3f, Quaternion.Euler(180f, 0f, 0f));
            foreach (float ex in new[] { -1f, 1f })
                Team12MeshKit.Place("Ear", dome, mEar, brassMat, new Vector3(ex * 0.17f * k, 0.31f * k, 0f), k,
                                    Quaternion.Euler(0f, 0f, -ex * 28f) * Quaternion.Euler(0f, 90f, 0f));
            AddLight(pend, "PendantLight", new Vector3(0f, -1.3f * k, 0f), 6.5f * k, 1.05f, new Color(1f, 0.82f, 0.6f));
        }

        // ---- rug in front of the difficulty buttons, with a big glowing paw ----
        float rugZ = D * 0.5f - 2.4f * k;
        Team12MeshKit.Place("Rug", shell, mRug, velvetMat, new Vector3(0f, 0.01f * k, rugZ), k);
        Team12MeshKit.Place("RugRim", shell, mRugRim, brassMat, new Vector3(0f, 0.02f * k, rugZ), k);
        Paw(shell, "Rug_Paw", new Vector3(0f, 0.028f * k, rugZ), Quaternion.identity, 1.5f * k, pawMat);

        // Glowing paw prints leading from the spawn point to the rug.
        float spawnZ = -D * 0.5f + 1.8f * k;
        var steps = Child(shell, "PawTrail");
        int stepCount = 0;
        for (float z = spawnZ + 0.9f * k; z < rugZ - 1.8f * k - 0.2f * k; z += 0.7f * k, stepCount++)
        {
            float x = (stepCount % 2 == 0 ? -0.16f : 0.16f) * k;
            Paw(steps, $"Paw_{stepCount + 1}", new Vector3(x, 0.014f * k, z), Quaternion.Euler(0f, stepCount % 2 == 0 ? -8f : 8f, 0f), 0.32f * k, pawMat);
        }

        // Brass stanchions with red velvet ropes lining the walkway.
        var ropes = Child(shell, "VelvetRopes");
        float[] postZ = { spawnZ + 1.0f * k, (spawnZ + rugZ - 1.8f * k) * 0.5f, rugZ - 1.9f * k };
        foreach (float sx in new[] { -0.95f * k, 0.95f * k })
        {
            for (int i = 0; i < postZ.Length; i++)
            {
                Team12MeshKit.Place($"Post_{i}", ropes, mPost, brassMat, new Vector3(sx, 0.01f * k, postZ[i]), k);
                if (i == 0) continue;
                // Rope sagging between two posts, as a chain of short cylinders.
                Vector3 a = new Vector3(sx, 0.86f * k, postZ[i - 1]), b = new Vector3(sx, 0.86f * k, postZ[i]);
                const int pieces = 10;
                Vector3 prev = a;
                for (int s = 1; s <= pieces; s++)
                {
                    float u = (float)s / pieces;
                    Vector3 pt = Vector3.Lerp(a, b, u) + Vector3.down * (0.16f * k * 4f * u * (1f - u));
                    Vector3 seg = pt - prev;
                    var piece = Prim(PrimitiveType.Cylinder, "Rope", ropes, (prev + pt) * 0.5f,
                                     new Vector3(0.035f * k, seg.magnitude * 0.5f + 0.004f * k, 0.035f * k), velvetMat, false);
                    piece.transform.localRotation = Quaternion.FromToRotation(Vector3.up, seg.normalized);
                    prev = pt;
                }
            }
        }

        // The ropes are only looks: an invisible wall along each side so the player can't walk through.
        foreach (float sx in new[] { -0.95f * k, 0.95f * k })
        {
            var blk = new GameObject(sx < 0 ? "Blocker_L" : "Blocker_R");
            blk.transform.SetParent(ropes, false);
            float z0 = postZ[0], z1 = postZ[postZ.Length - 1];
            blk.transform.localPosition = new Vector3(sx, 0.55f * k, (z0 + z1) * 0.5f);
            var bc = blk.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.12f * k, 1.1f * k, Mathf.Abs(z1 - z0) + 0.15f * k);
        }

        // Plants in the back corners.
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
                FitHeightOnFloor(plant, 1.4f * k, root.position.y + 0.01f * k);
            }
        }

        // A large brass paw emblem with two warm sconces on the back wall.
        Paw(shell, "Wall_Paw", new Vector3(0f, 2.4f * k, -D * 0.5f + 0.03f * k), Quaternion.Euler(-90f, 0f, 0f), 1.5f * k, brassMat);
        foreach (float sx in new[] { -1.6f * k, 1.6f * k })
        {
            Prim(PrimitiveType.Cube, "Sconce_Plate", shell, new Vector3(sx, 2.4f * k, -D * 0.5f + 0.02f * k), new Vector3(0.14f * k, 0.32f * k, 0.03f * k), brassMat, false);
            Team12MeshKit.Place("Sconce_Cup", shell, mCup, brassMat, new Vector3(sx, 2.42f * k, -D * 0.5f + 0.1f * k), k * 1.4f);
            Team12MeshKit.Place("Sconce_Flame", shell, mFlame, bulbMat, new Vector3(sx, 2.42f * k + 0.2f * k, -D * 0.5f + 0.1f * k), k * 1.4f);
        }

        // Real-time reflections once at start so the brass and lacquer look shiny.
        var probe = Child(shell, "ReflectionProbe").gameObject.AddComponent<ReflectionProbe>();
        probe.transform.localPosition = new Vector3(0f, H * 0.5f, 0f);
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
        probe.size = new Vector3(W, H, D);
        probe.boxProjection = true;
        probe.resolution = 128;

        // ---- difficulty buttons in a row against the north wall: 簡單 / 中等 / 困難 ----
        // Look at a button and press E: the training starts right away in that difficulty (no door).
        // Each sign shows only the mode name; the details are on the Your Mission and How to Play boards.
        var buttons = new[]
        {
            (Difficulty.Easy, -1.15f, new Color(0.25f, 0.85f, 0.4f), "簡單", "EASY"),
            (Difficulty.Medium, 0f, new Color(1f, 0.72f, 0.15f), "中等", "MEDIUM"),
            (Difficulty.Hard, 1.15f, new Color(0.95f, 0.28f, 0.2f), "困難", "HARD"),
        };
        foreach (var (mode, sx, btnCol, zhName, enName) in buttons)
        {
            string id = mode == Difficulty.Easy ? "Easy" : mode == Difficulty.Medium ? "Medium" : "Hard";
            var b = Child(root, "DifficultyButton_" + id);
            b.localPosition = new Vector3(sx * k, 0f, D * 0.5f - 0.5f * k);   // close to the wall
            var btn = b.gameObject.AddComponent<DifficultyButton>();
            btn.mode = mode;
            btn.color = btnCol;
            float pedH = 0.95f * k;
            Prim(PrimitiveType.Cube, "Pedestal", b, new Vector3(0f, pedH * 0.5f, 0f), new Vector3(0.5f * k, pedH, 0.5f * k), walnutMat, true);
            Prim(PrimitiveType.Cube, "Top", b, new Vector3(0f, pedH + 0.02f * k, 0f), new Vector3(0.58f * k, 0.04f * k, 0.58f * k), brassMat, true);
            Prim(PrimitiveType.Cylinder, "CapRing", b, new Vector3(0f, pedH + 0.05f * k, 0f), new Vector3(0.4f * k, 0.015f * k, 0.4f * k), brassMat, false);
            var capMat = Solid("Briefing_Button" + id + ".mat", btnCol, 0f, 0.7f);
            var cap = Prim(PrimitiveType.Cylinder, "Cap", b, new Vector3(0f, pedH + 0.09f * k, 0f), new Vector3(0.32f * k, 0.035f * k, 0.32f * k), capMat, true);
            btn.cap = cap.GetComponent<Renderer>();
            btn.glow = AddLight(b, "Glow", new Vector3(0f, pedH + 0.5f * k, -0.4f * k), 2.5f * k, 1.2f, btnCol);

            // Small sign: just the mode name, a little above the button.
            var sign = Canvas3D(b, "Sign", new Vector3(0f, pedH + 0.42f * k, 0f), 0f, 0.9f * k, 0.3f * k, k);
            // A thin gold frame, the mode colour inside, white letters with a dark edge.
            var signBg = sign.gameObject.AddComponent<Image>();
            signBg.color = new Color(0.86f, 0.68f, 0.32f); signBg.raycastTarget = false;
            var fill = Rect("Fill", sign);
            fill.anchorMin = new Vector2(0.025f, 0.07f); fill.anchorMax = new Vector2(0.975f, 0.93f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = Color.Lerp(btnCol, Color.black, 0.3f); fillImg.raycastTarget = false;
            var nameT = Label(sign, zhName, 80, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            RuleText.Bind(nameT.GetComponent<Text>(), zhName, enName);
            var nameOl = nameT.gameObject.AddComponent<Outline>();
            nameOl.effectColor = new Color(0f, 0f, 0f, 0.7f); nameOl.effectDistance = new Vector2(3f, -3f);
        }
        log.Add("難度按鈕：北牆前一排【簡單】【中等】【困難】，對著按鈕按 E 直接開始");

        // ---- the two cats you'll rescue, large, sitting on velvet cushions beside the rug ----
        var catAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CatPrefab);
        float pedTop = 0.46f * k, cushionTop = pedTop + 0.18f * k;
        foreach (float sx in new[] { -1f, 1f })
        {
            var p = Child(root, sx < 0 ? "CatPlinth_L" : "CatPlinth_R");
            p.localPosition = new Vector3(sx * 2.7f * k, 0f, rugZ + 0.2f * k);
            Team12MeshKit.Place("Pedestal", p, mPedestal, walnutMat, new Vector3(0f, 0.01f * k, 0f), k, null, true);
            Team12MeshKit.Place("RingLow", p, mPedRing, brassMat, new Vector3(0f, 0.13f * k, 0f), k);
            Team12MeshKit.Place("RingHigh", p, mPedRing, brassMat, new Vector3(0f, 0.36f * k, 0f), k);
            Team12MeshKit.Place("Cushion", p, mCushion, velvetMat, new Vector3(0f, pedTop, 0f), k, null, true);
            Team12MeshKit.Place("CushionRim", p, mCushionRim, brassMat, new Vector3(0f, pedTop + 0.07f * k, 0f), k);
            if (catAsset == null) continue;
            var cat = (GameObject)PrefabUtility.InstantiatePrefab(catAsset, p);
            cat.name = "DisplayCat";
            cat.transform.localPosition = Vector3.zero;
            // Face the player's start point.
            Vector3 toSpawn = new Vector3(0f, 0f, spawnZ) - p.localPosition; toSpawn.y = 0f;
            cat.transform.localRotation = Quaternion.LookRotation(toSpawn.normalized);
            FitWidth(cat, 1.9f * k);
            FitHeightOnFloor(cat, -1f, root.position.y + cushionTop - 0.03f * k);
            foreach (var c in cat.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            cat.AddComponent<BriefingCat>().seatY = root.position.y + cushionTop - 0.01f * k;
        }

        // ---- title, straight on the wall above the mode buttons, in a poster style: warm gold letters with a
        //      dark outline and a stacked red-brown "extrusion" (colour only, no 3D model). The main title sits
        //      above the side boards; the subtitle (two lines) is narrow enough for the gap between them. ----
        var title = Canvas3D(root, "Title", new Vector3(0f, H - 1.0f * k, D * 0.5f - 0.04f * k), 0f, 5.2f * k, 1.1f * k, k);
        var mainTitle = Label(title, "餐廳火災應變訓練", 180, FontStyle.Bold, new Color(1f, 0.84f, 0.42f), TextAnchor.MiddleCenter, new Vector2(0f, 0.52f), new Vector2(1f, 1f));
        RuleText.Bind(mainTitle.GetComponent<Text>(), "餐廳火災應變訓練", "Restaurant Fire Drill");
        PosterText(mainTitle.GetComponent<Text>(), 3, new Color(0.78f, 0.25f, 0.08f), new Color(0.35f, 0.08f, 0.03f), new Color(0.18f, 0.06f, 0.03f));
        var subTitle = Label(title, "Find the Grumpy Cat\nin the Restaurant Fire", 84, FontStyle.BoldAndItalic, new Color(0.98f, 0.94f, 0.85f), TextAnchor.MiddleCenter, new Vector2(0.15f, 0f), new Vector2(0.85f, 0.5f));
        subTitle.GetComponent<Text>().lineSpacing = 1.0f;
        PosterText(subTitle.GetComponent<Text>(), 1, new Color(0.55f, 0.2f, 0.08f), new Color(0.55f, 0.2f, 0.08f), new Color(0.15f, 0.07f, 0.04f));

        // "Choose a mode" on the wall, between the subtitle and the three mode signs.
        var choose = Canvas3D(root, "ChooseMode", new Vector3(0f, 1.9f * k, D * 0.5f - 0.05f * k), 0f, 3.2f * k, 0.36f * k, k);
        // On a dark banner so it reads well against the wood wall.
        var chooseBg = choose.gameObject.AddComponent<Image>();
        chooseBg.color = new Color(0.08f, 0.1f, 0.14f, 0.88f); chooseBg.raycastTarget = false;
        var chooseT = Label(choose, "▼　選擇難度，對著按鈕按 E 開始　▼", 60, FontStyle.Bold, new Color(1f, 0.84f, 0.42f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
        RuleText.Bind(chooseT.GetComponent<Text>(), "▼　選擇難度，對著按鈕按 E 開始　▼", "▼　Choose a Mode: look at a button, press E　▼");

        // ---- boards ----
        float boardY = 2.05f * k, boardOff = 0.07f * k;
        float frontW = 3.0f * k;
        float sideX = W * 0.5f - 0.3f * k - frontW * 0.5f;

        Board(root, "Board_Briefing", new Vector3(-sideX, boardY, D * 0.5f - boardOff), 0f, frontW, 2.1f * k, k,
              FireRed, "任務簡報", "Your Mission", 40,
              "你是這間餐廳的員工。今天照常營業，\n" +
              "店裡有客人在用餐，店長養的貓咪\n" +
              "也在店裡走來走去。\n\n" +
              "營業到一半，<color=#FF7A5C><b>廚房會突然起火</b></color>。\n" +
              "請做出正確的火災應變：關瓦斯、通報、\n" +
              "疏散客人，最後把嚇得躲起來的\n" +
              "<color=#FFD36B><b>貓咪</b></color>救出餐廳。\n\n" +
              "<b>對著前方的難度按鈕按 E，直接開始</b>\n" +
              "<color=#6BE38C>簡單</color>：救 {cats_easy} 隻、限時 {fire_easy} 秒\n" +
              "<color=#FFB833>中等</color>：救 {cats_medium} 隻、限時 {fire_medium} 秒\n" +
              "<color=#FF7A5C>困難</color>：救 {cats_hard} 隻、限時 {fire_hard} 秒",
              "You work in this cafe. It is a normal day.\n" +
              "Guests are eating, and the boss's cats\n" +
              "walk around the cafe.\n\n" +
              "Then <color=#FF7A5C><b>a fire starts in the kitchen</b></color>.\n" +
              "Do the right things: turn off the gas,\n" +
              "sound the alarm, get the guests out,\n" +
              "and save the scared, hiding <color=#FFD36B><b>cats</b></color>.\n\n" +
              "<b>Look at a mode button in front and press E to start</b>\n" +
              "<color=#6BE38C>Easy</color>: save {cats_easy} cat(s) in {fire_easy} s\n" +
              "<color=#FFB833>Medium</color>: save {cats_medium} cats in {fire_medium} s\n" +
              "<color=#FF7A5C>Hard</color>: save {cats_hard} cats in {fire_hard} s");

        Board(root, "Board_Tips", new Vector3(sideX, boardY, D * 0.5f - boardOff), 0f, frontW, 2.1f * k, k,
              Amber, "注意事項", "Good to Know", 38,
              "• 準心（畫面中央的 +）對準物品，靠近一點才會出現按鍵提示\n" +
              "• 起火後有 <color=#FF7A5C><b>{lives} 顆心</b></color>，以下情況各少一顆：\n" +
              "   碰到火、濃煙條滿了、被逃跑的客人或員工撞到、碰到蟑螂\n" +
              "• 濃煙會從天花板往下降，<b>頭在煙裡濃煙條會上升 → 按 C 蹲低（再按一次站起來）</b>\n" +
              "   濃煙條過一半會嗆到、走路變慢；滿了少一顆心\n" +
              "• <b>防火裝</b>在<b>櫃檯區</b>（火災警報旁的衣架），對準按 E 拿進背包，再按 <b>B</b> → <b>1</b> 穿上：被火燒到不扣心（濃煙還是會）\n" +
              "• 按住 <b>Shift</b> 疾走，體力用完會比平常慢一半，要休息一下\n" +
              "• 抱貓需要兩隻手；貓咪掙扎時看中間的平衡條，碰到兩端貓咪會跑掉\n" +
              "• 迷路時按 M 看地圖（簡單、中等模式的地上和地圖上都有綠色路線帶路）\n" +
              "• <color=#FF7A5C>失敗：限時內沒救出全部貓咪，或 {lives} 顆心用完</color>",
              "• Aim the dot (+ in the middle) at things. Get close to see the key to press\n" +
              "• In the fire you have <color=#FF7A5C><b>{lives} hearts</b></color>. You lose one when you:\n" +
              "   touch fire, fill the smoke bar, get hit by running people, or touch a cockroach\n" +
              "• Smoke comes down from the ceiling. <b>In smoke the smoke bar goes up → press C to get low (C again to stand)</b>\n" +
              "   Over half: you cough and walk slowly. Full: -1 heart\n" +
              "• The <b>fire suit</b> is on the rack at the <b>counter</b> (by the fire alarm). Press E to take it, then <b>B</b> → <b>1</b> to put it on: fire won't take hearts (smoke still does)\n" +
              "• Hold <b>Shift</b> to run. With no stamina you are slow, so rest\n" +
              "• Carrying a cat takes both hands. If it fights, keep the balance bar in the middle or it gets away\n" +
              "• Lost? Press M for the map (Easy and Medium show a green path on the floor and on the map)\n" +
              "• <color=#FF7A5C>You fail if time runs out before all cats are saved, or all {lives} hearts are gone</color>");

        Board(root, "Board_Flow", new Vector3(-W * 0.5f + boardOff, 2.0f * k, 0.4f * k), -90f, 6.2f * k, 3.1f * k, k,
              SkyBlue, "遊戲流程", "How to Play", 50,
              "<color=#7FB8FF><b>第一階段　營業（{shift} 秒）</b></color>\n" +
              "   店長的貓咪會跟在你旁邊陪你上班（喵～），火警一響牠會嚇跑\n" +
              "   1. 廚房出餐台的<b>餐點</b> → 送到<b>用餐區</b>的桌上\n" +
              "   2. VIP 區的<b>空盤</b> → 收回廚房出餐台\n" +
              "   地上的<color=#6BE38C>綠色標記</color>是目的地，拿著盤子時桌上會出現<color=#6BE38C>綠框</color>，準星對準綠框按 <b>E</b> 放進去才算完成（按 Q 是直接放手，可能掉到地上）。\n" +
              "   完成 {tasks} 項，或 {shift} 秒後就會起火。\n\n" +
              "<color=#FF7A5C><b>第二階段　火災（限時 簡單 {fire_easy}／中等 {fire_medium}／困難 {fire_hard} 秒，{lives} 顆心）</b></color>\n" +
              "   1. 先到<b>廚房</b>關閉<b>瓦斯總開關</b>（中等、困難模式沒關的話火勢會變大）\n" +
              "   2. 到<b>櫃檯</b>按下<b>火災警報</b>　<color=#FFD36B>← 按了客人和員工才會自己走向大門</color>\n" +
              "      警報旁的衣架有<b>防火裝</b>，按 E 拿進背包，B → 1 穿上（可選）\n" +
              "   3. 火還小時可以拿<b>滅火器</b>撲滅；燃燒點 {bigfire} 個以上就放棄，立即疏散\n" +
              "   4. 找到<b>躲起來的貓咪</b>（簡單 {cats_easy}／中等 {cats_medium}／困難 {cats_hard} 隻；受驚的貓會大叫，<b>跟著叫聲找</b>），右上角會顯示還沒找到幾隻，一次抱一隻，走到<b>大門</b>就算救出\n      抱著時貓咪會掙扎，按住滑鼠<b>左/右鍵</b>保持平衡，失衡貓咪會掙脫\n\n" +
              "<color=#6BE38C><b>過關條件</b></color>　貓咪全部救出 ＋ 客人全部離開 ＋ 你到<b>大門按 E 開門</b>出去\n" +
              "簡單模式：地上的<color=#6BE38C>發光路線</color>帶你走到下一個目標，左上角有檢查清單，拿盤子、放盤子的範圍比較大。\n" +
              "中等模式：有路線和清單，路線和地圖只提示其中 1 隻貓，另一隻要跟著叫聲找；蟑螂比較大隻、跑得比較快。\n" +
              "困難模式：沒有路線和清單，失火後只顯示「失火了！」，要自己記得步驟；蟑螂變超大隻、在廚房裡亂竄還會衝向你；營業中牠們只待在廚房，失火後才會從廚房跑到餐廳各處。",
              "<color=#7FB8FF><b>Part 1　Cafe open ({shift} s)</b></color>\n" +
              "   The boss's cat walks with you at work (meow!). When the alarm rings, it runs away\n" +
              "   1. Take the <b>food</b> from the kitchen pass → to a table in the <b>dining area</b>\n" +
              "   2. Take the <b>empty plate</b> from the VIP area → back to the kitchen pass\n" +
              "   <color=#6BE38C>Green marks</color> on the floor show where to go. With a plate in hand, a <color=#6BE38C>green box</color> shows on the table: aim at it and press <b>E</b> (Q just drops it, and it may fall).\n" +
              "   After {tasks} jobs, or after {shift} s, the fire starts.\n\n" +
              "<color=#FF7A5C><b>Part 2　Fire (Easy {fire_easy} / Medium {fire_medium} / Hard {fire_hard} s, {lives} hearts)</b></color>\n" +
              "   1. First turn off the <b>gas</b> in the <b>kitchen</b> (in Medium and Hard, the fire grows if you don't)\n" +
              "   2. Go to the <b>counter</b> and sound the <b>fire alarm</b>　<color=#FFD36B>← then guests and workers walk out by themselves</color>\n" +
              "      The rack next to it has a <b>fire suit</b>: press E to take it, B → 1 to put it on (if you want)\n" +
              "   3. If the fire is small, use the <b>fire extinguisher</b>. With {bigfire} or more fires, stop and get out\n" +
              "   4. Find the <b>hiding cats</b> (Easy {cats_easy} / Medium {cats_medium} / Hard {cats_hard}; scared cats meow loudly, <b>follow the sound</b>). The top right shows how many are left. Carry one at a time to the <b>front door</b>\n      If the cat fights, hold the <b>left/right mouse button</b> to keep balance\n\n" +
              "<color=#6BE38C><b>To win</b></color>　All cats saved + all guests out + you <b>press E at the front door</b> to get out\n" +
              "Easy: a <color=#6BE38C>glowing path</color> on the floor leads you, there is a step list at the top left, and plates are easier to pick up and put down.\n" +
              "Medium: path and step list. The path and map show only 1 cat; find the other one by its meows; cockroaches are bigger and faster.\n" +
              "Hard: no path and no list. After the fire starts you only see \"Fire!\", so remember the steps. Giant cockroaches run around the kitchen and come at you. They stay in the kitchen while the cafe is open, and run all over the restaurant after the fire starts.");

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

    /// <summary>
    /// A free spot on the counter floor (PayArea) near its centre, with room for the player,
    /// facing the dining room (SeatArea).
    /// </summary>
    static bool CounterSpawn(GameObject staff, float feetToCenter, float eyeH, float k, out Pose pose)
    {
        pose = default;
        var pay = GameObject.Find("PayArea");
        if (pay == null || !pay.TryGetComponent<Renderer>(out var payR)) return false;
        Bounds b = payR.bounds;
        float floorY = b.max.y;
        Vector3 lookAt = b.center;
        var seat = GameObject.Find("SeatArea");
        if (seat != null && seat.TryGetComponent<Renderer>(out var seatR)) lookAt = seatR.bounds.center;

        float radius = 0.35f * k, step = 0.35f * k;
        var candidates = new List<Vector3>();
        for (float x = b.min.x + 0.5f * k; x <= b.max.x - 0.5f * k; x += step)
            for (float z = b.min.z + 0.5f * k; z <= b.max.z - 0.5f * k; z += step)
                candidates.Add(new Vector3(x, floorY, z));
        candidates.Sort((p, q) => (p - b.center).sqrMagnitude.CompareTo((q - b.center).sqrMagnitude));

        Physics.SyncTransforms();
        foreach (var c in candidates)
        {
            // Must stand on the floor (not on a counter top)...
            if (!Physics.Raycast(c + Vector3.up * (eyeH * 2f), Vector3.down, out var hit, eyeH * 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Mathf.Abs(hit.point.y - floorY) > 0.15f * k) continue;
            // ...with nothing in the way from knee to head.
            Vector3 lo = hit.point + Vector3.up * (radius + 0.2f * k), hi = hit.point + Vector3.up * Mathf.Max(eyeH, radius * 2f + 0.3f * k);
            bool blocked = false;
            foreach (var col in Physics.OverlapCapsule(lo, hi, radius, ~0, QueryTriggerInteraction.Ignore))
                if (!col.transform.IsChildOf(staff.transform)) { blocked = true; break; }
            if (blocked) continue;

            Vector3 face = lookAt - hit.point; face.y = 0f;
            pose = new Pose(hit.point + Vector3.up * (feetToCenter + 0.05f * k),
                            face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face.normalized) : Quaternion.identity);
            return true;
        }
        return false;
    }

    static void ControlsBoard(Transform root, Vector3 localPos, float yaw, float w, float h, float k)
    {
        var body = Board(root, "Board_Controls", localPos, yaw, w, h, k, SafeGreen, "操作按鍵", "Controls", 44, "");
        // { key (中文), what it does (中文), key (English), what it does (English) }
        string[,] rows =
        {
            { "W A S D", "移動", "W A S D", "Move" },
            { "滑鼠", "轉動視角", "Mouse", "Look around" },
            { "Space", "跳躍", "Space", "Jump" },
            { "E", "撿起 / 互動（按警報、關瓦斯、拿防火裝、抱貓、開大門）/ 把盤子放進綠框", "E", "Pick up / use (alarm, gas, fire suit, cat, front door) / put a plate in the green box" },
            { "Q", "放下手上的東西 / 把貓咪放下", "Q", "Drop what you hold / put the cat down" },
            { "滑鼠左鍵", "按住：使用物品（噴滅火器）", "Left click", "Hold: use the item (spray the extinguisher)" },
            { "左 / 右鍵", "抱貓時貓咪掙扎：按住左鍵或右鍵把平衡條拉回中間", "Left / Right", "Cat fights: hold left or right to bring the bar back to the middle" },
            { "Shift", "按住：疾走（消耗體力，用完會變慢）", "Shift", "Hold: run (uses stamina; with none you are slow)" },
            { "C", "按一下蹲下、再按一下站起（躲在濃煙下方，移動變慢）", "C", "Get low / stand up (stay under the smoke, you move slower)" },
            { "B → 1", "打開背包 → 穿上 / 脫下防火裝（要先到櫃檯區拿）", "B → 1", "Open the bag → put on / take off the fire suit (get it at the counter first)" },
            { "M", "開關地圖（進入餐廳後）", "M", "Map on / off (in the restaurant)" },
            { "H", "遊戲中隨時再看一次操作說明", "H", "Show these controls any time" },
            { "Esc", "暫停選單（繼續、重來、重新選難度、語言、退出）", "Esc", "Pause menu (continue, restart, mode, language, quit)" },
            { "L", "切換語言：中文 / English", "L", "Language: 中文 / English" },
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
            var keyT = Label(cell, rows[i, 0], 46, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            RuleText.Bind(keyT.GetComponent<Text>(), rows[i, 0], rows[i, 2]);
            var descT = Label(body, rows[i, 1], 44, FontStyle.Normal, new Color(0.9f, 0.92f, 0.95f), TextAnchor.MiddleLeft, new Vector2(0.31f, bottom), new Vector2(1f, top));
            RuleText.Bind(descT.GetComponent<Text>(), rows[i, 1], rows[i, 3]);
        }
    }

    /// <summary>A wall board: dark panel, coloured header with the title, body text. Returns the body area.</summary>
    static RectTransform Board(Transform parent, string name, Vector3 localPos, float yaw, float w, float h, float k,
                               Color accent, string title, string titleEn, int bodySize, string body, string bodyEn = "")
    {
        // Brass frame just behind the board (the board faces along +z of its rotation).
        var rot = Quaternion.Euler(0f, yaw, 0f);
        var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frame.name = name + "_Frame";
        frame.transform.SetParent(parent, false);
        frame.transform.localPosition = localPos + rot * Vector3.forward * (0.015f * k);
        frame.transform.localRotation = rot;
        frame.transform.localScale = new Vector3(w + 0.12f * k, h + 0.12f * k, 0.02f * k);
        frame.GetComponent<Renderer>().sharedMaterial = Solid("Briefing_Brass.mat", new Color(0.86f, 0.66f, 0.32f), 0.8f, 0.75f);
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
        var titleRt = Label(header, title, 70, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one);
        titleRt.offsetMin = new Vector2(40f, 0f);
        RuleText.Bind(titleRt.GetComponent<Text>(), title, titleEn);

        var area = Rect("Body", canvas);
        area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(48f, 36f);
        area.offsetMax = new Vector2(-40f, -headerH - 28f);
        if (!string.IsNullOrEmpty(body))
        {
            var t = Label(area, body, bodySize, FontStyle.Normal, new Color(0.92f, 0.93f, 0.95f), TextAnchor.UpperLeft, Vector2.zero, Vector2.one);
            var text = t.GetComponent<Text>();
            RuleText.Bind(text, body, bodyEn);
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

    /// <summary>
    /// Poster lettering: a dark outline round the letters plus `layers` copies shifted down-right, shading from
    /// `near` to `far`, so the text looks like thick 3D letters. One line, never wrapped.
    /// </summary>
    static void PosterText(Text t, int layers, Color near, Color far, Color outline)
    {
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        float step = t.fontSize * 0.035f;
        // Added back to front: the last effect added is drawn nearest the letters.
        for (int i = layers; i >= 1; i--)
        {
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = Color.Lerp(near, far, layers > 1 ? (i - 1f) / (layers - 1f) : 0f);
            sh.effectDistance = new Vector2(step * i, -step * i);
            sh.useGraphicAlpha = true;
        }
        var ol = t.gameObject.AddComponent<Outline>();
        ol.effectColor = outline;
        ol.effectDistance = new Vector2(step * 0.6f, -step * 0.6f);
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
        BindRuleText(t);
        return rt;
    }

    /// <summary>Texts with {shift} / {fire} / {tasks} / {bigfire} show the GameManager's current values when the game starts.</summary>
    static void BindRuleText(Text t)
    {
        if (t.text.IndexOf('{') < 0) return;
        t.gameObject.AddComponent<RuleText>().template = t.text;
        t.text = RuleText.Fill(t.text, Object.FindFirstObjectByType<GameManager>());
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
        RuleText.Bind(hint.GetComponent<Text>(), "H：操作說明", "H: controls　L: 中文");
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
        RuleText.Bind(head.GetComponent<Text>(), "操作說明　<size=26><color=#AAB4C0>（再按一次 H 關閉）</color></size>", "Controls　<size=26><color=#AAB4C0>(press H again to close)</color></size>");
        head.anchorMin = new Vector2(0f, 1f); head.anchorMax = new Vector2(1f, 1f); head.pivot = new Vector2(0.5f, 1f);
        head.sizeDelta = new Vector2(-80f, 70f); head.anchoredPosition = new Vector2(0f, -30f);

        var left = ScreenText(panel, "Controls", font,
            "<color=#6BE38C><b>按鍵</b></color>\n" +
            "<b>W A S D</b>　移動\n" +
            "<b>Shift（按住）</b>　疾走（耗體力）\n" +
            "<b>滑鼠</b>　轉動視角\n" +
            "<b>Space</b>　跳躍\n" +
            "<b>E</b>　撿起 / 互動 / 盤子放進綠框\n" +
            "<b>Q</b>　放下\n" +
            "<b>左鍵（按住）</b>　噴滅火器\n" +
            "<b>左/右鍵（按住）</b>　抱貓時保持平衡\n" +
            "<b>C（切換）</b>　蹲下 / 站起，躲濃煙\n" +
            "<b>B→1</b>　背包：穿脫防火裝（櫃檯區拿）\n" +
            "<b>M</b>　地圖\n" +
            "<b>Esc</b>　暫停選單\n" +
            "<b>L</b>　中文 / English", 30, TextAnchor.UpperLeft, Color.white);
        RuleText.Bind(left.GetComponent<Text>(), left.GetComponent<Text>().text,
            "<color=#6BE38C><b>Keys</b></color>\n" +
            "<b>W A S D</b>　Move\n" +
            "<b>Shift (hold)</b>　Run (uses stamina)\n" +
            "<b>Mouse</b>　Look around\n" +
            "<b>Space</b>　Jump\n" +
            "<b>E</b>　Pick up / use / plate in green box\n" +
            "<b>Q</b>　Drop\n" +
            "<b>Left click (hold)</b>　Spray extinguisher\n" +
            "<b>Left/Right (hold)</b>　Balance the cat\n" +
            "<b>C</b>　Get low / stand up (smoke)\n" +
            "<b>B → 1</b>　Bag: fire suit on / off\n" +
            "<b>M</b>　Map\n" +
            "<b>Esc</b>　Pause menu\n" +
            "<b>L</b>　中文 / English");
        left.anchorMin = new Vector2(0f, 0f); left.anchorMax = new Vector2(0.4f, 1f);
        left.offsetMin = new Vector2(50f, 40f); left.offsetMax = new Vector2(0f, -120f);

        var right = ScreenText(panel, "Flow", font,
            "<color=#7FB8FF><b>營業（{shift} 秒）</b></color>\n" +
            "餐點送到用餐區、空盤收回廚房（綠色標記；準星對準桌上綠框按 E）\n" +
            "店長的貓咪會跟著你，火警響了會嚇跑\n\n" +
            "<color=#FF7A5C><b>火災（{mode}模式：限時 {fire} 秒，{lives} 顆心）</b></color>\n" +
            "1. 廚房關瓦斯總開關\n" +
            "2. 櫃檯按火災警報（客人和員工才會自己離開），旁邊衣架可拿防火裝\n" +
            "3. 火小可滅火，燃燒點 {bigfire} 個以上就放棄\n" +
            "4. 跟著叫聲找貓，一次抱一隻到大門\n   （貓咪掙扎時按住左/右鍵保持平衡）\n\n" +
            "<color=#6BE38C><b>過關</b></color>　貓咪全救出 ＋ 客人全離開 ＋ 到大門按 E 開門出去\n" +
            "<color=#FFD36B><b>少一顆心</b></color>　碰到火（穿防火裝就不會）、濃煙條滿了（過一半會走不快）、被逃跑的人撞到、碰到蟑螂；心用完或時間到還沒救出全部貓咪就失敗", 30, TextAnchor.UpperLeft, Color.white);
        RuleText.Bind(right.GetComponent<Text>(), right.GetComponent<RuleText>() != null ? right.GetComponent<RuleText>().template : right.GetComponent<Text>().text,
            "<color=#7FB8FF><b>Cafe open ({shift} s)</b></color>\n" +
            "Food to the dining area, empty plate back to the kitchen (green marks; aim at the green box, press E)\n" +
            "The boss's cat walks with you and runs away at the alarm\n\n" +
            "<color=#FF7A5C><b>Fire ({mode}: {fire} s, {lives} hearts)</b></color>\n" +
            "1. Turn off the gas in the kitchen\n" +
            "2. Fire alarm at the counter (then everyone walks out); fire suit on the rack next to it\n" +
            "3. Small fire: use the extinguisher. {bigfire}+ fires: stop\n" +
            "4. Follow the meows, carry one cat at a time to the front door\n   (if it fights, hold left/right to balance)\n\n" +
            "<color=#6BE38C><b>To win</b></color>　All cats saved + all guests out + press E at the front door\n" +
            "<color=#FFD36B><b>-1 heart</b></color>　Fire (not with the fire suit), full smoke bar (half = slow), hit by running people, cockroaches. No hearts or no time with cats left = you fail");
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
        BindRuleText(t);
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

    /// <summary>Builds a lathe profile; with closeTop the profile is reversed (for shapes hanging from the ceiling).</summary>
    static List<Vector2> Profile(System.Action<List<Vector2>> build, bool hanging = false)
    {
        var p = new List<Vector2>();
        build(p);
        if (hanging) p.Reverse();
        return p;
    }

    static Light AddLight(Transform parent, string name, Vector3 localPos, float range, float intensity, Color color)
    {
        var l = Child(parent, name).gameObject.AddComponent<Light>();
        l.transform.localPosition = localPos;
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
        return l;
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
