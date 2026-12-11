"""
Downloads the CC0 assets used by Focus Craft from Poly Haven (https://polyhaven.com).
All Poly Haven assets are CC0 (public domain): free for any use, no attribution required.

Usage:  python Tools/download_polyhaven.py
Files go to Assets/ThirdParty/PolyHaven/{Models,Textures,HDRI}. Already-downloaded files are skipped.
"""
import json
import os
import sys
import urllib.request
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "ThirdParty", "PolyHaven")
API = "https://api.polyhaven.com/files/"
HEADERS = {"User-Agent": "FocusCraft-AssetFetcher/1.0"}

MODELS = [
    # Room (starter)
    "metal_office_desk", "mid_century_lounge_chair", "vintage_day_bed", "classic_laptop", "desk_lamp_arm_01",
    "wall_clock", "modern_ceiling_lamp_01", "standing_chalkboard_01", "stationery_supplies", "potted_plant_04",
    # Shop
    "potted_plant_02", "wooden_display_shelves_01", "decorative_book_set_01", "modern_arm_chair_01", "sofa_02",
    "modern_coffee_table_01", "television_02", "gaming_console", "dartboard", "ceiling_fan", "chess_set",
    "rubber_duck_toy", "drawer_cabinet", "hanging_picture_frame_01", "boombox", "throw_pillows_01",
    # Break Run
    "Television_01", "alarm_clock_01", "wooden_crate_02", "painted_wooden_bench", "street_lamp_01",
    "shrub_02", "shrub_04", "fern_02", "planter_box_01",
]
MODEL_RES = "1k"

TEXTURES = [
    "herringbone_parquet", "laminate_floor_02", "concrete_floor_painted", "marble_tiles", "rectangular_parquet",
    "painted_plaster_wall", "beige_wall_001", "concrete_block_wall", "plastered_wall_03", "brick_wall_08",
    "fabric_pattern_07", "wood_cabinet_worn_long", "leafy_grass", "gravel_road", "grass_path_2",
]
TEXTURE_MAPS = ["Diffuse", "nor_gl", "Rough", "AO"]
TEXTURE_RES = "2k"

HDRIS = ["rolling_hills", "greenwich_park_02", "cobblestone_street_night"]
HDRI_RES = "2k"


def get_json(url):
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.load(r)


def download(url, path):
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return 0
    os.makedirs(os.path.dirname(path), exist_ok=True)
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=120) as r, open(path + ".part", "wb") as f:
        f.write(r.read())
    os.replace(path + ".part", path)
    return os.path.getsize(path)


def model_jobs(asset):
    files = get_json(API + asset)
    fbx = files["fbx"][MODEL_RES]["fbx"]
    folder = os.path.join(ROOT, "Models", asset)
    jobs = [(fbx["url"], os.path.join(folder, os.path.basename(fbx["url"])))]
    for rel, info in fbx.get("include", {}).items():
        jobs.append((info["url"], os.path.join(folder, rel)))
    return jobs


def texture_jobs(asset):
    files = get_json(API + asset)
    folder = os.path.join(ROOT, "Textures", asset)
    jobs = []
    for m in TEXTURE_MAPS:
        if m in files and TEXTURE_RES in files[m]:
            fmt = files[m][TEXTURE_RES]
            info = fmt.get("jpg") or fmt.get("png")
            jobs.append((info["url"], os.path.join(folder, os.path.basename(info["url"]))))
    return jobs


def hdri_jobs(asset):
    files = get_json(API + asset)
    info = files["hdri"][HDRI_RES]["hdr"]
    return [(info["url"], os.path.join(ROOT, "HDRI", os.path.basename(info["url"])))]


def main():
    jobs = []
    for builder, names in ((model_jobs, MODELS), (texture_jobs, TEXTURES), (hdri_jobs, HDRIS)):
        for name in names:
            try:
                jobs += builder(name)
            except Exception as e:
                print(f"!! could not list {name}: {e}", file=sys.stderr)

    total = 0
    with ThreadPoolExecutor(max_workers=8) as pool:
        for size in pool.map(lambda j: download(*j), jobs):
            total += size
    print(f"{len(jobs)} files, {total / 1048576:.1f} MB downloaded")

    with open(os.path.join(ROOT, "LICENSE.txt"), "w") as f:
        f.write("All assets in this folder come from Poly Haven (https://polyhaven.com) and are licensed CC0 (public domain).\n")


if __name__ == "__main__":
    main()
