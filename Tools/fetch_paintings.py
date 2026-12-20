#!/usr/bin/env python3
"""
Downloads public-domain paintings from The Metropolitan Museum of Art's Open Access collection
(CC0, free to use) for the "museum" pictures on the restaurant walls.

Output: Assets/_Team12/Textures/Paintings/painting_<n>.jpg  (longest side 1024 px)
        Assets/_Team12/Textures/Paintings/paintings.json  (title, artist, date, Met page for each)
Usage:  python3 Tools/fetch_paintings.py      (run from the repository root; needs Python 3 + Pillow)
Only works where collectionapi.metmuseum.org and images.metmuseum.org can be reached.
To change the pictures, edit WANTED below and run again.
"""
import io, json, os, sys, urllib.parse, urllib.request
from PIL import Image

OUT = os.path.join("Assets", "_Team12", "Textures", "Paintings")
API = "https://collectionapi.metmuseum.org/public/collection/v1"

# (words to search for, a word that must be in the artist's name, a word that must be in the title)
WANTED = [
    ("Wheat Field with Cypresses van Gogh", "Gogh", "Wheat Field"),
    ("The Dance Class Degas", "Degas", "Dance Class"),
    ("Under the Wave off Kanagawa Hokusai", "Hokusai", "Wave"),
    ("Young Woman with a Water Pitcher Vermeer", "Vermeer", "Pitcher"),
    ("The Harvesters Bruegel", "Bruegel", "Harvesters"),
    ("Self-Portrait with a Straw Hat van Gogh", "Gogh", "Straw Hat"),
    ("Irises van Gogh", "Gogh", "Irises"),
    ("Still Life with Apples and a Pot of Primroses Cezanne", "zanne", "Still Life"),
    ("Cat and spider Kuniyoshi", "", "Cat"),
    ("Aristotle with a Bust of Homer Rembrandt", "Rembrandt", "Aristotle"),
    ("Madame Georges Charpentier and Her Children Renoir", "Renoir", "Charpentier"),
    ("Circus Sideshow Seurat", "Seurat", "Circus"),
    ("Ia Orana Maria Gauguin", "Gauguin", "Orana"),
    ("Mont Sainte-Victoire Cezanne", "zanne", "Sainte-Victoire"),
    ("The Boulevard Montmartre on a Winter Morning Pissarro", "Pissarro", "Boulevard"),
    ("Oleanders van Gogh", "Gogh", "Oleanders"),
    ("The Monet Family in Their Garden at Argenteuil Manet", "Manet", "Garden"),
]


def get(url):
    req = urllib.request.Request(url, headers={"User-Agent": "team12-unity-fetch"})
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read()


def find(query, artist_word, title_word):
    # (/v1/search was retired in 2026; /v1.1/search is paginated)
    q = urllib.parse.urlencode({"q": query, "hasImages": "true", "limit": 40})
    ids = json.loads(get(f"{API.replace('/v1', '/v1.1')}/search?{q}")).get("objectIDs") or []
    for oid in ids[:40]:
        o = json.loads(get(f"{API}/objects/{oid}"))
        if not o.get("isPublicDomain") or not o.get("primaryImageSmall"):
            continue
        if artist_word and artist_word.lower() not in (o.get("artistDisplayName") or "").lower():
            continue
        if title_word.lower() not in (o.get("title") or "").lower():
            continue
        return o
    return None


def trim_dark_edges(im):
    """Cuts off the dark background some photos have round the painting (it would look like a second frame)."""
    g = im.convert("L")
    w, h = g.size
    px = g.load()
    def plain_dark(vals):  # dark and nearly the same all along (a background, not a dark painting)
        return sum(vals) / len(vals) < 45 and max(vals) - min(vals) < 40
    def dark_row(y): return plain_dark([px[x, y] for x in range(0, w, 4)])
    def dark_col(x): return plain_dark([px[x, y] for y in range(0, h, 4)])
    top, bottom, left, right = 0, h - 1, 0, w - 1
    while top < h // 4 and dark_row(top): top += 1
    while bottom > h * 3 // 4 and dark_row(bottom): bottom -= 1
    while left < w // 4 and dark_col(left): left += 1
    while right > w * 3 // 4 and dark_col(right): right -= 1
    m = 2  # a couple of pixels more, to lose the soft edge
    return im.crop((min(left + m, w // 4), min(top + m, h // 4), max(right - m + 1, w * 3 // 4), max(bottom - m + 1, h * 3 // 4)))


def main():
    os.makedirs(OUT, exist_ok=True)
    items = []
    for query, artist_word, title_word in WANTED:
        o = find(query, artist_word, title_word)
        if o is None:
            print("not found:", query)
            continue
        n = len(items) + 1
        im = trim_dark_edges(Image.open(io.BytesIO(get(o["primaryImageSmall"]))).convert("RGB"))
        im.thumbnail((1024, 1024))
        name = f"painting_{n}.jpg"
        im.save(os.path.join(OUT, name), quality=90)
        items.append({"file": name, "title": o.get("title", ""), "artist": o.get("artistDisplayName", ""),
                      "date": o.get("objectDate", ""), "url": o.get("objectURL", "")})
        print(name, "-", o.get("artistDisplayName"), "-", o.get("title"))
    with open(os.path.join(OUT, "paintings.json"), "w", encoding="utf-8") as f:
        json.dump({"items": items}, f, ensure_ascii=False, indent=2)
    with open(os.path.join(OUT, "CREDITS.txt"), "w", encoding="utf-8") as f:
        f.write("Public-domain paintings from The Metropolitan Museum of Art, Open Access (CC0).\n"
                "https://www.metmuseum.org/about-the-met/policies-and-documents/open-access\n\n")
        for it in items:
            f.write(f"{it['file']}: {it['artist']}, {it['title']} ({it['date']}) - {it['url']}\n")
    print("done:", len(items), "paintings")


if __name__ == "__main__":
    sys.exit(main())
