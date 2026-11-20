"""Download every gallery album and photo from the live site into recovered-gallery/.

Usage: python tools/fetch-live-gallery.py [base-url]
Writes recovered-gallery/<album-slug>/<photo>.jpg plus recovered-gallery/manifest.json
"""
import json
import os
import re
import sys
import time
import urllib.request

BASE = (sys.argv[1] if len(sys.argv) > 1 else "https://rccgjc-001-site1.htempurl.com").rstrip("/")
UA = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 "
    "(KHTML, like Gecko) Chrome/122 Safari/537.36"
}
EXT = {"image/jpeg": ".jpg", "image/png": ".png", "image/webp": ".webp", "image/gif": ".gif"}


def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60)


def text(html):
    return re.sub(r"\s+", " ", re.sub(r"<[^>]+>", " ", html)).strip()


def main():
    index = get(BASE + "/Gallery").read().decode("utf-8", "replace")
    albums = sorted(set(re.findall(r'href="(/Gallery/Album/[^"]+)"', index)))
    print("albums found:", len(albums))

    root = "recovered-gallery"
    os.makedirs(root, exist_ok=True)
    manifest = []
    total_bytes = 0

    for path in albums:
        html = get(BASE + path).read().decode("utf-8", "replace")
        title_match = re.search(r"<h1[^>]*>(.*?)</h1>", html, re.S)
        title = text(title_match.group(1)) if title_match else path

        # keep each photo with the caption that follows it inside a figure/li
        photos = []
        for block in re.findall(r"<(?:figure|li|div)[^>]*>(?:(?!</?(?:figure|li)>).)*?</(?:figure|li)>", html, re.S):
            src = re.search(r'<img[^>]+src="(/Gallery/Photo/[^"]+)"', block)
            if not src:
                continue
            cap = re.search(r"<figcaption[^>]*>(.*?)</figcaption>", block, re.S)
            photos.append((src.group(1), text(cap.group(1)) if cap else ""))
        if not photos:
            photos = [(p, "") for p in re.findall(r'<img[^>]+src="(/Gallery/Photo/[^"]+)"', html)]

        seen = set()
        unique = []
        for src, cap in photos:
            if src in seen:
                continue
            seen.add(src)
            unique.append((src, cap))

        slug_dir = re.sub(r"[^a-z0-9]+", "-", path.rsplit("/", 1)[1].lower()).strip("-")[:60] or "album"
        folder = os.path.join(root, slug_dir)
        os.makedirs(folder, exist_ok=True)

        saved = []
        for src, caption in unique:
            slug = src.rsplit("/", 1)[1]
            try:
                response = get(BASE + src)
                ctype = (response.headers.get("Content-Type") or "").split(";")[0].strip().lower()
                data = response.read()
                name = re.sub(r"[^A-Za-z0-9._-]+", "-", slug)[:80] or "photo"
                name += EXT.get(ctype, ".jpg")
                dest = os.path.join(folder, name)
                with open(dest, "wb") as handle:
                    handle.write(data)
                total_bytes += len(data)
                saved.append(
                    {
                        "slug": slug,
                        "file": dest.replace(os.sep, "/"),
                        "bytes": len(data),
                        "type": ctype,
                        "caption": caption,
                    }
                )
            except Exception as error:  # keep going so one bad photo does not stop the archive
                saved.append({"slug": slug, "caption": caption, "error": str(error)})
            time.sleep(0.15)

        manifest.append(
            {"album": title, "path": path, "folder": folder.replace(os.sep, "/"), "photos": saved}
        )
        print(f"{len(saved):3d} photos | {title[:64]}")

    with open(os.path.join(root, "manifest.json"), "w", encoding="utf-8") as handle:
        json.dump(manifest, handle, indent=2, ensure_ascii=False)

    downloaded = sum(1 for entry in manifest for photo in entry["photos"] if "file" in photo)
    failed = sum(1 for entry in manifest for photo in entry["photos"] if "error" in photo)
    print("downloaded:", downloaded, "| failed:", failed, "| bytes:", total_bytes)


if __name__ == "__main__":
    main()
