using UnityEngine;

/// <summary>
/// 防火裝：放在櫃檯區（火災警報旁）的衣架上，對準按 E 拿進背包，之後按 B 打開背包、按 1 穿上。
/// 場景裡沒有的話，GameManager 會在遊戲開始時自動在火災警報旁放一個（Spawn）；
/// 想換位置可以在 Play 前把一個 FireSuitPickup 物件放進場景（例如複製自動產生的那個）。
/// </summary>
public class FireSuitPickup : MonoBehaviour, IInteractable
{
    public string InteractionPrompt => Loc.T("按 E 拿防火裝（放進背包）", "Press E to take the fire suit (into your bag)");

    public bool CanInteract(InteractionController interactor) => true;

    public void Interact(InteractionController interactor)
    {
        var bag = interactor.GetComponentInParent<PlayerBackpack>();
        if (bag == null) bag = PlayerBackpack.Instance;
        if (bag == null) return;
        bag.GiveSuit();
        var gm = GameManager.Instance;
        if (gm != null) gm.ShowNotice(Loc.T("拿到防火裝！按 B 打開背包、按 1 穿上", "Got the fire suit! Press B for your bag, then 1 to put it on"), 4f);
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Build a coat stand with an orange fire suit and a helmet beside the fire alarm (the counter
    /// area), on free floor, facing into the room. k = scene scale (about 1.4).
    /// </summary>
    public static FireSuitPickup Spawn(Transform alarm, float k)
    {
        if (alarm == null) return null;
        Vector3 into = alarm.forward; into.y = 0f;                 // the alarm faces into the room
        if (into.sqrMagnitude < 0.01f) into = Vector3.back;
        into.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, into);

        // Floor under the alarm.
        Vector3 basePos = alarm.position + into * 0.6f * k;
        float floorY = alarm.position.y - 1.6f * k;
        if (Physics.Raycast(basePos, Vector3.down, out var hit, 4f * k, ~0, QueryTriggerInteraction.Ignore)) floorY = hit.point.y;

        // First free spot beside the alarm (either side, a bit further each try).
        Vector3 spot = new Vector3(basePos.x, floorY, basePos.z) + side * 1.3f * k;
        foreach (float d in new[] { 1.3f, -1.3f, 2.2f, -2.2f, 3.1f, -3.1f, 0.9f })
        {
            Vector3 p = new Vector3(basePos.x, floorY, basePos.z) + side * d * k;
            Vector3 half = new Vector3(0.35f, 0.9f, 0.35f) * k;
            if (!Physics.CheckBox(p + Vector3.up * (half.y + 0.05f * k), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            { spot = p; break; }
        }

        var root = new GameObject("FireSuitPickup");
        root.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(into));
        var pick = root.AddComponent<FireSuitPickup>();

        var steel = Mat(new Color(0.12f, 0.12f, 0.13f), 0.6f);
        var orange = Mat(new Color(0.95f, 0.42f, 0.08f), 0.2f);
        var stripe = Mat(new Color(0.95f, 0.95f, 0.75f), 0.5f, new Color(0.35f, 0.35f, 0.25f));
        var yellow = Mat(new Color(0.98f, 0.78f, 0.1f), 0.5f);

        // Stand: base plate, pole, cross bar.
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.45f, 0.02f, 0.45f), steel, k);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.85f, -0.05f), new Vector3(0.04f, 0.85f, 0.04f), steel, k);
        Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.62f, -0.05f), new Vector3(0.55f, 0.03f, 0.03f), steel, k);
        // Suit: jacket body, sleeves, trousers, reflective stripes.
        Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.3f, 0.02f), new Vector3(0.5f, 0.62f, 0.16f), orange, k);
        foreach (float sx in new[] { -1f, 1f })
        {
            Part(PrimitiveType.Cube, root.transform, new Vector3(sx * 0.3f, 1.27f, 0.02f), new Vector3(0.12f, 0.58f, 0.13f), orange, k);
            Part(PrimitiveType.Cube, root.transform, new Vector3(sx * 0.3f, 1.1f, 0.03f), new Vector3(0.13f, 0.05f, 0.14f), stripe, k);
            Part(PrimitiveType.Cube, root.transform, new Vector3(sx * 0.11f, 0.66f, 0.02f), new Vector3(0.18f, 0.62f, 0.15f), orange, k);
            Part(PrimitiveType.Cube, root.transform, new Vector3(sx * 0.11f, 0.5f, 0.03f), new Vector3(0.19f, 0.05f, 0.16f), stripe, k);
        }
        Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.18f, 0.03f), new Vector3(0.51f, 0.05f, 0.17f), stripe, k);
        Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.42f, 0.03f), new Vector3(0.51f, 0.05f, 0.17f), stripe, k);
        // Helmet on top.
        Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 1.78f, -0.02f), new Vector3(0.3f, 0.24f, 0.32f), yellow, k);
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.7f, -0.02f), new Vector3(0.38f, 0.01f, 0.4f), yellow, k);

        // One box for the interact ray (and so the player can't walk through it).
        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.95f, 0f) * k;
        box.size = new Vector3(0.7f, 1.9f, 0.45f) * k;
        return pick;
    }

    static void Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Material m, float k)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.name = type.ToString();
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos * k;
        go.transform.localScale = size * k;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Material Mat(Color c, float gloss, Color? emission = null)
    {
        var m = new Material(Shader.Find("Standard")) { color = c };
        m.SetFloat("_Glossiness", gloss);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }
}
