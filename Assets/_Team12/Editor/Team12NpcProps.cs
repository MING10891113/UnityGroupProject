#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Things the customers hold and have on their table (used by Tools > Team12 > Apply NPC Skins):
///   - eating:   a meal plate on the table in front, a rice bowl in the left hand and a spoon in the right
///               (the "Eat (hand bowl)" clip holds a bowl up with the left hand and spoons with the right);
///   - drinking: a cup in the right hand (the "drinking" clip lifts the right hand to the mouth);
///   - drinking with laptop: the cup, plus a meal plate and an open laptop on the table;
///   - cook: a frying pan in the left hand (the "cook using pan" clip tosses with a left fist; the right arm hangs).
/// Hand things are children of the hand bones, so they follow the animation. They are sized from the
/// character's own hand and placed from the finger bones in the model's T-pose (palms down), so they
/// land in the palm for any Mixamo character.
/// </summary>
public static partial class Team12DecorBuilder
{
    public enum NpcPropKind { None, Eat, Drink, DrinkLaptop, Cook }

    public const string NpcTablePropsName = "NPCTableProps";

    /// <summary>Adds the props for one NPC. Returns a short note for the tool's report.</summary>
    public static string AddNpcProps(Transform npc, Animator anim, NpcPropKind kind, Transform tableRoot)
    {
        if (kind == NpcPropKind.None) return "";
        if (anim == null || !anim.isHuman) return "（沒有人形骨架，沒放道具）";
        var notes = new List<string>();
        var held = new List<GameObject>();
        float k = SceneScale();

        if (kind == NpcPropKind.Cook)
        {
            var pan = HoldPan(anim);
            if (pan != null) { held.Add(pan); notes.Add("左手平底鍋"); }
        }
        else if (kind == NpcPropKind.Eat)
        {
            var bowl = HoldBowl(anim);
            if (bowl != null) { held.Add(bowl); notes.Add("左手碗"); }
            var spoon = HoldSpoon(anim);
            if (spoon != null) { held.Add(spoon); notes.Add("右手湯匙"); }
        }
        else
        {
            var cup = HoldCup(anim);
            if (cup != null) { held.Add(cup); notes.Add("右手杯子"); }
        }

        if (kind != NpcPropKind.Cook)
        {
            if (TableInFront(npc, k, out Bounds table))
            {
                bool laptop = kind == NpcPropKind.DrinkLaptop;
                bool meal = kind == NpcPropKind.Eat || laptop;
                var group = new GameObject("Table_" + npc.name).transform;
                Undo.RegisterCreatedObjectUndo(group.gameObject, "NPC props");
                group.SetParent(tableRoot, true);

                Vector3 fwd = Flat(npc.forward);
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                float plateR = 0.131f * PlateSize * k;
                float plateSide = laptop ? -0.22f * k : 0f;
                if (meal)
                {
                    Vector3 plateAt = OnTable(npc.position, fwd, right, table, plateR + 0.05f * k, plateSide, plateR);
                    var plate = new GameObject("MealPlate");
                    plate.transform.SetParent(group, false);
                    plate.transform.position = plateAt;
                    plate.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
                    StylePlate(plate, true, k);
                    foreach (var c in plate.GetComponents<Collider>()) Object.DestroyImmediate(c);   // decor: no colliders
                    notes.Add("桌上餐點");
                }

                if (laptop)
                {
                    Vector3 at = OnTable(npc.position, fwd, right, table, 0.14f * k, 0.24f * k, 0.18f * k);
                    Laptop(group, at, fwd, k);
                    notes.Add("桌上電腦");
                }

                // A glass of water: top right of the plate (left of the plate when the laptop is on the right).
                float a = PlateSize * k;   // same size unit as the plates
                float gr = 0.036f * a;
                Vector3 glassAt;
                if (!meal) glassAt = OnTable(npc.position, fwd, right, table, 0.12f * k, 0.12f * k, gr + 0.02f * k);
                else if (laptop) glassAt = OnTable(npc.position, fwd, right, table, plateR * 1.4f, plateSide - plateR - 0.03f * k, gr + 0.02f * k);
                else glassAt = OnTable(npc.position, fwd, right, table, plateR * 1.7f + 0.05f * k, plateR + 0.04f * k, gr + 0.02f * k);
                WaterGlass(group, glassAt, a, true);
                notes.Add("桌上水杯");
            }
            else notes.Add("前面找不到桌子，沒放桌上的東西");
        }

        if (held.Count > 0)
        {
            var hp = npc.GetComponent<NpcHandProps>();
            if (hp == null) hp = Undo.AddComponent<NpcHandProps>(npc.gameObject);
            Undo.RecordObject(hp, "NPC props");
            hp.held = held.ToArray();
        }
        return notes.Count > 0 ? "，" + string.Join("、", notes) : "";
    }

    // ------------------------------------------------------------------ hands

    /// <summary>
    /// The hand in the model's T-pose: grip point, finger direction, knuckle line (little -> index finger),
    /// palm normal (out of the palm) and size factor (1 = a real adult hand).
    /// </summary>
    struct HandFrame { public Transform bone; public Vector3 wrist, grip, palmMid, fingers, knuckles, palm; public float s; }

    static bool GetHand(Animator a, bool right, out HandFrame f)
    {
        f = default;
        var hand = Bone(a, right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        var mid = Bone(a, right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        var idx = Bone(a, right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
        var lit = Bone(a, right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
        if (hand == null || mid == null) return false;
        f.bone = hand;
        f.wrist = hand.position;
        f.fingers = (mid.position - hand.position).normalized;
        f.s = Mathf.Max(0.2f, Vector3.Distance(hand.position, mid.position) / 0.095f);
        Vector3 kn = (idx != null && lit != null) ? idx.position - lit.position : Vector3.up;
        kn -= Vector3.Project(kn, f.fingers);
        if (kn.sqrMagnitude < 1e-8f) kn = Vector3.Cross(f.fingers, Vector3.up);
        f.knuckles = kn.normalized;
        f.palm = Vector3.Cross(f.fingers, f.knuckles).normalized;
        if (f.palm.y > 0f) f.palm = -f.palm;   // T-pose: palms face the floor
        f.grip = Vector3.Lerp(hand.position, mid.position, 0.8f);
        f.palmMid = Vector3.Lerp(hand.position, mid.position, 0.55f);
        return true;
    }

    /// <summary>A humanoid bone; outside Play mode GetBoneTransform can come back empty, so fall back to the avatar's bone names.</summary>
    static Transform Bone(Animator a, HumanBodyBones b)
    {
        var t = a.GetBoneTransform(b);
        if (t != null || a.avatar == null) return t;
        string human = HumanTrait.BoneName[(int)b];
        foreach (var hb in a.avatar.humanDescription.human)
            if (hb.humanName == human) return FindDeep(a.transform, hb.boneName);
        return null;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var f = FindDeep(c, name); if (f != null) return f; }
        return null;
    }

    static Transform NewHeld(string name, HandFrame f, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "NPC props");
        go.transform.SetParent(f.bone, true);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.transform.localScale = Vector3.one;
        // Keep world size = s regardless of the bone's own scale.
        Vector3 ls = go.transform.lossyScale;
        go.transform.localScale = new Vector3(f.s / Mathf.Max(1e-5f, ls.x), f.s / Mathf.Max(1e-5f, ls.y), f.s / Mathf.Max(1e-5f, ls.z));
        return go.transform;
    }

    /// <summary>A white cup of water, held around its middle with the index-finger side up.</summary>
    static GameObject HoldCup(Animator a)
    {
        if (!GetHand(a, true, out var f)) return null;
        const float r = 0.038f, h = 0.1f;
        Vector3 center = f.grip + f.palm * (r + 0.012f) * f.s;
        var t = NewHeld("HeldCup", f, center, Quaternion.LookRotation(f.fingers, f.knuckles));
        var ceramic = Solid("Decor_PlateCeramic", new Color(0.97f, 0.96f, 0.93f), 0f, 0.9f);
        var cupMesh = Team12MeshKit.Lathe("Decor_NpcCup", ProfileOf(
            0f, 0f, 0.03f, 0f, 0.034f, 0.004f, 0.04f, 0.096f, 0.041f, 0.1f, 0.037f, 0.1f, 0.034f, 0.012f, 0f, 0.012f), 32);
        Team12MeshKit.Place("Cup", t, cupMesh, ceramic, new Vector3(0f, -h * 0.5f, 0f), 1f);
        Cyl("Water", t, new Vector3(0f, h * 0.5f - 0.022f, 0f), new Vector3(0.07f, 0.001f, 0.07f),
            Solid("Decor_NpcWater", new Color(0.62f, 0.78f, 0.86f), 0f, 0.95f));
        Cyl("Band", t, new Vector3(0f, h * 0.5f - 0.03f, 0f), new Vector3(0.0805f, 0.004f, 0.0805f),
            Solid("Decor_PlateRim", new Color(0.1f, 0.16f, 0.34f), 0f, 0.85f));
        NoShadows(t);
        return t.gameObject;
    }

    /// <summary>A small rice bowl sitting on the palm of the left hand (the clip turns that palm up).</summary>
    static GameObject HoldBowl(Animator a)
    {
        if (!GetHand(a, false, out var f)) return null;
        Vector3 bottom = f.palmMid + f.palm * 0.012f * f.s;
        // Bowl's up = out of the palm.
        var t = NewHeld("HeldBowl", f, bottom, Quaternion.LookRotation(f.fingers, f.palm));
        var ceramic = Solid("Decor_PlateCeramic", new Color(0.97f, 0.96f, 0.93f), 0f, 0.9f);
        var bowlMesh = Team12MeshKit.Lathe("Decor_NpcBowl", ProfileOf(
            0f, 0f, 0.028f, 0f, 0.031f, 0.006f, 0.052f, 0.028f, 0.061f, 0.05f, 0.058f, 0.052f, 0.05f, 0.032f, 0.026f, 0.01f, 0f, 0.01f), 32);
        Team12MeshKit.Place("Bowl", t, bowlMesh, ceramic, Vector3.zero, 1f);
        Cyl("RimLine", t, new Vector3(0f, 0.044f, 0f), new Vector3(0.119f, 0.002f, 0.119f),
            Solid("Decor_PlateRim", new Color(0.1f, 0.16f, 0.34f), 0f, 0.85f));
        // Rice heaped a little above the rim, with a few green onions.
        var rice = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(rice.GetComponent<Collider>());
        rice.name = "Rice"; rice.transform.SetParent(t, false);
        rice.transform.localPosition = new Vector3(0f, 0.042f, 0f);
        rice.transform.localScale = new Vector3(0.105f, 0.03f, 0.105f);
        rice.GetComponent<Renderer>().sharedMaterial = Solid("Decor_NpcRice", new Color(0.95f, 0.93f, 0.86f), 0f, 0.25f);
        var green = Solid("Decor_Mint", new Color(0.2f, 0.55f, 0.2f), 0f, 0.5f);
        for (int i = 0; i < 3; i++)
            Cube("Onion", t, new Vector3(-0.015f + i * 0.015f, 0.057f, 0.01f * (i - 1)), new Vector3(0.008f, 0.004f, 0.008f), green);
        NoShadows(t);
        return t.gameObject;
    }

    /// <summary>A steel spoon in the right hand, handle across the palm, bowl past the thumb.</summary>
    static GameObject HoldSpoon(Animator a)
    {
        if (!GetHand(a, true, out var f)) return null;
        Vector3 dir = (f.knuckles * 0.75f + f.fingers * 0.65f).normalized;    // out between thumb and index finger
        Vector3 center = f.grip + f.palm * 0.02f * f.s;
        var t = NewHeld("HeldSpoon", f, center, Quaternion.LookRotation(dir, -f.palm));
        var steel = Solid("Decor_Cutlery", new Color(0.82f, 0.82f, 0.84f), 1f, 0.85f);
        Cube("Handle", t, new Vector3(0f, 0f, 0.005f), new Vector3(0.011f, 0.004f, 0.13f), steel);
        var bowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(bowl.GetComponent<Collider>());
        bowl.name = "SpoonBowl"; bowl.transform.SetParent(t, false);
        bowl.transform.localPosition = new Vector3(0f, 0.004f, 0.085f);
        bowl.transform.localScale = new Vector3(0.036f, 0.008f, 0.05f);
        bowl.GetComponent<Renderer>().sharedMaterial = steel;
        NoShadows(t);
        return t.gameObject;
    }

    /// <summary>A frying pan in the left fist: handle forward out of the thumb side, pan flat with the thumb up.</summary>
    static GameObject HoldPan(Animator a)
    {
        if (!GetHand(a, false, out var f)) return null;
        Vector3 dir = (f.fingers + f.knuckles * 0.35f).normalized;
        Vector3 up = f.knuckles - Vector3.Project(f.knuckles, dir);
        if (up.sqrMagnitude < 1e-6f) up = -f.palm;
        Vector3 center = f.grip + f.palm * 0.016f * f.s;
        var t = NewHeld("HeldPan", f, center, Quaternion.LookRotation(dir, up.normalized));
        // Keep the wrist (nearly) straight and the pan level with the floor while the clip plays.
        var level = t.gameObject.AddComponent<HeldLevel>();
        level.forearm = Bone(a, HumanBodyBones.LeftLowerArm);
        level.hand = f.bone;
        level.middleFinger = Bone(a, HumanBodyBones.LeftMiddleProximal);
        var iron = Solid("Decor_PanIron", new Color(0.13f, 0.13f, 0.14f), 0.6f, 0.45f);
        var wood = Solid("Decor_PanHandle", new Color(0.32f, 0.2f, 0.11f), 0f, 0.35f);
        // Handle: wooden grip in the fist, then the steel neck up to the pan.
        Cyl("Grip", t, new Vector3(0f, 0f, 0.02f), new Vector3(0.026f, 0.07f, 0.02f), wood, Quaternion.Euler(90f, 0f, 0f));
        Cube("Neck", t, new Vector3(0f, 0.01f, 0.13f), new Vector3(0.018f, 0.008f, 0.09f), iron);
        // Pan: 26 cm across, low sloped sides, centre 0.3 m ahead of the fist, rim level with the handle.
        const float R = 0.13f;
        var panMesh = Team12MeshKit.Lathe("Decor_NpcPan", ProfileOf(
            0f, 0f, 0.105f, 0f, 0.113f, 0.004f, R, 0.045f, R - 0.004f, 0.047f, R - 0.01f, 0.044f, 0.101f, 0.006f, 0f, 0.006f), 40);
        Team12MeshKit.Place("Pan", t, panMesh, iron, new Vector3(0f, -0.03f, 0.165f + R), 1f);
        // Something cooking: a fried egg.
        var white = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(white.GetComponent<Collider>());
        white.name = "EggWhite"; white.transform.SetParent(t, false);
        white.transform.localPosition = new Vector3(0.01f, -0.022f, 0.165f + R);
        white.transform.localScale = new Vector3(0.13f, 0.008f, 0.11f);
        white.GetComponent<Renderer>().sharedMaterial = Solid("Decor_EggWhite", new Color(0.97f, 0.96f, 0.92f), 0f, 0.6f);
        var yolk = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(yolk.GetComponent<Collider>());
        yolk.name = "Yolk"; yolk.transform.SetParent(t, false);
        yolk.transform.localPosition = new Vector3(0.015f, -0.017f, 0.16f + R);
        yolk.transform.localScale = new Vector3(0.04f, 0.018f, 0.04f);
        yolk.GetComponent<Renderer>().sharedMaterial = Solid("Decor_EggYolk", new Color(0.98f, 0.66f, 0.1f), 0f, 0.8f);
        NoShadows(t);
        return t.gameObject;
    }

    static void NoShadows(Transform t)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------ seat / table

    /// <summary>Table top height above <paramref name="feetY"/> for the table in front of the NPC.</summary>
    public static bool TableHeightInFront(Transform npc, float feetY, out float height)
    {
        height = 0f;
        if (!TableInFront(npc, SceneScale(), out var b)) return false;
        height = b.max.y - feetY;
        return height > 0.05f;
    }

    /// <summary>
    /// Slides a seated NPC sideways to the middle of the booth bench behind it (some sat near one end).
    /// Returns how far it moved.
    /// </summary>
    public static float CenterOnBench(Transform npc)
    {
        float k = SceneScale();
        Vector3 fwd = Flat(npc.forward);
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 probe = npc.position - fwd * 0.5f * k;
        var booths = new Dictionary<Transform, Bounds>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            Transform root = null;
            for (var p = r.transform; p != null; p = p.parent)
                if (p.name.Contains("SM_Booth")) root = p;
            if (root == null) continue;
            if (booths.TryGetValue(root, out var b)) { b.Encapsulate(r.bounds); booths[root] = b; }
            else booths[root] = r.bounds;
        }
        float best = 0.5f * k;
        Bounds bench = default;
        bool found = false;
        foreach (var b in booths.Values)
        {
            Vector3 c = b.ClosestPoint(new Vector3(probe.x, b.center.y, probe.z));
            float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(probe.x, probe.z));
            if (d < best) { best = d; bench = b; found = true; }
        }
        if (!found) return 0f;
        float lateral = Vector3.Dot(bench.center - npc.position, right);
        float halfLen = Mathf.Abs(right.x) * bench.extents.x + Mathf.Abs(right.z) * bench.extents.z;
        if (Mathf.Abs(lateral) < 0.01f * k || Mathf.Abs(lateral) > halfLen) return 0f;
        Undo.RecordObject(npc, "Apply NPC skin");
        npc.position += right * lateral;
        return lateral;
    }

    // ------------------------------------------------------------------ table

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

    /// <summary>The café table in front of the NPC (the Leartes "SM_Table" pieces), as a world box.</summary>
    static bool TableInFront(Transform npc, float k, out Bounds table) => TableInFront(npc, k, out table, out _);

    static bool TableInFront(Transform npc, float k, out Bounds table, out Transform tableRoot)
    {
        table = default;
        tableRoot = null;
        var tables = FindCafeTables();
        Vector3 probe = npc.position + Flat(npc.forward) * 0.6f * k;
        float best = 1.5f * k;
        bool found = false;
        foreach (var kv in tables)
        {
            var b = kv.Value;
            if (b.max.y < npc.position.y + 0.3f * k || b.max.y > npc.position.y + 1.3f * k) continue;   // a table, not a shelf
            Vector3 c = b.ClosestPoint(new Vector3(probe.x, b.center.y, probe.z));
            float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(probe.x, probe.z));
            if (d < best) { best = d; table = b; tableRoot = kv.Key; found = true; }
        }
        return found;
    }

    /// <summary>Every café table (the Leartes "SM_Table" pieces) and its world box.</summary>
    static Dictionary<Transform, Bounds> FindCafeTables()
    {
        var tables = new Dictionary<Transform, Bounds>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            // Only the table mesh defines its top. The prefab also contains table
            // numbers and trim; empty place-setting groups include SM_Table in their names.
            if (!r.name.StartsWith("SM_Table_LOD")) continue;
            Transform root = null;
            for (var p = r.transform; p != null; p = p.parent)
                if (p.name.Contains("SM_Table") && !p.name.Contains("TableNumber")) root = p;
            if (root == null) continue;
            if (tables.TryGetValue(root, out var b)) { b.Encapsulate(r.bounds); tables[root] = b; }
            else tables[root] = r.bounds;
        }
        return tables;
    }

    /// <summary>
    /// A spot on the table top: straight ahead of the NPC, <paramref name="inFromEdge"/> in from the near edge,
    /// moved sideways by <paramref name="side"/> and kept <paramref name="margin"/> inside the edges.
    /// </summary>
    static Vector3 OnTable(Vector3 from, Vector3 fwd, Vector3 right, Bounds t, float inFromEdge, float side, float margin)
    {
        // Where the line straight ahead enters the table box (world-aligned; the tables are square to the room).
        float enter = 0f;
        Vector3 o = from;
        float tx = Mathf.Abs(fwd.x) > 1e-4f ? ((fwd.x > 0 ? t.min.x : t.max.x) - o.x) / fwd.x : float.NegativeInfinity;
        float tz = Mathf.Abs(fwd.z) > 1e-4f ? ((fwd.z > 0 ? t.min.z : t.max.z) - o.z) / fwd.z : float.NegativeInfinity;
        enter = Mathf.Max(0f, Mathf.Max(tx, tz));
        Vector3 p = o + fwd * (enter + inFromEdge) + right * side;
        p.x = Mathf.Clamp(p.x, Mathf.Min(t.min.x + margin, t.center.x), Mathf.Max(t.max.x - margin, t.center.x));
        p.z = Mathf.Clamp(p.z, Mathf.Min(t.min.z + margin, t.center.z), Mathf.Max(t.max.z - margin, t.center.z));
        p.y = t.max.y;
        return p;
    }

    /// <summary>An open laptop on the table, screen facing the NPC (fwd = from the NPC to the table).</summary>
    static void Laptop(Transform parent, Vector3 at, Vector3 fwd, float k)
    {
        var root = new GameObject("Laptop").transform;
        root.SetParent(parent, false);
        root.position = at;
        root.rotation = Quaternion.LookRotation(-fwd, Vector3.up);   // +z points at the NPC
        var shell = Solid("Decor_LaptopShell", new Color(0.55f, 0.56f, 0.6f), 0.8f, 0.6f);
        var keys = Solid("Decor_LaptopKeys", new Color(0.08f, 0.08f, 0.09f), 0f, 0.3f);
        Cube("Base", root, new Vector3(0f, 0.009f * k, 0f), new Vector3(0.33f, 0.018f, 0.23f) * k, shell);
        Cube("Keyboard", root, new Vector3(0f, 0.0185f * k, -0.02f * k), new Vector3(0.28f, 0.001f, 0.1f) * k, keys);
        Cube("Touchpad", root, new Vector3(0f, 0.0185f * k, 0.065f * k), new Vector3(0.1f, 0.001f, 0.06f) * k, keys);
        var hinge = new GameObject("Hinge").transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(0f, 0.018f * k, -0.112f * k);
        hinge.localRotation = Quaternion.Euler(-15f, 0f, 0f);   // screen leans back a little
        Cube("Lid", hinge, new Vector3(0f, 0.11f * k, 0f), new Vector3(0.33f, 0.22f, 0.008f) * k, shell);
        Cube("Bezel", hinge, new Vector3(0f, 0.11f * k, 0.0045f * k), new Vector3(0.32f, 0.21f, 0.001f) * k, keys);
        Cube("Display", hinge, new Vector3(0f, 0.112f * k, 0.0052f * k), new Vector3(0.3f, 0.185f, 0.001f) * k,
             Glow("Decor_LaptopScreen", new Color(0.45f, 0.65f, 0.95f), 1.1f));
        // A few "windows" on the screen.
        var white = Glow("Decor_LaptopWindow", new Color(0.92f, 0.94f, 0.97f), 1.1f);
        Cube("Window", hinge, new Vector3(-0.05f * k, 0.12f * k, 0.0058f * k), new Vector3(0.16f, 0.12f, 0.001f) * k, white);
        Cube("Window", hinge, new Vector3(0.08f * k, 0.09f * k, 0.0058f * k), new Vector3(0.1f, 0.07f, 0.001f) * k, white);
        NoShadows(root);
    }
}
#endif
