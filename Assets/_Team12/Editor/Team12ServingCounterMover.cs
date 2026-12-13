#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Team12 > Move Serving Counter Beside Stove
///
/// Moves the kitchen serving counter (出餐台) from the kitchen doorway to the free floor right
/// beside the stove (Kitchen_Oven_FireOrigin), together with what sits on it: the food plate and
/// the "收桌" drop zone (green floor marker). The stove and the fire points stay where they are.
/// Then it rebuilds the restaurant decoration (if present) so the heat lamps over the pass and the
/// kitchen units follow. Running it again re-picks the best side, so it is safe to repeat.
/// The scenario tool keeps these hand-placed positions when it is run again.
/// </summary>
public static class Team12ServingCounterMover
{
    [MenuItem("Tools/Team12/Move Serving Counter Beside Stove")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Say("請先停止 Play 再執行。"); return; }
        var root = GameObject.Find("Team12_FireScenario");
        if (root == null) { Say("找不到 Team12_FireScenario，請先執行 Setup Fire Scenario。"); return; }
        var counter = root.transform.Find("Kitchen_ServingCounter");
        var oven = root.transform.Find("Kitchen_Oven_FireOrigin");
        if (counter == null || oven == null) { Say("找不到出餐台 (Kitchen_ServingCounter) 或爐子 (Kitchen_Oven_FireOrigin)。"); return; }
        var tasks = root.transform.Find("ShiftTasks");
        var food = tasks != null ? tasks.Find("FoodPlate") : null;
        var zone = tasks != null ? tasks.Find("Task_ClearTable") : null;

        float k = 1.375f;
        var tz = zone != null ? zone.GetComponent<TaskDropZone>() : null;
        if (tz != null) k = Mathf.Max(0.1f, tz.size.x / 3f);

        if (!TryBounds(counter, out var cb) || !TryBounds(oven, out var ob)) { Say("出餐台或爐子沒有模型，無法計算位置。"); return; }
        float floorY = counter.position.y;

        // Kitchen floor area (the zone object is named "Kichen" in the scene).
        Bounds kz = new Bounds(ob.center, Vector3.one * 1000f);
        var kgo = GameObject.Find("Kichen");
        if (kgo != null && kgo.TryGetComponent<Renderer>(out var kr)) kz = kr.bounds;

        var fires = new List<Vector3>();
        var fireRoot = root.transform.Find("FireNodes");
        if (fireRoot != null) foreach (Transform f in fireRoot) fires.Add(f.position);

        // What may overlap the counter's new spot: the counter itself, the stove, the plate, the zone,
        // the decoration (it is rebuilt afterwards) and the floor.
        var decor = GameObject.Find(Team12DecorBuilder.RootName);
        bool Ignored(Collider c)
        {
            Transform t = c.transform;
            if (t.IsChildOf(counter) || t.IsChildOf(oven)) return true;
            if (food != null && t.IsChildOf(food)) return true;
            if (zone != null && t.IsChildOf(zone)) return true;
            if (decor != null && t.IsChildOf(decor.transform)) return true;
            if (kgo != null && t.IsChildOf(kgo.transform)) return true;
            return c.bounds.max.y <= floorY + 0.05f * k;   // floor slabs
        }

        Physics.SyncTransforms();
        Vector3 bestC = Vector3.zero; float bestScore = float.MaxValue; string bestSide = null;
        Vector3[] dirs = { Vector3.left, Vector3.back, Vector3.right, Vector3.forward };
        string[] sideNames = { "西側", "南側", "東側", "北側" };
        float gap = 0.12f * k;
        for (int i = 0; i < dirs.Length; i++)
        {
            Vector3 d = dirs[i];
            float reach = Mathf.Abs(Vector3.Dot(ob.extents, d)) + Mathf.Abs(Vector3.Dot(cb.extents, d)) + gap;
            Vector3 c = ob.center + d * reach; c.y = cb.center.y;

            // Stay inside the kitchen with room to walk round it.
            float margin = 0.9f * k;
            if (c.x - cb.extents.x < kz.min.x + margin || c.x + cb.extents.x > kz.max.x - margin ||
                c.z - cb.extents.z < kz.min.z + margin || c.z + cb.extents.z > kz.max.z - margin) continue;
            // Not on top of a fire point.
            bool onFire = false;
            foreach (var f in fires)
            {
                Vector3 df = f - c; df.y = 0f;
                if (Mathf.Abs(df.x) < cb.extents.x + 0.4f * k && Mathf.Abs(df.z) < cb.extents.z + 0.4f * k) { onFire = true; break; }
            }
            if (onFire) continue;
            // Free floor (plus an aisle round it).
            bool blocked = false;
            var half = new Vector3(cb.extents.x + 0.5f * k, cb.extents.y * 0.9f, cb.extents.z + 0.5f * k);
            foreach (var col in Physics.OverlapBox(new Vector3(c.x, floorY + cb.extents.y + 0.1f * k, c.z), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (!Ignored(col)) { blocked = true; break; }
            if (blocked) continue;

            // Prefer the side nearest where it was (towards the kitchen door and the dining room).
            Vector3 dd = c - cb.center; dd.y = 0f;
            float score = dd.magnitude;
            if (score < bestScore) { bestScore = score; bestC = c; bestSide = sideNames[i]; }
        }
        if (bestSide == null) { Say("爐子四周都沒有足夠的空地放出餐台。可以在 Scene 視窗手動拖動 Kitchen_ServingCounter。"); return; }

        Vector3 delta = bestC - cb.center; delta.y = 0f;
        foreach (var t in new[] { counter, food, zone })
        {
            if (t == null) continue;
            Undo.RecordObject(t, "Move serving counter");
            t.position += delta;
        }
        if (food != null && food.TryGetComponent<Rigidbody>(out var rb)) { Undo.RecordObject(rb, "Move serving counter"); rb.position = food.position; }
        EditorSceneManager.MarkSceneDirty(root.scene);

        string msg = $"出餐台已移到爐子{bestSide}的空地（移動了 {delta.magnitude:0.0} m），餐點、收空盤的綠圈也一起移過去。";
        if (decor != null)
        {
            Team12DecorBuilder.BuildMenu();   // heat lamps over the pass and the kitchen units follow the counter
            msg += "\n裝潢已自動重跑（保溫燈跟著出餐台）。";
        }
        Say(msg + "\n\n記得按 Ctrl+S 存檔。");
    }

    static bool TryBounds(Transform t, out Bounds b)
    {
        b = default;
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return true;
    }

    static void Say(string msg)
    {
        Debug.Log("[Team12] " + msg);
        EditorUtility.DisplayDialog("Team12", msg, "OK");
    }
}
#endif
