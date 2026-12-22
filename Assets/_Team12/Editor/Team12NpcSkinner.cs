#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Team12 > Apply NPC Skins
///
/// Gives the restaurant's NPCs real people (Mixamo characters in Assets/_Team12/Characters) instead
/// of the red test dummy, and gives each one its job:
///   NPC_Staff_Cook   - Ch13, cooking with a frying pan in the left hand
///   NPC_Customer_1   - Remy, eating (sitting)
///   NPC_Customer_2   - Ch03, drinking (sitting) with a meal and a laptop on the table
///   NPC_Customer_3   - Ch22, eating (sitting)
///   NPC_Customer_4   - Ch33, eating (sitting)
///   NPC_Customer_5   - Ch06, drinking (sitting)
///   NPC_Customer_6–14 reuse the skins with a different meal or drink.
/// Eaters get a meal plate on the table, a bowl in the left hand and a spoon in the right; drinkers a cup
/// in the right hand (Team12NpcProps.cs).
/// The NPC object itself (its place, NPCEvacuate / PanicMotion / SitPose) stays; only the body under it
/// is swapped for a "Skin_..." child of the same height, with its own Humanoid Animator.
/// Hair gets a see-through (cutout) material, eyelash cards are hidden (they show as dark slabs otherwise).
/// Safe to run again; Setup Fire Scenario also runs it after it rebuilds the NPCs.
/// </summary>
public static class Team12NpcSkinner
{
    const string CharDir = "Assets/_Team12/Characters/";
    const string AnimDir = "Assets/EEJANAI_Team/CookingAnimations/Animations/Animator/";
    const string SkinPrefix = "Skin_";
    /// <summary>Standing height / café table height for an adult (about 1.72 m / 0.75 m).</summary>
    const float PersonToTable = 2.3f;
    /// <summary>Never grow a customer more than this over the old dummy's height.</summary>
    const float MaxGrow = 1.5f;

    struct Role
    {
        public string npc, model, controller; public bool sit; public Team12DecorBuilder.NpcPropKind props;
        public int look;   // 0 = the model's own clothes, 1 / 2 = recoloured clothes (Characters/<model>/Variants)
        public Role(string npc, string model, string controller, bool sit, Team12DecorBuilder.NpcPropKind props, int look = 0)
        { this.npc = npc; this.model = model; this.controller = controller; this.sit = sit; this.props = props; this.look = look; }
    }

    static readonly Role[] Roles =
    {
        new Role("NPC_Staff_Cook", "Ch13", "cook using pan.controller", false, Team12DecorBuilder.NpcPropKind.Cook),
        new Role("NPC_Customer_1", "Remy", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat),
        // Sits too: standing, its legs went through the booth bench (there is no room between bench and table).
        new Role("NPC_Customer_2", "Ch03", "drinking.controller", true, Team12DecorBuilder.NpcPropKind.DrinkLaptop),
        new Role("NPC_Customer_3", "Ch22", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat),
        new Role("NPC_Customer_4", "Ch33", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat),
        new Role("NPC_Customer_5", "Ch06", "drinking.controller", true, Team12DecorBuilder.NpcPropKind.Drink),
        new Role("NPC_Customer_6", "Ch06", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat, 1),
        new Role("NPC_Customer_7", "Remy", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat, 1),
        new Role("NPC_Customer_8", "Ch33", "drinking.controller", true, Team12DecorBuilder.NpcPropKind.Drink, 1),
        // 12/23: six more diners so the restaurant looks busier (Tools → Team12 → Fill Dining Booths adds them).
        new Role("NPC_Customer_9",  "Ch22", "drinking.controller", true, Team12DecorBuilder.NpcPropKind.Drink, 1),
        new Role("NPC_Customer_10", "Ch03", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat, 1),
        new Role("NPC_Customer_11", "Remy", "drinking.controller", true, Team12DecorBuilder.NpcPropKind.Drink, 2),
        new Role("NPC_Customer_12", "Ch06", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat, 2),
        new Role("NPC_Customer_13", "Ch33", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat, 2),
        new Role("NPC_Customer_14", "Ch22", "eating food.controller", true, Team12DecorBuilder.NpcPropKind.Eat, 2),
    };

    internal static int CustomerCount => Roles.Count(r => r.sit);

    internal static bool DressCustomer(Transform npc, Transform tables, List<string> log)
        => Apply(npc, Roles.First(r => r.npc == npc.name), tables, log);

    [MenuItem("Tools/Team12/Apply NPC Skins")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Say("請先停止 Play 再執行。"); return; }
        var npcs = GameObject.Find("Team12_FireScenario/NPCs");
        if (npcs == null) { Say("找不到 Team12_FireScenario/NPCs，請先執行 Setup Fire Scenario。"); return; }
        var log = new List<string>();
        int n = ApplyAll(npcs.transform, log);
        EditorSceneManager.MarkSceneDirty(npcs.scene);
        string msg = $"已幫 {n} 位 NPC 換上人物模型。\n" + string.Join("\n", log) +
                     "\n\n記得按 Ctrl+S 存場景，並提交 Assets/group.unity 和 Assets/_Team12/Characters 資料夾。";
        Debug.Log("[Team12NpcSkinner]\n" + msg);
        Say(msg);
    }

    /// <summary>Skin every NPC under <paramref name="npcRoot"/> that has a role. Returns how many were done.</summary>
    public static int ApplyAll(Transform npcRoot, List<string> log)
    {
        int n = 0;
        // Plates / laptop on the customers' tables: rebuilt every run.
        Transform parent = npcRoot.parent != null ? npcRoot.parent : npcRoot;
        var oldTable = parent.Find(Team12DecorBuilder.NpcTablePropsName);
        if (oldTable != null) Undo.DestroyObjectImmediate(oldTable.gameObject);
        var tableRoot = new GameObject(Team12DecorBuilder.NpcTablePropsName).transform;
        Undo.RegisterCreatedObjectUndo(tableRoot.gameObject, "Apply NPC skin");
        tableRoot.SetParent(parent, false);
        foreach (var role in Roles)
        {
            var npc = npcRoot.Find(role.npc);
            if (npc == null) { log.Add($"找不到 {role.npc}，略過"); continue; }
            if (Apply(npc, role, tableRoot, log)) n++;
        }
        // Tables nobody sits at: two unused place settings each.
        log.Add(Team12DecorBuilder.AddEmptyTableSettings(npcRoot, tableRoot));
        return n;
    }

    static bool Apply(Transform npc, Role role, Transform tableRoot, List<string> log)
    {
        string path = $"{CharDir}{role.model}/{role.model}.fbx";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null) { log.Add($"找不到人物模型 {path}，{role.npc} 維持原樣"); return false; }
        var avatar = EnsureHumanoid(path);
        if (avatar == null || !avatar.isHuman)
        {
            log.Add($"{role.model} 的骨架不是人形（Humanoid），{role.npc} 維持原樣。請點 {path}，Inspector 的 Rig 分頁選 Humanoid 後按 Apply，再執行一次。");
            return false;
        }

        // How tall the current body is and where its feet are, so the new one takes its place.
        if (!VisualBounds(npc, out Bounds old)) { log.Add($"{role.npc} 沒有可見的身體，略過"); return false; }

        var oldAnim = npc.GetComponentInChildren<Animator>(true);
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimDir + role.controller);
        if (ctrl == null && oldAnim != null) ctrl = oldAnim.runtimeAnimatorController;

        // The old body is a prefab instance of the test dummy: unpack it so its parts can be removed.
        if (PrefabUtility.IsOutermostPrefabInstanceRoot(npc.gameObject))
            PrefabUtility.UnpackPrefabInstance(npc.gameObject, PrefabUnpackMode.Completely, InteractionMode.UserAction);
        for (int i = npc.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(npc.GetChild(i).gameObject);
        var rootAnim = npc.GetComponent<Animator>();
        if (rootAnim != null) Undo.DestroyObjectImmediate(rootAnim);

        var skin = (GameObject)PrefabUtility.InstantiatePrefab(model, npc);
        Undo.RegisterCreatedObjectUndo(skin, "Apply NPC skin");
        skin.name = SkinPrefix + role.model;
        skin.transform.localPosition = Vector3.zero;
        skin.transform.localRotation = Quaternion.identity;
        skin.transform.localScale = Vector3.one;
        if (VisualBounds(skin.transform, out Bounds nb) && nb.size.y > 0.001f)
            skin.transform.localScale *= old.size.y / nb.size.y;
        if (VisualBounds(skin.transform, out nb))
            skin.transform.position += Vector3.up * (old.min.y - nb.min.y);

        // Customers: in the middle of their bench, and sized to the table (they looked small next to it).
        string fit = "";
        if (role.sit)
        {
            float moved = Team12DecorBuilder.CenterOnBench(npc);
            if (Mathf.Abs(moved) > 0.001f) fit += $"，往座位中間移 {Mathf.Abs(moved):0.00}";
            if (Team12DecorBuilder.TableHeightInFront(npc, old.min.y, out float tableH) && VisualBounds(skin.transform, out nb))
            {
                float grow = Mathf.Clamp(tableH * PersonToTable / nb.size.y, 1f, MaxGrow);
                if (grow > 1.01f)
                {
                    skin.transform.localScale *= grow;
                    if (VisualBounds(skin.transform, out nb)) skin.transform.position += Vector3.up * (old.min.y - nb.min.y);
                    fit += $"，放大 {grow:0.00} 倍";
                }
            }
        }

        var anim = skin.GetComponent<Animator>();
        if (anim == null) anim = skin.AddComponent<Animator>();
        anim.avatar = avatar;
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;                              // NPCEvacuate moves the NPC, not the clip
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;      // PanicMotion needs a fresh pose every frame

        FixMaterials(skin, role.model);
        ApplyLook(skin, role);

        var sit = npc.GetComponent<SitPose>();
        if (role.sit && sit == null) sit = Undo.AddComponent<SitPose>(npc.gameObject);
        if (sit != null) { Undo.RecordObject(sit, "Apply NPC skin"); sit.sitting = role.sit; }

        var oldProps = npc.GetComponent<NpcHandProps>();
        if (oldProps != null) Undo.DestroyObjectImmediate(oldProps);
        string props = Team12DecorBuilder.AddNpcProps(npc, anim, role.props, tableRoot);

        log.Add($"{role.npc}：{role.model}，{System.IO.Path.GetFileNameWithoutExtension(role.controller)}{(role.sit ? "（坐著）" : "（站著）")}{fit}{props}");
        return true;
    }

    /// <summary>Make sure the character imports as a Humanoid with its own avatar; returns that avatar.</summary>
    static Avatar EnsureHumanoid(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp != null && (imp.animationType != ModelImporterAnimationType.Human || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel))
        {
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
    }

    /// <summary>Hair: see-through cutout material made for that character. Eyelash cards: hidden.
    /// Everything else: the textured material of the same name in that character's folder.</summary>
    /// <summary>Repeated diners get other clothes colours: swap a clothes material for its recoloured copy
    /// in Characters/&lt;model&gt;/Variants (&lt;material&gt;_V1 / _V2; skin and hair are not changed).</summary>
    static void ApplyLook(GameObject skin, Role role)
    {
        foreach (var r in skin.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string baseName = System.Text.RegularExpressions.Regex.Replace(mats[i].name, "_V\\d+$", "");
                Material want = null;
                if (role.look > 0) want = AssetDatabase.LoadAssetAtPath<Material>($"{CharDir}{role.model}/Variants/{baseName}_V{role.look}.mat");
                else if (baseName != mats[i].name) want = AssetDatabase.LoadAssetAtPath<Material>($"{CharDir}{role.model}/{baseName}.mat");
                if (want != null && want != mats[i]) { mats[i] = want; changed = true; }
            }
            if (changed) { Undo.RecordObject(r, "NPC clothes colour"); r.sharedMaterials = mats; }
        }
    }

    /// <summary>Only changes clothes colours of the diners already in the scene (nothing is moved or rebuilt).</summary>
    [MenuItem("Tools/Team12/Recolor Repeated Diners")]
    public static void RecolorRepeatedDiners()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var log = new List<string>();
        foreach (var role in Roles)
        {
            var npc = GameObject.Find(role.npc);
            if (npc == null) { if (role.look > 0) log.Add($"{role.npc}：場景裡沒有，先跑 Fill Dining Booths"); continue; }
            var skin = npc.transform.Find(SkinPrefix + role.model);
            if (skin == null) { log.Add($"{role.npc}：不是 {role.model}，略過"); continue; }
            ApplyLook(skin.gameObject, role);
            if (role.look > 0) log.Add($"{role.npc}：{role.model} 換成第 {role.look} 套衣服顏色");
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Recolor Repeated Diners]\n" + string.Join("\n", log) + "\n記得 Ctrl+S 存場景。");
    }

    static void FixMaterials(GameObject skin, string model)
    {
        var hair = AssetDatabase.LoadAssetAtPath<Material>($"{CharDir}{model}/{model}_HairCutout.mat");
        var hidden = AssetDatabase.LoadAssetAtPath<Material>(CharDir + "NPC_Hidden.mat");
        foreach (var r in skin.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = ((mats[i] != null ? mats[i].name : "") + " " + r.name).ToLowerInvariant();
                bool lashes = n.Contains("eyelash") || n.Contains("eyeleash");
                bool isHair = mats[i] != null && mats[i].name.ToLowerInvariant().Contains("hair");
                if (lashes && !isHair && hidden != null) { mats[i] = hidden; changed = true; }
                else if (isHair && hair != null) { mats[i] = hair; changed = true; }
                else if (mats[i] != null)
                {
                    // Body / clothes: material with the textures pulled out of the FBX (the
                    // embedded ones show up plain white in Unity).
                    var own = AssetDatabase.LoadAssetAtPath<Material>($"{CharDir}{model}/{mats[i].name}.mat");
                    if (own != null && own != mats[i]) { mats[i] = own; changed = true; }
                }
            }
            if (changed) { Undo.RecordObject(r, "Apply NPC skin"); r.sharedMaterials = mats; }
        }
    }

    static bool VisualBounds(Transform t, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    static void Say(string msg) => EditorUtility.DisplayDialog("Team12", msg, "OK");
}
#endif
