#!/usr/bin/env python3
"""Renders FacilityLayout.json into one SVG floor plan per level (Assets/_Project/World/Documentation~/maps/).

Usage: python3 "Assets/_Project/World/Tools~/render_layout_map.py" [--layout PATH] [--out DIR]
Owner: world-environment. Pure standard library; deterministic output (safe to commit).
Legend: fill = zone, thick outline = critical path, double outline = safe room,
door ticks: green = open, red = locked (item/flag/power), orange = one-way/shortcut,
circles = vertical links (ladder/elevator), stars = story/scare triggers.
"""
import argparse
import html
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
DEFAULT_LAYOUT = ROOT / "Assets/_Project/World/Resources/World/FacilityLayout.json"
DEFAULT_OUT = ROOT / "Assets/_Project/World/Documentation~/maps"

ZONE_COLORS = [
    "#4e6b45", "#8a3b3b", "#8c7f62", "#5f8c8c", "#9a7155", "#5d6f99", "#6e5a8c",
    "#8c6b3a", "#7a6a4f", "#55524c", "#4f4c47", "#3f5560", "#4a4744", "#7d3f55", "#3d6b66",
]
LEVELS = [
    ("studio", "Prolog – Adas Studio, Velde (Zone z0_studio)", lambda r: r["zone"] == "zone.z0_studio"),
    ("surface", "Oberfläche – Wald, Fördergerüst, Schachthalle (Zone z1_headframe)", lambda r: r["zone"] == "zone.z1_headframe"),
    ("l1", "Ebene −1 (−540 m): Füllort, Schleuse, Empfang, Verwaltung, Quartiere, Kantine", lambda r: r["floor"] == -540),
    ("l2", "Ebene −2 (−560 m): Klinik, Probandenzimmer, Quiet Rooms, Probenlabor, Akten", lambda r: r["floor"] == -560),
    ("l3", "Ebene −3 (−575 m): Signal Lab, Korpus-Archiv, Sperrbereich INSCRIPTION", lambda r: r["floor"] == -575),
    ("l4", "Ebene −4 (−600 m): Stollen, Salzkavernen, Versorgung, Förderhalle", lambda r: r["floor"] == -600),
    ("l5", "Ebene −5 (−620 m): Resonance Chamber", lambda r: r["floor"] == -620),
    ("memory", "Erinnerungsräume (Zone z5_memory)", lambda r: r["zone"] == "zone.z5_memory"),
]
SCALE = 6.0
MARGIN = 40


def shared_edge(a, b):
    ax0, az0, ax1, az1 = a["rect"]
    bx0, bz0, bx1, bz1 = b["rect"]
    e = 0.01
    if abs(ax1 - bx0) < e or abs(ax0 - bx1) < e:
        x = ax1 if abs(ax1 - bx0) < e else ax0
        lo, hi = max(az0, bz0), min(az1, bz1)
        if hi - lo > e:
            return ("z", x, lo, hi)
    if abs(az1 - bz0) < e or abs(az0 - bz1) < e:
        z = az1 if abs(az1 - bz0) < e else az0
        lo, hi = max(ax0, bx0), min(ax1, bx1)
        if hi - lo > e:
            return ("x", z, lo, hi)
    return None


def render_level(layout, key, title, predicate):
    rooms = {r["id"]: r for r in layout["rooms"]}
    zone_index = {z["id"]: i for i, z in enumerate(layout["zones"])}
    zone_names = {z["id"]: z["name"] for z in layout["zones"]}
    level_rooms = [r for r in layout["rooms"] if predicate(r)]
    if not level_rooms:
        return None
    x0 = min(r["rect"][0] for r in level_rooms)
    z0 = min(r["rect"][1] for r in level_rooms)
    x1 = max(r["rect"][2] for r in level_rooms)
    z1 = max(r["rect"][3] for r in level_rooms)
    scale = SCALE if key not in ("surface", "l5") else (2.5 if key == "surface" else 4.0)
    width = max((x1 - x0) * scale + 2 * MARGIN, 1040)
    height = (z1 - z0) * scale + 2 * MARGIN + 110 + 18 * len({r["zone"] for r in level_rooms})

    def px(x):
        return MARGIN + (x - x0) * scale

    def pz(z):  # north up
        return MARGIN + 50 + (z1 - z) * scale

    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width:.0f}" height="{height:.0f}" '
           f'viewBox="0 0 {width:.0f} {height:.0f}" font-family="Helvetica, Arial, sans-serif">',
           f'<rect width="100%" height="100%" fill="#16181a"/>',
           f'<text x="{MARGIN}" y="28" fill="#e8e4da" font-size="18">THE HOLLOW BELOW – {html.escape(title)}</text>',
           f'<text x="{MARGIN}" y="48" fill="#8d8a82" font-size="11">'
           f'Raster 10 m · Norden oben · GREYBOX-PLAN, generiert aus FacilityLayout.json (World/Tools~/render_layout_map.py)</text>']

    # 10 m grid
    gx = math.floor(x0 / 10) * 10
    while gx <= x1:
        out.append(f'<line x1="{px(gx):.1f}" y1="{pz(z1):.1f}" x2="{px(gx):.1f}" y2="{pz(z0):.1f}" stroke="#24272a" stroke-width="1"/>')
        gx += 10
    gz = math.floor(z0 / 10) * 10
    while gz <= z1:
        out.append(f'<line x1="{px(x0):.1f}" y1="{pz(gz):.1f}" x2="{px(x1):.1f}" y2="{pz(gz):.1f}" stroke="#24272a" stroke-width="1"/>')
        gz += 10

    for r in sorted(level_rooms, key=lambda r: r["floor"]):
        rx0, rz0, rx1, rz1 = r["rect"]
        tags = set(r.get("tags", []))
        color = ZONE_COLORS[zone_index[r["zone"]] % len(ZONE_COLORS)]
        stroke = "#f2efe6" if "critical" in tags else "#0d0e0f"
        sw = 2.2 if "critical" in tags else 1
        dash = ' stroke-dasharray="5,3"' if "optional" in tags else ""
        out.append(f'<rect x="{px(rx0):.1f}" y="{pz(rz1):.1f}" width="{(rx1 - rx0) * scale:.1f}" height="{(rz1 - rz0) * scale:.1f}" '
                   f'fill="{color}" fill-opacity="0.78" stroke="{stroke}" stroke-width="{sw}"{dash}>'
                   f'<title>{html.escape(r["id"])} – {html.escape(r["name"])} (y={r["floor"]}, h={r["height"]}, {html.escape(r.get("light", ""))})</title></rect>')
        if "safe_room" in tags:
            out.append(f'<rect x="{px(rx0) + 3:.1f}" y="{pz(rz1) + 3:.1f}" width="{(rx1 - rx0) * scale - 6:.1f}" height="{(rz1 - rz0) * scale - 6:.1f}" '
                       f'fill="none" stroke="#7fe0a0" stroke-width="1.5"/>')
        label = r["id"].split(".", 1)[1].split("_", 1)[1] if "_" in r["id"] else r["id"]
        for long_name, short in (("subject_", "S"), ("quiet_room_", "QR"), ("room_", "Q"), ("security_", "sec_")):
            label = label.replace(long_name, short)
        fs = 9 if min(rx1 - rx0, rz1 - rz0) * scale > 30 else 7
        cx, cz = px((rx0 + rx1) / 2), pz((rz0 + rz1) / 2)
        rotate = (rz1 - rz0) > 2.2 * (rx1 - rx0) and (rx1 - rx0) * scale < 60
        transform = f' transform="rotate(-90 {cx:.1f} {cz:.1f})"' if rotate else ""
        out.append(f'<text x="{cx:.1f}" y="{cz + 3:.1f}" fill="#f5f2ea" font-size="{fs}" text-anchor="middle"{transform}>{html.escape(label)}</text>')
        if r["type"] == "stairwell":
            out.append(f'<text x="{cx + 12:.1f}" y="{cz + 3:.1f}" fill="#e0d27a" font-size="7" text-anchor="middle"{transform}>Treppe ab {r["floor"]:.0f} m</text>')

    for c in layout["connections"]:
        a, b = rooms[c["a"]], rooms[c["b"]]
        if not (predicate(a) or predicate(b)) or c["type"] == "transition":
            continue
        locked = bool(c.get("lock"))
        one_way = "reverse" in c
        color = "#e0483a" if locked else ("#f0a03a" if one_way else "#5fd27a")
        if c["type"] in ("ladder", "elevator", "hatch"):
            ox0, oz0 = max(a["rect"][0], b["rect"][0]), max(a["rect"][1], b["rect"][1])
            ox1, oz1 = min(a["rect"][2], b["rect"][2]), min(a["rect"][3], b["rect"][3])
            cx, cz = px((ox0 + ox1) / 2), pz((oz0 + oz1) / 2)
            out.append(f'<circle cx="{cx:.1f}" cy="{cz:.1f}" r="6" fill="none" stroke="{color}" stroke-width="2.5">'
                       f'<title>{html.escape(c["id"])} ({c["type"]})</title></circle>')
            continue
        edge = shared_edge(a, b)
        if not edge:
            continue
        axis, fixed, lo, hi = edge
        mid = (lo + hi) / 2
        half = 0.9
        if axis == "x":
            out.append(f'<line x1="{px(mid - half):.1f}" y1="{pz(fixed):.1f}" x2="{px(mid + half):.1f}" y2="{pz(fixed):.1f}" '
                       f'stroke="{color}" stroke-width="5"><title>{html.escape(c["id"])}</title></line>')
        else:
            out.append(f'<line x1="{px(fixed):.1f}" y1="{pz(mid - half):.1f}" x2="{px(fixed):.1f}" y2="{pz(mid + half):.1f}" '
                       f'stroke="{color}" stroke-width="5"><title>{html.escape(c["id"])}</title></line>')

    for t in layout["triggers"]:
        r = rooms[t["room"]]
        if not predicate(r):
            continue
        rx0, rz0, rx1, rz1 = r["rect"]
        cx, cz = px(rx1) - 8, pz(rz1) + 9
        fill = "#ff6b6b" if t["kind"] == "scare" else "#ffd34d"
        out.append(f'<text x="{cx:.1f}" y="{cz:.1f}" fill="{fill}" font-size="11" text-anchor="middle">★<title>{html.escape(t["id"])} ({t["kind"]})</title></text>')

    for route in layout.get("routes", []):
        pts = [pt for pt in route["points"]]
        if not pts or not any(predicate(rooms[sp["room"]]) for sp in layout["spawns"] if sp.get("route") == route["id"]):
            continue
        seq = pts + ([pts[0]] if route.get("loop") else [])
        d = " ".join(("M" if i == 0 else "L") + f"{px(p[0]):.1f},{pz(p[2]):.1f}" for i, p in enumerate(seq))
        out.append(f'<path d="{d}" fill="none" stroke="#ff5a3c" stroke-width="1.6" stroke-dasharray="4,3"><title>{html.escape(route["id"])}</title></path>')

    for sp in layout["spawns"]:
        if sp["kind"] != "enemy" or not predicate(rooms[sp["room"]]) or "position" not in sp:
            continue
        x, _, z = sp["position"]
        out.append(f'<circle cx="{px(x):.1f}" cy="{pz(z):.1f}" r="4.5" fill="#ff5a3c" stroke="#16181a" stroke-width="1"><title>{html.escape(sp["id"])} ({html.escape(sp.get("archetype", ""))})</title></circle>')

    ly = pz(z0) + 28
    for zone_id in sorted({r["zone"] for r in level_rooms}, key=lambda z: zone_index[z]):
        color = ZONE_COLORS[zone_index[zone_id] % len(ZONE_COLORS)]
        out.append(f'<rect x="{MARGIN}" y="{ly - 10:.1f}" width="14" height="12" fill="{color}"/>')
        out.append(f'<text x="{MARGIN + 20}" y="{ly:.1f}" fill="#d8d4ca" font-size="11">{html.escape(zone_id)} – {html.escape(zone_names[zone_id])}</text>')
        ly += 18
    out.append(f'<text x="{MARGIN}" y="{ly + 8:.1f}" fill="#8d8a82" font-size="10">'
               'Tür grün = offen · rot = verschlossen · orange = Einweg/Abkürzung · ○ = Leiter/Aufzug · ★ gelb = Story, rot = Schock · ● rot = Gegnermarker, gestrichelt = Patrouille</text>')
    out.append(f'<text x="{MARGIN}" y="{ly + 22:.1f}" fill="#8d8a82" font-size="10">'
               'grüner Innenrahmen = Ruheraum · heller dicker Rand = kritischer Pfad · gestrichelt = optional · Tooltips zeigen IDs</text>')
    out.append("</svg>")
    return "\n".join(out)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--layout", default=str(DEFAULT_LAYOUT))
    parser.add_argument("--out", default=str(DEFAULT_OUT))
    args = parser.parse_args()
    layout = json.loads(Path(args.layout).read_text(encoding="utf-8"))
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    for key, title, predicate in LEVELS:
        svg = render_level(layout, key, title, predicate)
        if svg:
            (out_dir / f"level_{key}.svg").write_text(svg + "\n", encoding="utf-8")
            print(f"wrote {out_dir / f'level_{key}.svg'}")


if __name__ == "__main__":
    main()
