#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class Team12DecorBuilder
{
    [MenuItem("Tools/Team12/Build Entrance Courtyard")]
    public static void BuildEntranceCourtyard()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var front = GameObject.Find(RootName + "/Shopfront");
        if (!front) { Debug.LogWarning("Decorate the restaurant first."); return; }
        Courtyard(front.transform);
        EditorSceneManager.MarkSceneDirty(front.scene);
    }

    // The outdoor gap between PayArea and StorageArea is 10 m deep. Work in doorway
    // coordinates: +z goes outside, just as in GameManager.OpenDoorAndWin.
    static void Courtyard(Transform front)
    {
        var old = front.Find("EntranceCourtyard");
        Vector3 offset = old ? old.localPosition : Vector3.zero;
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var g = Child(front, "EntranceCourtyard");
        g.localPosition = offset;
        g.localRotation = Quaternion.Euler(0, 180, 0);
        g.gameObject.AddComponent<HideFromMiniMap>();
        Undo.RegisterCreatedObjectUndo(g.gameObject, "Build entrance courtyard");

        Material Existing(string id) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Decor_{id}.mat");
        var wood = Existing("Oak");
        var iron = Existing("MatteBlack");
        var gold = Existing("Brass");
        var glow = Existing("Bulb");
        var stone = Tri("Courtyard_Stone", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PH}/Surfaces/concrete_albedo.jpg"),
                        new Color(1f, 0.92f, 0.79f), 3.8f, 0.22f);
        var slate = Tri("Courtyard_Slate", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PH}/Surfaces/brushed_concrete_albedo.jpg"),
                        new Color(0.39f, 0.48f, 0.49f), 2.4f, 0.22f);
        var teal = Solid("Courtyard_Pine", new Color(0.075f, 0.24f, 0.22f), 0f, 0.32f);
        var models = LoadManifest();
        Vector3 At(float x, float y, float z) => g.TransformPoint(new Vector3(x, y, z));

        // A single continuous surface under the entire run, not individual physics tiles.
        // The inner edge is concealed by the threshold. Leave the indoor NavMesh alone.
        Cube("Paving", g, new Vector3(0, -0.106f, 5.1f), new Vector3(21.6f, 0.2f, 10.4f), stone);
        for (int i = -8; i <= 8; i++)
            Cube("Joint", g, new Vector3(i * 1.2f, -0.006f, 5.1f), new Vector3(0.016f, 0.003f, 10.2f), slate);
        for (int i = 1; i <= 8; i++)
            Cube("Joint", g, new Vector3(0, -0.006f, i * 1.2f), new Vector3(21.6f, 0.003f, 0.016f), slate);

        // A slatted garden wall, with a brass paw medallion facing the door.
        Cube("GardenWall", g, new Vector3(0, 2.65f, 10f), new Vector3(21.6f, 5.3f, 0.18f), teal);
        for (int i = -23; i <= 23; i++)
            Cube("Batten", g, new Vector3(i * 0.45f, 2.65f, 9.86f), new Vector3(0.095f, 5.3f, 0.12f), wood);
        var face = Quaternion.Euler(90, 0, 0);
        void Disc(float x, float y, float z, float d, Material m) =>
            Cyl("Medallion", g, new Vector3(x, y, z), new Vector3(d, 0.025f, d), m, face);
        Disc(0, 2.52f, 9.74f, 2.32f, gold);
        Disc(0, 2.52f, 9.70f, 2.2f, teal);
        Disc(0, 2.29f, 9.66f, 0.86f, gold);
        foreach (int side in new[] { -1, 1 })
        {
            Disc(side * 0.23f, 3f, 9.66f, 0.36f, gold);
            Disc(side * 0.60f, 2.71f, 9.66f, 0.32f, gold);
            Cube("Border", g, new Vector3(side * 1.8f, -0.005f, 5.1f), new Vector3(0.24f, 0.008f, 10.2f), slate);
            var bench = Child(g, "Bench");
            bench.localPosition = new Vector3(side * 3.55f, 0, 8.15f);
            foreach (float leg in new[] { -1f, 1f })
            {
                Cube("Leg", bench, new Vector3(leg, 0.30f, 0), new Vector3(0.105f, 0.6f, 0.72f), iron);
                Cube("Upright", bench, new Vector3(leg, 0.92f, 0.32f), new Vector3(0.08f, 0.95f, 0.08f), iron);
            }
            for (int i = 0; i < 4; i++)
            {
                Cube("Seat", bench, new Vector3(0, 0.64f, -0.32f + 0.18f * i), new Vector3(2.65f, 0.09f, 0.165f), wood);
                Cube("Back", bench, new Vector3(0, 0.86f + 0.16f * i, 0.24f), new Vector3(2.65f, 0.14f, 0.08f), wood);
            }
            OnFloor(g, models, "potted_plant_04", "Fern", At(side * 1.52f, 0, 8.5f), side * 48, 1.92f);
            OnFloor(g, models, "potted_plant_02", "Palm", At(side * 5.88f, 0, 8.3f), side * 72, 3.2f);
            OnFloor(g, models, "potted_plant_04", "Fern", At(side * 3.4f, 0, 2.3f), side * 95, 1.55f);
            float x = side * 2.45f;
            Cyl("LampBase", g, new Vector3(x, 0.09f, 5.2f), new Vector3(0.54f, 0.09f, 0.54f), iron);
            Cyl("Post", g, new Vector3(x, 1.69f, 5.2f), new Vector3(0.115f, 1.55f, 0.115f), iron);
            Cyl("Collar", g, new Vector3(x, 3.16f, 5.2f), new Vector3(0.38f, 0.07f, 0.38f), gold);
            Cyl("Lantern", g, new Vector3(x, 3.53f, 5.2f), new Vector3(0.39f, 0.30f, 0.39f), glow);
            Cyl("Shade", g, new Vector3(x, 3.88f, 5.2f), new Vector3(0.75f, 0.055f, 0.75f), iron);
            AddPoint(g, "WarmPool", At(x, 3.1f, 5.2f), 6f, 1.8f, LampColor);
        }
        AddPoint(g, "WallWash", At(0, 3.8f, 7.6f), 5f, 1.6f, FillColor);
    }
}
#endif
