#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pictures on the restaurant walls, every picture hung only once:
///   - the six cat posters (Tools/make_cat_posters.py), in thin black frames
///   - public-domain museum paintings (Tools/fetch_paintings.py, The Met Open Access, CC0) in gilt frames
///     with a dark liner, a brass picture light above and a small museum label beside them.
/// The dining area, VIP and the counter area get the paintings first (the counter's 1.5x bigger), the toilets
/// the cat posters first.
/// A picture only goes where nothing else is in front of the wall (mirrors, shelves, signs, cat climbing
/// steps, anything put there by hand), so it never covers or cuts through other decoration.
///
/// Decorate Restaurant hangs them as part of the full rebuild. Tools > Team12 > Rehang Wall Art changes
/// only the pictures and leaves everything else in the scene alone (also things added by hand).
/// </summary>
public static partial class Team12DecorBuilder
{
    const string PaintingDir = "Assets/_Team12/Textures/Paintings";

    [System.Serializable] class PaintingInfo { public string file, title, artist, date, url; }
    [System.Serializable] class PaintingList { public PaintingInfo[] items; }

    class ArtPiece
    {
        public Texture2D tex;
        public bool painting;
        public string title, artist, date;
        public float Aspect => tex != null && tex.height > 0 ? (float)tex.width / tex.height : 0.75f;
    }

    static void LoadArt(out List<ArtPiece> paintings, out List<ArtPiece> cats)
    {
        cats = new List<ArtPiece>();
        for (int i = 1; i <= 6; i++)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PosterDir}/cat_poster_{i}.png");
            if (tex != null) cats.Add(new ArtPiece { tex = tex });
        }
        paintings = new List<ArtPiece>();
        string json = Path.Combine(PaintingDir, "paintings.json");
        if (!File.Exists(json)) return;
        var list = JsonUtility.FromJson<PaintingList>(File.ReadAllText(json));
        if (list?.items == null) return;
        foreach (var it in list.items)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PaintingDir}/{it.file}");
            if (tex != null) paintings.Add(new ArtPiece { tex = tex, painting = true, title = it.title, artist = it.artist, date = it.date });
        }
    }

    /// <summary>Boxes of everything drawn in the scene, to keep pictures off anything in front of a wall.</summary>
    static List<Bounds> SceneObstacles(Transform skip)
    {
        var list = new List<Bounds>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (skip != null && r.transform.IsChildOf(skip)) continue;
            var b = r.bounds;
            if (b.size.x > 12f || b.size.z > 12f) continue;   // floors, ceilings, long walls: checked separately
            if (r.name.StartsWith("Extension") || r.name.StartsWith("WallTiles") || r.name.StartsWith("TileTrim")) continue;
            list.Add(b);
        }
        return list;
    }

    /// <summary>The space a picture of w x h needs in front of a wall face (frame margin and 0.45 m deep).</summary>
    static Bounds PictureSpace(WallFace f, float along, float w, float h, float y, float k)
    {
        Vector3 c = f.center + f.along * along + f.normal * 0.25f * k; c.y = y;
        Vector3 size = f.along * (w + 0.2f * k) + f.normal * 0.45f * k;
        return new Bounds(c, new Vector3(Mathf.Abs(size.x) + 0.001f, h + 0.25f * k, Mathf.Abs(size.z) + 0.001f));
    }

    /// <summary>Hangs every picture once. Returns how many were hung.</summary>
    static int HangWallArt(Transform art, List<WallFace> faces, float panelTop, float k, Material black,
                           List<(WallFace face, float along)> used, List<string> log)
    {
        LoadArt(out var paintings, out var cats);
        // Pictures that stay on the walls (hand-placed ones, see IsKeptPicture) are obstacles, and their
        // paintings are not hung a second time.
        var obstacles = SceneObstacles(null);
        var kept = new HashSet<Texture>();
        foreach (var r in art.GetComponentsInChildren<Renderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null) kept.Add(r.sharedMaterial.mainTexture);
        paintings.RemoveAll(pc => kept.Contains(pc.tex));
        cats.RemoveAll(pc => kept.Contains(pc.tex));
        var pictures = art.Find("Pictures");
        if (pictures == null) pictures = Child(art, "Pictures");
        var gilt = Solid("Decor_GiltFrame", new Color(0.78f, 0.6f, 0.28f), 0.9f, 0.62f);
        var liner = Solid("Decor_FrameLiner", new Color(0.12f, 0.09f, 0.07f), 0f, 0.3f);
        var brass = Solid("Decor_Brass", new Color(0.83f, 0.65f, 0.36f), 0.85f, 0.75f);
        var lamp = Glow("Decor_PictureLight", new Color(1f, 0.85f, 0.6f), 2.5f);
        var card = Solid("Decor_LabelCard", new Color(0.95f, 0.94f, 0.9f), 0f, 0.2f);
        int hungPaintings = 0, hungCats = 0;

        var sorted = new List<WallFace>(faces);
        sorted.Sort((a, b) => b.length.CompareTo(a.length));
        foreach (var f in sorted)
        {
            if (paintings.Count + cats.Count == 0) break;
            if (f.zone == "Kichen" || f.zone == "StorageArea") continue;
            bool fancy = f.zone == "SeatArea" || f.zone == "VIPArea" || f.zone == "PayArea";
            // The counter area's walls get bigger paintings (1.5x): fewer, larger feature pictures.
            float big = f.zone == "PayArea" ? 1.5f : 1f;
            int slots = Mathf.Clamp(Mathf.FloorToInt(f.length / (3.6f * big * k)), 1, 4);
            for (int s = 0; s < slots; s++)
            {
                var queue = fancy ? (paintings.Count > 0 ? paintings : cats) : (cats.Count > 0 ? cats : paintings);
                if (queue.Count == 0) break;
                var piece = queue[0];
                float w, h;
                if (piece.painting)
                {
                    h = 1.15f * big * k; w = h * piece.Aspect;
                    if (w > 1.6f * big * k) { w = 1.6f * big * k; h = w / piece.Aspect; }
                }
                else { w = 0.9f * k; h = 1.2f * k; }
                float y = panelTop + 0.4f * k + h * 0.5f;
                float along = ((s + 0.5f) / slots - 0.5f) * f.length;
                if (Mathf.Abs(along) + w * 0.5f + 0.25f * k > f.length * 0.5f) continue;

                bool near = false;
                foreach (var u in used)
                    if (u.face.wall == f.wall && u.face.normal == f.normal && Mathf.Abs(u.along - along) < 2.2f * big * k) near = true;
                if (near || !FreeSpot(f, along, w, h, y, f.wall)) continue;
                var space = PictureSpace(f, along, w, h, y, k);
                bool blocked = false;
                foreach (var b in obstacles) if (b.Intersects(space)) { blocked = true; break; }
                if (blocked) continue;

                if (piece.painting)
                {
                    Painting(pictures, $"Painting_{hungPaintings + 1}", f, along, w, h, y, piece, gilt, liner, brass, lamp, card, k);
                    hungPaintings++;
                }
                else
                {
                    Framed(pictures, $"Poster_{hungCats + 1}", f, along, w, h, y, PosterMat(piece.tex), black, k);
                    hungCats++;
                }
                queue.RemoveAt(0);
                used.Add((f, along));
                obstacles.Add(space);
            }
        }
        log.Add($"牆上的畫：名畫 {hungPaintings} 幅（金框、畫燈、名牌）、貓咪海報 {hungCats} 張，每張只掛一次"
              + (paintings.Count + cats.Count > 0 ? $"（還有 {paintings.Count + cats.Count} 張沒位置掛）" : ""));
        return hungPaintings + hungCats;
    }

    /// <summary>Museum painting: gilt frame, dark liner, the picture, a picture light above and a label card.</summary>
    static void Painting(Transform parent, string name, WallFace f, float along, float w, float h, float y, ArtPiece piece,
                         Material gilt, Material liner, Material brass, Material lamp, Material card, float k)
    {
        var g = Child(parent, name);
        Vector3 c = f.center + f.along * along; c.y = y;
        g.position = c;
        g.rotation = Quaternion.LookRotation(-f.normal);   // local -z faces the room
        float frame = 0.09f * k, lin = 0.035f * k;
        var outer = Cube("Frame", g, new Vector3(0f, 0f, -0.03f * k), new Vector3(w + (frame + lin) * 2f, h + (frame + lin) * 2f, 0.06f * k), gilt);
        Cube("FrameLip", g, new Vector3(0f, 0f, -0.065f * k), new Vector3(w + (frame + lin) * 2f - 0.04f * k, h + (frame + lin) * 2f - 0.04f * k, 0.012f * k), gilt);
        Cube("Liner", g, new Vector3(0f, 0f, -0.072f * k), new Vector3(w + lin * 2f, h + lin * 2f, 0.01f * k), liner);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.name = "Canvas";
        quad.transform.SetParent(g, false);
        quad.transform.localPosition = new Vector3(0f, 0f, -0.079f * k);
        quad.transform.localScale = new Vector3(w, h, 1f);
        quad.GetComponent<Renderer>().sharedMaterial = PosterMat(piece.tex);

        // Brass picture light over the top of the frame.
        float top = h * 0.5f + frame + lin;
        Cube("LightArm", g, new Vector3(0f, top + 0.08f * k, -0.08f * k), new Vector3(0.03f * k, 0.03f * k, 0.16f * k), brass);
        Cube("LightHood", g, new Vector3(0f, top + 0.08f * k, -0.17f * k), new Vector3(Mathf.Min(w * 0.6f, 0.7f * k), 0.05f * k, 0.07f * k), brass);
        Cube("LightGlow", g, new Vector3(0f, top + 0.054f * k, -0.17f * k), new Vector3(Mathf.Min(w * 0.6f, 0.7f * k) - 0.02f * k, 0.004f * k, 0.05f * k), lamp);
        var light = AddPoint(g, "PictureLight", g.TransformPoint(new Vector3(0f, top, -0.45f * k)), 1.8f * k, 0.55f, new Color(1f, 0.88f, 0.7f));
        light.transform.SetParent(g, true);

        // Museum label card beside the bottom right corner.
        if (string.IsNullOrEmpty(piece.title)) return;
        float cw = 0.3f * k, ch = 0.13f * k;
        var lab = Child(g, "Label");
        lab.localPosition = new Vector3(w * 0.5f + frame + lin + 0.06f * k + cw * 0.5f, -h * 0.5f + ch * 0.5f, -0.006f * k);
        lab.localRotation = Quaternion.identity;
        Cube("Card", lab, Vector3.zero, new Vector3(cw, ch, 0.006f * k), card);
        var cgo = new GameObject("Text", typeof(RectTransform));
        cgo.transform.SetParent(lab, false);
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)cgo.transform;
        float unit = 0.0005f * k;
        rt.localPosition = new Vector3(0f, 0f, -0.004f * k);
        rt.localRotation = Quaternion.identity;   // the card's -z faces the room, like the canvas
        rt.localScale = Vector3.one * unit;
        rt.sizeDelta = new Vector2(cw / unit * 0.9f, ch / unit * 0.85f);
        var t = new GameObject("Label", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
        t.transform.SetParent(cgo.transform, false);
        var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        string title = piece.title.Length > 46 ? piece.title.Substring(0, 44) + "…" : piece.title;
        t.text = $"<b>{piece.artist}</b>\n<i>{title}</i>\n{piece.date}";
        t.fontSize = 30; t.lineSpacing = 1.0f; t.supportRichText = true;
        t.color = new Color(0.12f, 0.12f, 0.12f); t.alignment = TextAnchor.MiddleLeft; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
    }

    /// <summary>Paintings from "Add 2 Paintings Where Scene View Looks" and "Add Paintings Beside Counter Bookshelf".</summary>
    static bool IsKeptPicture(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name.StartsWith("Painting_Aimed_") || t.name.StartsWith("Painting_Counter_")) return true;
        return false;
    }

    [MenuItem("Tools/Team12/Rehang Wall Art (paintings + cat posters, no repeats)")]
    static void RehangWallArtMenu()
    {
        var root = GameObject.Find(RootName);
        if (root == null) { EditorUtility.DisplayDialog("Team12", "找不到裝潢（Team12_Decor），請先執行 Decorate Restaurant。", "OK"); return; }
        var log = new List<string>();
        var zones = new Dictionary<string, Bounds>();
        foreach (var z in Zones)
        {
            var go = GameObject.Find(z);
            if (go != null && go.TryGetComponent<Renderer>(out var zr)) zones[z] = zr.bounds;
        }
        if (!zones.ContainsKey("PayArea")) { EditorUtility.DisplayDialog("Team12", "找不到 PayArea。", "OK"); return; }
        float floorY = zones["PayArea"].max.y;
        float k = SceneScale();
        var env = GameObject.Find("Enviroment");
        var walls = new List<Renderer>();
        if (env != null)
            foreach (var r in env.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("Cube")) walls.Add(r);
        var faces = FindWallFaces(walls, zones, k);

        // Take down the old pictures (also the older toilet posters), keep everything else, and keep the
        // paintings added by the two "Add ..." tools (they may have been moved or resized by hand).
        var art = root.transform.Find("WallArt");
        if (art == null) art = Child(root.transform, "WallArt");
        var old = new List<GameObject>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && !IsKeptPicture(t) && (t.name.StartsWith("Poster_") || t.name.StartsWith("Painting_") || t.name == "ToiletPoster"))
                old.Add(t.gameObject);
        foreach (var o in old) if (o != null) Undo.DestroyObjectImmediate(o);

        int n = HangWallArt(art, faces, floorY + 1.05f * k, k, Solid("Decor_MatteBlack", new Color(0.06f, 0.06f, 0.065f), 0.35f, 0.45f),
                            new List<(WallFace, float)>(), log);
        foreach (Transform p in art.Find("Pictures"))
            if (!IsKeptPicture(p)) Undo.RegisterCreatedObjectUndo(p.gameObject, "Rehang wall art");
        EditorSceneManager.MarkSceneDirty(root.scene);
        string msg = string.Join("\n", log) + "\n\n其他裝潢、手動加的東西、用 Add 工具加的畫（Painting_Aimed／Painting_Counter）都沒有動。記得按 Ctrl+S 存場景。";
        Debug.Log("[Team12] " + msg);
        EditorUtility.DisplayDialog("Team12", msg, "OK");
    }
    /// <summary>
    /// Tools > Team12 > Add Paintings Beside Counter Bookshelf: adds two large (1.5x) paintings on the counter-area
    /// wall just outside the kitchen, one each side of the bookshelf there. Only adds: the pictures already
    /// on the walls and everything else stay as they are. Uses paintings not on the walls yet. Running it
    /// again replaces just these two.
    /// </summary>
    [MenuItem("Tools/Team12/Add Paintings Beside Counter Bookshelf (adds 2, changes nothing else)")]
    static void AddCounterPaintingsMenu()
    {
        var root = GameObject.Find(RootName);
        if (root == null) { EditorUtility.DisplayDialog("Team12", "找不到裝潢（Team12_Decor）。", "OK"); return; }
        var zones = new Dictionary<string, Bounds>();
        foreach (var z in Zones)
        {
            var go = GameObject.Find(z);
            if (go != null && go.TryGetComponent<Renderer>(out var zr)) zones[z] = zr.bounds;
        }
        if (!zones.TryGetValue("PayArea", out var pay) || !zones.TryGetValue("Kichen", out var kitchen))
        { EditorUtility.DisplayDialog("Team12", "找不到 PayArea 或 Kichen。", "OK"); return; }
        float floorY = pay.max.y, k = SceneScale();

        // The bookshelf in the counter area nearest the kitchen.
        // (Inside the counter area if there is one there; otherwise the bookshelf nearest the kitchen.)
        Transform shelf = null, anyShelf = null; float best = float.MaxValue, bestAny = float.MaxValue;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("Bookshelf") || t.name.StartsWith("BookshelfBlocker")) continue;
            if (t.GetComponentInChildren<Renderer>() == null) continue;
            Vector3 p = t.position;
            float d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(kitchen.center.x, 0f, kitchen.center.z));
            if (d < bestAny) { bestAny = d; anyShelf = t; }
            if (p.x < pay.min.x || p.x > pay.max.x || p.z < pay.min.z || p.z > pay.max.z) continue;
            if (d < best) { best = d; shelf = t; }
        }
        if (shelf == null) shelf = anyShelf;
        if (shelf == null) { EditorUtility.DisplayDialog("Team12", "櫃檯區找不到書架。", "OK"); return; }
        var sb = BoundsOf(shelf.gameObject);

        // The wall it stands against.
        var env = GameObject.Find("Enviroment");
        var walls = new List<Renderer>();
        if (env != null)
            foreach (var r in env.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("Cube")) walls.Add(r);
        WallFace face = null; float faceDist = float.MaxValue;
        foreach (var f in FindWallFaces(walls, zones, k))
        {
            float along = Vector3.Dot(sb.center - f.center, f.along);
            if (Mathf.Abs(along) > f.length * 0.5f) continue;
            float d = Vector3.Dot(sb.center - f.center, f.normal);
            if (d < 0f || d > 1.2f * k) continue;
            if (d < faceDist) { faceDist = d; face = f; }
        }
        if (face == null) { EditorUtility.DisplayDialog("Team12", "找不到書架靠的那面牆。", "OK"); return; }

        // Take down only the two from an earlier run.
        var art = root.transform.Find("WallArt");
        if (art == null) art = Child(root.transform, "WallArt");
        var pictures = art.Find("Pictures");
        if (pictures == null) pictures = Child(art, "Pictures");
        foreach (var old in new[] { "Painting_Counter_L", "Painting_Counter_R" })
        {
            var o = pictures.Find(old);
            if (o != null) Undo.DestroyObjectImmediate(o.gameObject);
        }

        // Paintings not on any wall yet, landscape ones first.
        LoadArt(out var paintings, out _);
        var onWalls = new HashSet<Texture>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null) onWalls.Add(r.sharedMaterial.mainTexture);
        var free = paintings.FindAll(pc => !onWalls.Contains(pc.tex));
        free.Sort((a, b) => b.Aspect.CompareTo(a.Aspect));
        if (free.Count == 0) { EditorUtility.DisplayDialog("Team12", "所有名畫都已經掛在牆上了，沒有新的可以加。", "OK"); return; }

        var gilt = Solid("Decor_GiltFrame", new Color(0.78f, 0.6f, 0.28f), 0.9f, 0.62f);
        var liner = Solid("Decor_FrameLiner", new Color(0.12f, 0.09f, 0.07f), 0f, 0.3f);
        var brass = Solid("Decor_Brass", new Color(0.83f, 0.65f, 0.36f), 0.85f, 0.75f);
        var lamp = Glow("Decor_PictureLight", new Color(1f, 0.85f, 0.6f), 2.5f);
        var card = Solid("Decor_LabelCard", new Color(0.95f, 0.94f, 0.9f), 0f, 0.2f);
        var obstacles = SceneObstacles(null);
        float shelfAlong = Vector3.Dot(sb.center - face.center, face.along);
        float shelfHalf = Mathf.Abs(Vector3.Dot(sb.extents, face.along));
        float panelTop = floorY + 1.05f * k;
        var log = new List<string>();
        int placed = 0;
        foreach (var (side, name) in new[] { (-1f, "Painting_Counter_L"), (1f, "Painting_Counter_R") })
        {
            if (free.Count == 0) break;
            var piece = free[0];
            float h = 1.15f * 1.5f * k, w = h * piece.Aspect;
            if (w > 1.6f * 1.5f * k) { w = 1.6f * 1.5f * k; h = w / piece.Aspect; }
            float y = panelTop + 0.4f * k + h * 0.5f;
            bool done = false;
            for (int step = 0; step < 6 && !done; step++)
            {
                float along = shelfAlong + side * (shelfHalf + 0.5f * k + w * 0.5f + step * 0.4f * k);
                if (Mathf.Abs(along) + w * 0.5f + 0.25f * k > face.length * 0.5f) break;
                var space = PictureSpace(face, along, w, h, y, k);
                bool blocked = false;
                foreach (var b in obstacles) if (b.Intersects(space)) { blocked = true; break; }
                if (blocked) continue;
                Painting(pictures, name, face, along, w, h, y, piece, gilt, liner, brass, lamp, card, k);
                Undo.RegisterCreatedObjectUndo(pictures.Find(name).gameObject, "Add counter painting");
                obstacles.Add(space);
                free.RemoveAt(0);
                log.Add($"{(side < 0 ? "左" : "右")}：{piece.artist}《{piece.title}》");
                placed++;
                done = true;
            }
            if (!done) log.Add($"{(side < 0 ? "左" : "右")}邊沒有空位（被其他東西擋住）");
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        string msg = $"在書架左右加了 {placed} 幅大畫：\n" + string.Join("\n", log) + "\n\n其他畫和裝潢都沒有動。記得按 Ctrl+S 存場景。";
        Debug.Log("[Team12] " + msg);
        Selection.activeTransform = pictures.Find("Painting_Counter_L") ?? pictures.Find("Painting_Counter_R") ?? shelf;
        EditorUtility.DisplayDialog("Team12", msg, "OK");
    }
    /// <summary>
    /// Tools > Team12 > Add 2 Paintings Where Scene View Looks: point the middle of the Scene view at a wall
    /// (a bookshelf or anything in front of it is fine), then run this: two large (1.5x) paintings go on that
    /// wall, one each side of the point you aimed at. Adds only, never moves or removes anything; uses paintings
    /// not on the walls yet. Ctrl+Z takes them down again.
    /// </summary>
    [MenuItem("Tools/Team12/Add 2 Paintings Where Scene View Looks (adds 2, changes nothing else)")]
    static void AddPaintingsWhereLookingMenu()
    {
        var root = GameObject.Find(RootName);
        var view = SceneView.lastActiveSceneView;
        if (root == null || view == null || view.camera == null)
        { EditorUtility.DisplayDialog("Team12", "請先打開 Scene 視窗，並確認場景裡有裝潢（Team12_Decor）。", "OK"); return; }
        var zones = new Dictionary<string, Bounds>();
        foreach (var z in Zones)
        {
            var go = GameObject.Find(z);
            if (go != null && go.TryGetComponent<Renderer>(out var zr)) zones[z] = zr.bounds;
        }
        if (!zones.TryGetValue("PayArea", out var pay)) { EditorUtility.DisplayDialog("Team12", "找不到 PayArea。", "OK"); return; }
        float floorY = pay.max.y, k = SceneScale();

        // What the middle of the Scene view looks at: the first wall behind anything in the way.
        var env = GameObject.Find("Enviroment");
        var walls = new List<Renderer>();
        if (env != null)
            foreach (var r in env.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("Cube")) walls.Add(r);
        var cam = view.camera.transform;
        var ray = new Ray(cam.position, cam.forward);
        Renderer hitWall = null; float hitDist = float.MaxValue; Vector3 hitPoint = default;
        foreach (var w in walls)
            if (w.bounds.IntersectRay(ray, out float d) && d < hitDist) { hitDist = d; hitWall = w; hitPoint = ray.GetPoint(d); }
        if (hitWall == null) { EditorUtility.DisplayDialog("Team12", "Scene 視窗正中間沒有對到牆。請把畫面中間對準要掛畫的牆再試一次。", "OK"); return; }
        WallFace face = null; float faceDist = float.MaxValue;
        foreach (var f in FindWallFaces(walls, zones, k))
        {
            if (f.wall != hitWall || Vector3.Dot(cam.forward, f.normal) > 0f) continue;   // the side facing the camera
            float d = Mathf.Abs(Vector3.Dot(hitPoint - f.center, f.normal));
            if (d < faceDist) { faceDist = d; face = f; }
        }
        if (face == null)
        {
            // A wall that isn't counted as part of an area (e.g. a corridor): take the side facing the camera.
            var wb = hitWall.bounds;
            bool thinX = wb.size.x < wb.size.z;
            Vector3 nrm = thinX ? new Vector3(-Mathf.Sign(cam.forward.x), 0f, 0f) : new Vector3(0f, 0f, -Mathf.Sign(cam.forward.z));
            float thick = thinX ? wb.size.x : wb.size.z;
            Vector3 c = wb.center + nrm * thick * 0.5f; c.y = 0f;
            face = new WallFace { wall = hitWall, center = c, normal = nrm, along = thinX ? Vector3.forward : Vector3.right,
                                  length = thinX ? wb.size.z : wb.size.x, zone = "", exterior = false };
        }
        float aim = Vector3.Dot(hitPoint - face.center, face.along);

        var art = root.transform.Find("WallArt");
        if (art == null) art = Child(root.transform, "WallArt");
        var pictures = art.Find("Pictures");
        if (pictures == null) pictures = Child(art, "Pictures");

        LoadArt(out var paintings, out _);
        var onWalls = new HashSet<Texture>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null) onWalls.Add(r.sharedMaterial.mainTexture);
        var free = paintings.FindAll(pc => !onWalls.Contains(pc.tex));
        free.Sort((a, b) => b.Aspect.CompareTo(a.Aspect));
        if (free.Count == 0) { EditorUtility.DisplayDialog("Team12", "所有名畫都已經掛在牆上了，沒有新的可以加。", "OK"); return; }

        var gilt = Solid("Decor_GiltFrame", new Color(0.78f, 0.6f, 0.28f), 0.9f, 0.62f);
        var liner = Solid("Decor_FrameLiner", new Color(0.12f, 0.09f, 0.07f), 0f, 0.3f);
        var brass = Solid("Decor_Brass", new Color(0.83f, 0.65f, 0.36f), 0.85f, 0.75f);
        var lamp = Glow("Decor_PictureLight", new Color(1f, 0.85f, 0.6f), 2.5f);
        var card = Solid("Decor_LabelCard", new Color(0.95f, 0.94f, 0.9f), 0f, 0.2f);
        var obstacles = SceneObstacles(null);
        // Leave the middle free when something stands there (e.g. the bookshelf you aimed at).
        float middleHalf = 0.4f * k;
        foreach (var b in obstacles)
        {
            float bAlong = Vector3.Dot(b.center - face.center, face.along), bOut = Vector3.Dot(b.center - face.center, face.normal);
            if (bOut < 0f || bOut > 1.0f * k || b.max.y < floorY + 1.4f * k) continue;
            float half = Mathf.Abs(Vector3.Dot(b.extents, face.along));
            if (Mathf.Abs(bAlong - aim) < half) middleHalf = Mathf.Max(middleHalf, half - Mathf.Abs(bAlong - aim) + 0.3f * k);
        }
        // "Left" and "right" as seen from the Scene view.
        float rightSign = Vector3.Dot(cam.right, face.along) >= 0f ? 1f : -1f;
        float panelTop = floorY + 1.05f * k;
        int n = 1;
        while (pictures.Find($"Painting_Aimed_{n}") != null) n++;
        var log = new List<string>();
        var added = new List<GameObject>();
        foreach (var (side, label) in new[] { (-rightSign, "左"), (rightSign, "右") })
        {
            if (free.Count == 0) { log.Add($"{label}：沒有還沒掛過的名畫了"); break; }
            var piece = free[0];
            float h = 1.15f * 1.5f * k, w = h * piece.Aspect;
            if (w > 1.6f * 1.5f * k) { w = 1.6f * 1.5f * k; h = w / piece.Aspect; }
            float y = panelTop + 0.4f * k + h * 0.5f;
            bool done = false;
            for (int step = 0; step < 8 && !done; step++)
            {
                float along = aim + side * (middleHalf + 0.3f * k + w * 0.5f + step * 0.35f * k);
                if (Mathf.Abs(along) + w * 0.5f + 0.2f * k > face.length * 0.5f) break;
                var space = PictureSpace(face, along, w, h, y, k);
                bool blocked = false;
                foreach (var b in obstacles) if (b.Intersects(space)) { blocked = true; break; }
                if (blocked) continue;
                string name = $"Painting_Aimed_{n++}";
                Painting(pictures, name, face, along, w, h, y, piece, gilt, liner, brass, lamp, card, k);
                var go = pictures.Find(name).gameObject;
                Undo.RegisterCreatedObjectUndo(go, "Add paintings where Scene view looks");
                added.Add(go);
                obstacles.Add(space);
                free.RemoveAt(0);
                log.Add($"{label}：{piece.artist}《{piece.title}》");
                done = true;
            }
            if (!done && !log.Exists(l => l.StartsWith(label))) log.Add($"{label}：牆上這一邊沒有空位（被其他東西擋住或牆不夠長）");
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        if (added.Count > 0) Selection.objects = added.ToArray();
        string msg = $"在 Scene 視窗對準的牆上加了 {added.Count} 幅大畫：\n" + string.Join("\n", log)
                   + "\n\n其他畫和裝潢都沒有動。不滿意按 Ctrl+Z 復原；滿意記得 Ctrl+S。";
        Debug.Log("[Team12] " + msg);
        EditorUtility.DisplayDialog("Team12", msg, "OK");
    }
}
#endif
