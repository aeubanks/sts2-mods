#!/usr/bin/env python3
"""Helper to import & resize PackmasterCharacter assets into RandomSts1Mods/Packmaster/images/."""
import argparse
import os
import sys
from PIL import Image

SRC_ROOT = "/home/itg/src/PackmasterCharacter/src/main/resources/anniv5Resources/images"
DST_ROOT = "/home/itg/src/sts2-mods/RandomSts1Mods/Packmaster/images"


def _find_ci(directory: str, filename: str) -> str | None:
    exact = os.path.join(directory, filename)
    if os.path.exists(exact):
        return exact
    target = filename.lower()
    for entry in os.listdir(directory):
        if entry.lower() == target:
            return os.path.join(directory, entry)
    return None


def import_card(src_stem: str, dest_key: str) -> None:
    cards_dir = os.path.join(SRC_ROOT, "cards")
    small_src = _find_ci(cards_dir, f"{src_stem}.png")
    big_src = _find_ci(cards_dir, f"{src_stem}_p.png") or small_src
    if not small_src and not big_src:
        raise FileNotFoundError(f"Card art not found for '{src_stem}' in {cards_dir}")
    small_src = small_src or big_src

    out_small = os.path.join(DST_ROOT, "card_portraits", f"{dest_key}.png")
    out_big = os.path.join(DST_ROOT, "card_portraits", "big", f"{dest_key}.png")
    os.makedirs(os.path.dirname(out_small), exist_ok=True)
    os.makedirs(os.path.dirname(out_big), exist_ok=True)

    im_s = Image.open(small_src).convert("RGBA").resize((250, 190), Image.Resampling.LANCZOS)
    im_s.save(out_small, "PNG")
    im_b = Image.open(big_src).convert("RGBA").resize((500, 380), Image.Resampling.LANCZOS)
    im_b.save(out_big, "PNG")


def import_power(src_stem: str, dest_key: str) -> None:
    powers_dir = os.path.join(SRC_ROOT, "powers")
    src = (
        _find_ci(powers_dir, f"{src_stem}84.png")
        or _find_ci(powers_dir, f"{src_stem}Power84.png")
        or _find_ci(powers_dir, f"{src_stem}.png")
        or _find_ci(powers_dir, f"{src_stem}32.png")
        or _find_ci(powers_dir, f"{src_stem}Power32.png")
    )
    if not src:
        # Fallback: crop center square from matching card portrait
        cards_dir = os.path.join(SRC_ROOT, "cards")
        src = _find_ci(cards_dir, f"{src_stem}_p.png") or _find_ci(cards_dir, f"{src_stem}.png")
    if not src:
        raise FileNotFoundError(f"Power icon not found for '{src_stem}' in {powers_dir}")

    im = Image.open(src).convert("RGBA")
    if im.width != im.height:
        side = min(im.width, im.height)
        x0 = (im.width - side) // 2
        y0 = (im.height - side) // 2
        im = im.crop((x0, y0, x0 + side, y0 + side))

    out_small = os.path.join(DST_ROOT, "powers", f"{dest_key}.png")
    out_big = os.path.join(DST_ROOT, "powers", "big", f"{dest_key}.png")
    os.makedirs(os.path.dirname(out_small), exist_ok=True)
    os.makedirs(os.path.dirname(out_big), exist_ok=True)

    im.resize((64, 64), Image.Resampling.LANCZOS).save(out_small, "PNG")
    im.resize((256, 256), Image.Resampling.LANCZOS).save(out_big, "PNG")


def import_pack_icon(src_stem: str, dest_id: str) -> None:
    cards_dir = os.path.join(SRC_ROOT, "cards")
    hats_dir = os.path.join(SRC_ROOT, "hats")
    src = (
        _find_ci(cards_dir, f"{src_stem}Pack_p.png")
        or _find_ci(cards_dir, f"{src_stem}Pack.png")
        or _find_ci(cards_dir, f"{src_stem}_p.png")
        or _find_ci(cards_dir, f"{src_stem}.png")
        or _find_ci(hats_dir, f"{src_stem}PackHat.png")
        or _find_ci(hats_dir, f"{src_stem}Hat.png")
    )
    if not src:
        raise FileNotFoundError(f"Pack icon not found for '{src_stem}'")

    im = Image.open(src).convert("RGBA")
    if im.width != im.height:
        side = min(im.width, im.height)
        x0 = (im.width - side) // 2
        y0 = (im.height - side) // 2
        im = im.crop((x0, y0, x0 + side, y0 + side))

    out = os.path.join(DST_ROOT, "packs", f"{dest_id.lower()}.png")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    im.resize((94, 94), Image.Resampling.LANCZOS).save(out, "PNG")


def import_orb(src_stem: str, dest_key: str) -> None:
    orbs_dir = os.path.join(SRC_ROOT, "orbs")
    src = _find_ci(orbs_dir, f"{src_stem}.png") or _find_ci(orbs_dir, src_stem)
    if not src:
        raise FileNotFoundError(f"Orb icon not found for '{src_stem}' in {orbs_dir}")

    im = Image.open(src).convert("RGBA")
    out = os.path.join(DST_ROOT, "orbs", f"{dest_key}.png")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    im.resize((128, 128), Image.Resampling.LANCZOS).save(out, "PNG")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--card", action="append", default=[], help="SrcStem:dest_key")
    parser.add_argument("--power", action="append", default=[], help="SrcStem:dest_key")
    parser.add_argument("--pack", action="append", default=[], help="SrcStem:dest_id")
    parser.add_argument("--orb", action="append", default=[], help="SrcStem:dest_key")
    args = parser.parse_args()

    for spec in args.card:
        s, d = spec.split(":", 1)
        import_card(s, d)
    for spec in args.power:
        s, d = spec.split(":", 1)
        import_power(s, d)
    for spec in args.pack:
        s, d = spec.split(":", 1)
        import_pack_icon(s, d)
    for spec in args.orb:
        s, d = spec.split(":", 1)
        import_orb(s, d)
    print(f"Imported {len(args.card)} cards, {len(args.power)} powers, {len(args.pack)} packs, {len(args.orb)} orbs.")


if __name__ == "__main__":
    main()
