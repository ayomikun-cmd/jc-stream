"""Import recovered-gallery/ into the local site: one album per live album, photos copied
into App_Data/Gallery, rows inserted with sqlcmd.

Usage: python tools/import-live-gallery.py [--dry-run]
Safe to re-run: each album records its source path in the Description and is skipped if
that marker is already present. GalleryAlbums.Id is limited to 32 characters, so ids are
built from a shortened slug rather than the full one.
"""
import html
import json
import os
import re
import shutil
import subprocess
import sys
import time
import urllib.parse
import urllib.request

BASE = "https://rccgjc-001-site1.htempurl.com"
UA = {"User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/122 Safari/537.36"}
STORE = os.path.join("App_Data", "Gallery")
DRY = "--dry-run" in sys.argv
ARCHIVED_ON = "12 November 2026"


def sql(value):
    if value is None:
        return "NULL"
    return "N'" + str(value).replace("'", "''") + "'"


def clip(value, limit):
    value = (value or "").strip()
    return value[:limit]


def album_date(path, slug):
    """Prefers a machine-readable date from the live page, then the slug, then today."""
    try:
        page = urllib.request.urlopen(
            urllib.request.Request(BASE + path, headers=UA), timeout=45
        ).read().decode("utf-8", "replace")
        for pattern in (r'<time[^>]+datetime="([^"]+)"', r'"datePublished"\s*:\s*"([^"]+)"'):
            match = re.search(pattern, page)
            if match:
                return match.group(1)[:19].replace("T", " ")
    except Exception:
        pass
    iso = re.search(r"(\d{4})-(\d{2})-(\d{2})", slug)
    if iso:
        return f"{iso.group(1)}-{iso.group(2)}-{iso.group(3)} 00:00:00"
    months = {name: index for index, name in enumerate(
        ["january", "february", "march", "april", "may", "june", "july", "august",
         "september", "october", "november", "december"], start=1)}
    long_form = re.search(r"(\d{1,2})-([a-z]+)-(\d{4})", slug)
    if long_form and long_form.group(2) in months:
        return f"{long_form.group(3)}-{months[long_form.group(2)]:02d}-{int(long_form.group(1)):02d} 00:00:00"
    return "2026-11-12 00:00:00"


def short_id(slug, taken):
    base = re.sub(r"[^a-z0-9]+", "-", slug.lower()).strip("-")[:24].strip("-") or "album"
    candidate, counter = base, 1
    while candidate in taken:
        suffix = f"-{counter}"
        candidate = base[: 32 - len(suffix)] + suffix
        counter += 1
    return candidate


def unique_slug(slug, taken):
    """The seed albums already use "first-sunday-of-2026-..." and "our-church"."""
    if slug.lower() not in taken:
        return slug
    counter = 1
    while True:
        suffix = "-live" if counter == 1 else f"-live-{counter}"
        candidate = slug[: 180 - len(suffix)] + suffix
        if candidate.lower() not in taken:
            return candidate
        counter += 1


def query(statement):
    result = subprocess.run(
        ["sqlcmd", "-S", "(localdb)\\MSSQLLocalDB", "-d", "CovenantMedia", "-h", "-1", "-W",
         "-Q", "SET NOCOUNT ON; " + statement],
        capture_output=True, text=True, timeout=180,
    )
    return [line.strip() for line in result.stdout.splitlines() if line.strip()]


def run_sql(sql_file):
    """LocalDB sometimes stalls while opening a connection; restart it and retry."""
    for attempt in range(1, 4):
        result = subprocess.run(
            ["sqlcmd", "-S", "(localdb)\\MSSQLLocalDB", "-d", "CovenantMedia", "-f", "65001", "-b", "-i", sql_file],
            capture_output=True, text=True, timeout=300,
        )
        if result.returncode == 0:
            print("sqlcmd ok on attempt", attempt)
            return True
        print("sqlcmd failed on attempt", attempt, "-", (result.stderr or result.stdout).strip()[:200])
        subprocess.run(["sqllocaldb", "stop", "MSSQLLocalDB"], capture_output=True)
        subprocess.run(["sqllocaldb", "start", "MSSQLLocalDB"], capture_output=True)
        time.sleep(6)
    return False


def relink(manifest):
    """Copies the files for albums that are already in the database but whose photos are
    missing from App_Data/Gallery (for example after the folder was cleaned)."""
    rows = query("SELECT Id + '|' + Slug + '|' + ISNULL(Description,'') FROM GalleryAlbums")
    by_marker = {}
    for row in rows:
        parts = row.split("|")
        if len(parts) >= 3:
            by_marker[parts[2]] = (parts[0], parts[1])

    copied = 0
    for album in manifest:
        marker = f"Archived from {BASE}{album['path']} on {ARCHIVED_ON}."
        if marker not in by_marker:
            continue
        album_id = by_marker[marker][0]
        files = query(f"SELECT [File] FROM GalleryPhotos WHERE AlbumId = '{album_id}' ORDER BY SortOrder")
        sources = [photo for photo in album["photos"] if "file" in photo]
        for name, photo in zip(files, sources):
            destination = os.path.join(STORE, name)
            if not os.path.exists(destination):
                shutil.copyfile(photo["file"], destination)
                copied += 1
    print("files restored:", copied)


def main():
    manifest = json.load(open(os.path.join("recovered-gallery", "manifest.json"), encoding="utf-8"))
    if "--relink" in sys.argv:
        relink(manifest)
        return
    taken_ids = set(query("SELECT Id FROM GalleryAlbums"))
    taken_slugs = {slug.lower() for slug in query("SELECT Slug FROM GalleryAlbums")}
    descriptions = set(query("SELECT ISNULL(Description,'') FROM GalleryAlbums"))

    statements = []
    copied = 0
    imported_albums = 0

    for album in manifest:
        path = album["path"]
        marker = f"Archived from {BASE}{path} on {ARCHIVED_ON}."
        if marker in descriptions:
            print("skip (already imported):", urllib.parse.unquote(path.rsplit("/", 1)[1])[:60])
            continue

        slug = urllib.parse.unquote(path.rsplit("/", 1)[1])[:180]
        slug = unique_slug(slug, taken_slugs)
        taken_slugs.add(slug.lower())
        title = clip(html.unescape(album["album"]), 120)
        album_id = short_id(slug, taken_ids)
        taken_ids.add(album_id)
        photos = [photo for photo in album["photos"] if "file" in photo]
        date = album_date(path, slug)

        statements.append(
            "INSERT INTO GalleryAlbums (Id, Title, [Date], Published, Description, CoverPhotoId, Slug) VALUES ("
            f"{sql(album_id)}, {sql(title)}, '{date}', 1, {sql(marker)}, "
            f"{sql(album_id + '-1')}, {sql(slug)});"
        )

        for index, photo in enumerate(photos, start=1):
            extension = os.path.splitext(photo["file"])[1].lower() or ".jpg"
            target = f"{album_id}-{index}{extension}"
            caption = clip(html.unescape(photo.get("caption") or ""), 300) or title
            statements.append(
                "INSERT INTO GalleryPhotos (Id, AlbumId, [File], Caption, AltText, Seed, SortOrder) VALUES ("
                f"{sql(album_id + '-' + str(index))}, {sql(album_id)}, {sql(target)}, "
                f"{sql(caption)}, {sql(caption)}, 0, {index - 1});"
            )
            if not DRY:
                shutil.copyfile(photo["file"], os.path.join(STORE, target))
            copied += 1

        imported_albums += 1
        print(f"{len(photos):3d} photos | {title[:60]}")

    print("albums to import:", imported_albums, "| photos:", copied)
    if DRY or not statements:
        return

    os.makedirs(".import", exist_ok=True)
    sql_file = os.path.join(".import", "gallery.sql")
    with open(sql_file, "w", encoding="utf-8") as handle:
        handle.write("SET NOCOUNT ON;\n")
        handle.write("\n".join(statements))
        handle.write("\n")
    if not run_sql(sql_file):
        print("IMPORT FAILED - files are copied, run again once the database answers")
        sys.exit(1)


if __name__ == "__main__":
    main()
