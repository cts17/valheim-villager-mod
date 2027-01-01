#!/usr/bin/env python3
"""Brings finished buildings into the mod: reads the files in a folder like village-blueprints/<kind>/ and writes them into
NpcVillages/starters under the names the mod goes by (<building>_<level>_<look>), with how deep each goes into the ground.
The pieces themselves aren't touched. Run: python3 tools/take_blueprints.py <folder>"""
import os, sys

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "NpcVillages", "starters")

# file as it came: (building, level, look)
TAKE = {
    "House_1_Log_Cottage": ("house", 1, "log_cottage"), "House_1_Log_Cottage_extended": ("house", 2, "log_cottage"),
    "House_2_Gable_House": ("house", 1, "gable"), "House_2_Gable_House_raised": ("house", 2, "gable"),
    "House_3_Thatch_House": ("house", 1, "thatch"), "House_3_Thatch_House_extended": ("house", 2, "thatch"),
    "House_4_Aisled_House": ("house", 1, "aisled"), "House_4_Aisled_House_extended": ("house", 2, "aisled"),
    "Smithy_1_Furnace_Tower": ("smithy", 1, "furnace"), "Smithy_1_Furnace_House": ("smithy", 2, "furnace"),
    "Smithy_2_Hipped_Forge": ("smithy", 1, "hipped"), "Smithy_2_Hipped_Forge_with_yard": ("smithy", 2, "hipped"),
    "Tavern_1_Long_Taproom": ("tavern", 1, "taproom"), "Tavern_1_Long_Taproom_with_wing": ("tavern", 2, "taproom"),
    "Tavern_2_Jettied_Inn": ("tavern", 1, "jettied"), "Tavern_2_Jettied_Inn_with_brew_shed": ("tavern", 2, "jettied"),
    "Dock_1_Fishers_Pier": ("dock", 1, "pier"), "Dock_1_Fishers_Pier_with_shelter": ("dock", 2, "pier"),
    "Dock_2_Fish_Hall": ("dock", 1, "fish_hall"), "Dock_2_Fish_Hall_with_office": ("dock", 2, "fish_hall"),
    "Church_1_Stave_Church": ("church", 1, "stave"), "Church_1_Stave_Church_with_porch": ("church", 2, "stave"),
    "Church_2_Parish_Church": ("church", 1, "parish"), "Church_2_Parish_Church_with_spire": ("church", 2, "parish"),
    "Farm_1_Boar_Farm": ("farm", 1, "boars"), "Farm_1_Boar_Farm_with_two_pens": ("farm", 2, "boars"),
    "Farm_2_Crop_Farm_planted": ("farm", 1, "crops"), "Farm_2_Crop_Farm_with_windmill_planted": ("farm", 2, "crops"),
    "Guardhouse_1_Archers_Tower": ("guardhouse", 1, "archers"), "Guardhouse_1_Archers_Tower_with_covered_range": ("guardhouse", 2, "archers"),
    "Guardhouse_2_Shield_Hall": ("guardhouse", 1, "shields"), "Guardhouse_2_Shield_Hall_with_mess_room": ("guardhouse", 2, "shields"),
}
LEFT = {"Farm_2_Crop_Farm", "Farm_2_Crop_Farm_with_windmill"}  # the same farms without their crops

seen = set()
for folder, _, files in os.walk(sys.argv[1]):
    for name in sorted(files):
        if not name.endswith(".blueprint"): continue
        stem = name[:-10]
        if stem in LEFT: continue
        if stem not in TAKE: print("not known, left out:", stem); continue
        seen.add(stem)
        building, level, look = TAKE[stem]
        lines = open(os.path.join(folder, name), encoding="utf-8-sig").read().replace("\r", "").rstrip("\n").split("\n")
        low = min(float(l.split(";")[3]) for l in lines if l and l[0] != "#" and l.count(";") >= 8)
        at = lines.index("#Pieces")
        if low < -0.02: lines.insert(next(i for i, l in enumerate(lines) if l.startswith("#Category")) + 1, f"#Sink:{-low:.3f}".rstrip("0"))
        with open(os.path.join(OUT, f"{building}_{level}_{look}.blueprint"), "w", newline="\n", encoding="utf-8") as f: f.write("\n".join(lines) + "\n")
for stem in sorted(set(TAKE) - seen): print("missing:", stem)
