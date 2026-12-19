#!/usr/bin/env python3
"""
Downloads the Poly Haven (CC0) models and textures the Team12 decoration tools use,
and converts them for Unity's Built-in "Standard" shader:
  <name>_albedo.(jpg|png)   colour (+ alpha for leaves -> PNG)
  <name>_normal.jpg         OpenGL normal map
  <name>_ms.png             R = metallic, A = smoothness (1 - roughness)
Output: Assets/_Team12/PolyHaven/<asset>/...  plus manifest.json describing each asset.

Usage:  python3 Tools/polyhaven_fetch.py            (run from the repository root)
        python3 Tools/polyhaven_fetch.py name ...   only these assets; the rest of manifest.json is kept
Needs:  Python 3 + Pillow.  All Poly Haven assets are CC0 (no attribution required).
"""
import io, json, os, sys, urllib.request
from PIL import Image, ImageStat

ROOT = os.path.join("Assets", "_Team12", "PolyHaven")
RES = "1k"

# Models: material prefixes as Poly Haven names them ("" = single material).
MODELS = {
    "concrete_cat_statue": [""],
    "potted_plant_04": [""],
    "potted_plant_02": ["pot_", "leaves_"],
    "steel_frame_shelves_01": [""],
    "steel_frame_shelves_02": [""],
    "bar_chair_round_01": [""],
    "book_encyclopedia_set_01": ["cover_", "paper_"],
    "CashRegister_01": ["", "glass_"],
    "strawberry_chocolate_cake": [""],
    "carrot_cake": [""],
    "croissant": [""],
    "tea_set_01": [""],
    "metal_trash_can": [""],
    "lemon": [""],
    "yellow_onion": [""],
    "food_apple_01": [""],
    "food_avocado_01": [""],
    "wooden_cutting_board": [""],
    "hamburger_buns": [""],
    # storage room
    "cardboard_box_01": [""],
    "plastic_crate_01": [""],
    "russian_food_cans_01": [""],
    "long_life_food": [""],
    "Barrel_02": [""],
    "plastic_crate_03": [""],
    "CheeseBox_01": [""],
    "drain_cleaner": [""],
    "plastic_container": [""],
    "medical_box": [""],
    # VIP lounge
    "sofa_02": [""],
    "ArmChair_01": [""],
    "side_table_01": [""],
    "antique_ceramic_vase_01": [""],
    "wine_barrel_01": [""],
    # toilets
    "rubber_duck_toy": [""],
    "plunger": [""],
}
# Surface textures (albedo only + roughness for smoothness): used by the world-space wall/floor shader.
TEXTURES = ["concrete_wall_008", "brushed_concrete", "concrete", "concrete_wall_006", "marble_01", "long_white_tiles"]


def get(url):
    req = urllib.request.Request(url, headers={"User-Agent": "team12-unity-fetch"})
    with urllib.request.urlopen(req, timeout=120) as r:
        return r.read()


def api(asset):
    return json.loads(get(f"https://api.polyhaven.com/files/{asset}"))


def img(files, key):
    if key not in files:
        return None
    return Image.open(io.BytesIO(get(files[key][RES]["jpg"]["url"])))


def convert_set(files, asset, prefix, outdir):
    """Writes albedo / normal / metallic-smoothness for one material; returns its manifest entry."""
    def k(name):  # Poly Haven key for this material: "Diffuse" / "pot_diff" etc.
        if prefix == "":
            return {"diff": "Diffuse", "nor": "nor_gl", "arm": "arm", "rough": "Rough", "alpha": "alpha"}[name]
        return prefix + {"diff": "diff", "nor": "nor_gl", "arm": "arm", "rough": "rough", "alpha": "alpha"}[name]

    base = asset + ("_" + prefix.rstrip("_") if prefix else "")
    entry = {"name": base, "match": prefix.rstrip("_"), "cutout": False}

    diff = img(files, k("diff")).convert("RGB")
    alpha = img(files, k("alpha"))
    if alpha is not None:
        rgba = diff.copy()
        rgba.putalpha(alpha.convert("L").resize(diff.size))
        p = os.path.join(outdir, base + "_albedo.png"); rgba.save(p, optimize=True)
        entry["cutout"] = True
    else:
        p = os.path.join(outdir, base + "_albedo.jpg"); diff.save(p, quality=90)
    entry["albedo"] = os.path.basename(p)

    nor = img(files, k("nor"))
    if nor is not None:
        p = os.path.join(outdir, base + "_normal.jpg"); nor.convert("RGB").save(p, quality=92)
        entry["normal"] = os.path.basename(p)

    arm = img(files, k("arm"))
    if arm is not None:
        a = arm.convert("RGB").resize((512, 512))
        _, rough, metal = a.split()
        smooth = rough.point(lambda v: 255 - v)
        ms = Image.merge("RGBA", (metal, metal, metal, smooth))
        p = os.path.join(outdir, base + "_ms.png"); ms.save(p, optimize=True)
        entry["ms"] = os.path.basename(p)
    return entry


def main():
    only = set(sys.argv[1:])
    manifest = {"models": {}, "textures": {}}
    mpath = os.path.join(ROOT, "manifest.json")
    if only and os.path.exists(mpath):
        with open(mpath) as f:
            manifest = json.load(f)
    for asset, prefixes in MODELS.items():
        if only and asset not in only:
            continue
        print("model", asset)
        files = api(asset)
        outdir = os.path.join(ROOT, asset); os.makedirs(outdir, exist_ok=True)
        with open(os.path.join(outdir, asset + ".fbx"), "wb") as f:
            f.write(get(files["fbx"][RES]["fbx"]["url"]))
        manifest["models"][asset] = {"fbx": asset + ".fbx", "materials": [convert_set(files, asset, p, outdir) for p in prefixes]}
    for asset in TEXTURES:
        if only and asset not in only:
            continue
        print("texture", asset)
        files = api(asset)
        outdir = os.path.join(ROOT, "Surfaces"); os.makedirs(outdir, exist_ok=True)
        diff = img(files, "Diffuse").convert("RGB")
        diff.save(os.path.join(outdir, asset + "_albedo.jpg"), quality=90)
        rough = img(files, "Rough")
        avg = ImageStat.Stat(rough.convert("L")).mean[0] / 255.0 if rough else 0.6
        manifest["textures"][asset] = {"albedo": asset + "_albedo.jpg", "smoothness": round(1.0 - avg, 2)}
    with open(os.path.join(ROOT, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=2)
    with open(os.path.join(ROOT, "CREDITS.txt"), "w") as f:
        f.write("All models and textures in this folder are from Poly Haven (https://polyhaven.com), "
                "licensed CC0 (public domain). Fetched with Tools/polyhaven_fetch.py.\n")
    print("done")


if __name__ == "__main__":
    sys.exit(main())
