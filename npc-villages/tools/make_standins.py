#!/usr/bin/env python3
"""Makes the stand-in buildings in NpcVillages/starters: bare boxes from the game's own pieces, only there until the real
ones come. Not needed to build the mod. Run: python3 tools/make_standins.py"""
import math, os

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "NpcVillages", "starters")

def turned(x, z, yaw):
    a = math.radians(yaw)
    return x * math.cos(a) + z * math.sin(a), -x * math.sin(a) + z * math.cos(a)

def write(name, parts):
    with open(os.path.join(OUT, name + ".blueprint"), "w", newline="\n") as f:
        f.write(f"#Name:{name} (stand-in)\n#Creator:NPC Villages\n#Description:\"\"\n#Category:Blueprints\n#Pieces\n")
        for prefab, x, y, z, yaw in parts:
            a = math.radians(yaw) / 2
            f.write(f"{prefab};Building;{x:.4g};{y:.4g};{z:.4g};0;{math.sin(a):.7g};0;{math.cos(a):.7g};null;1;1;1\n")

def house(length, extra=()):
    """length (along x, a multiple of 2) by 4, its open doorway in the middle of the front (z+)."""
    p, n = [], length // 2
    for i in range(n):
        x = -length / 2 + 1 + 2 * i
        for z in (-1, 1): p.append(("wood_floor", x, 0, z, 0))
        if i != n // 2: p.append(("woodwall", x, 1, 2, 0))
        p.append(("woodwall", x, 1, -2, 180))
        p.append(("wood_roof_45", x, 3, 1, 0))
        p.append(("wood_roof_45", x, 3, -1, 180))
    for side in (-1, 1):
        for z in (-1, 1): p.append(("woodwall", side * length / 2, 1, z, 90 * side))
        for yaw in (0, 180):
            gx, gz = turned(side * (1 if yaw == 0 else -1), 0, yaw)
            p.append(("wood_wall_roof_45", side * (length / 2 - 1) + gx, 2, (1 if yaw == 0 else -1) + gz, yaw + 90))
    return p + list(extra)

write("hut", house(4, [("bed", -1, 0.1, -1, 0)]))
write("storehouse", house(4, [("wood_stack", -1, 0.1, -1, 0)]))
write("longhouse", house(12, [("bed", -5, 0.1, -1, 0), ("bed", 5, 0.1, -1, 0), ("piece_table", 0, 0.1, -1, 0), ("fire_pit", -3, 0.1, 0, 0), ("piece_cauldron", -3, 0.1, 0, 0)]))
write("hall", house(16, [("piece_table", 0, 0.1, -1, 0)]))
# one for each path, and one for the refugees: the same boxes under names of their own
write("barn", house(8, [("wood_stack", -3, 0.1, -1, 0), ("wood_stack", 3, 0.1, -1, 0)]))
write("workshop", house(8, [("piece_table", -2, 0.1, -1, 0)]))
write("barracks", house(8, [("bed", -3, 0.1, -1, 0), ("bed", 3, 0.1, -1, 0)]))
write("refuge", house(4, [("bed", -1, 0.1, -1, 0)]))
write("house", house(6, [("bed", -2, 0.1, -1, 0)]))
# three levels of one building, for growing.village only
for n, size in ((1, 4), (2, 6), (3, 8)): write(f"cabin_{n}", house(size, [("bed", -size / 2 + 1, 0.1, -1, 0)]))
# a field begins at the gate with a crop beside it, a pasture at the other
write("farm", house(6) + [("wood_fence_gate", -4.2, 1, 0, 90), ("sapling_carrot", -3.6, 0, 1.2, 0), ("wood_fence_gate", 4.2, 1, 0, 90)])
write("fire", [("fire_pit", 0, 0, 0, 0)])
write("field", [q for i in range(4) for q in (
    ("wood_fence", -3.3 + 2.2 * i, 0, -4.4, 0), ("wood_fence", -4.4, 0, -3.3 + 2.2 * i, 90), ("wood_fence", 4.4, 0, -3.3 + 2.2 * i, 90))]
    + [("wood_fence", x, 0, 4.4, 0) for x in (-3.3, 3.3)])
write("watchtower", [("wood_pole2", x, 1 + 2 * h, z, 0) for h in range(3) for x in (-1, 1) for z in (-1, 1)] + [("wood_floor", 0, 6, 0, 0)])
ring, r = [], 25.0
count = int(2 * math.pi * r / 1.95)
for i in range(count):
    yaw = 360.0 * i / count
    if min(yaw, 360 - yaw) < 6.5: continue  # the way in, at the front
    a = math.radians(yaw)
    ring.append(("stake_wall", round(math.sin(a) * r, 3), 0, round(math.cos(a) * r, 3), yaw))
write("palisade", ring)
