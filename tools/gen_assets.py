"""Generate the assets for Bee Genetics (shapes, textures, block/item types, recipes, lang, modicon).

Usage: python3 tools/gen_assets.py <repo_root>   (re-run after editing; do not hand-edit the generated files)

Species and allele lists must match src/Genetics/BeeSpecies.cs and src/Genetics/Genome.cs (the self-test checks
every species has its items and every allele is translated).
"""
import json, math, os, random, shutil, struct, sys, zlib

ROOT = sys.argv[1]
MODID = "beegenetics"
A = os.path.join(ROOT, "assets", MODID)

# code, display name, RGB colour  (keep in step with BeeSpecies.All)
SPECIES = [
    ("forest", "Forest", 0x8a5a2b), ("meadow", "Meadow", 0xd9b400), ("tundra", "Tundra", 0xa8d0e0),
    ("arid", "Arid", 0xd2691e), ("common", "Common", 0x9a9a7a), ("cultivated", "Cultivated", 0x8fbc5a),
    ("noble", "Noble", 0x8a4fb0), ("diligent", "Diligent", 0x3a9a8a), ("industrious", "Industrious", 0xb03a2e),
    ("imperial", "Imperial", 0xe0b030), ("temporal", "Temporal", 0x30d0c0),
]
BEE_TYPES = [("princess", "princess"), ("drone", "drone"), ("queen", "queen")]
MACHINES = {  # key: (display name, entity class, accent colour, description)
    "industrialapiary": ("Industrial apiary", "beegenetics.IndustrialApiary", (230, 180, 40),
                         "A powered apiary: the faster it is turned, the faster the queens work, and always faster than in a wooden apiary. Four upgrade slots tune it."),
    "mutatron": ("Mutatron", "beegenetics.Mutatron", (90, 220, 90),
                 "Forces a mutation: a princess, a drone and mutagen become a queen of the species their parents can mutate into."),
    "sampler": ("Genetic sampler", "beegenetics.Sampler", (80, 150, 240),
                "Takes one random gene from a bee (the bee is used up) and stores it on a blank gene sample."),
    "imprinter": ("Genetic imprinter", "beegenetics.Imprinter", (170, 90, 220),
                  "Writes the genes on a gene sample or gene template into a bee. The sample or template is kept."),
    "replicator": ("Genetic replicator", "beegenetics.Replicator", (220, 70, 70),
                   "Grows a new drone from a gene template and mutagen, or a princess if royal jelly is added."),
}
UPGRADES = {  # kind: (name, colour, description, extra ingredient code, extra ingredient type)
    "production": ("Production upgrade", (240, 200, 60), "Each one: +25% products. Up to 8.", "game:honeycomb", "item"),
    "lifespan": ("Lifespan upgrade", (120, 200, 255), "Each one: queens live 25% fewer cycles, so generations come faster. Up to 4.", "game:beeswax", "item"),
    "mutation": ("Mutation upgrade", (90, 220, 90), "Each one: +50% mutation chance. Up to 4.", f"{MODID}:mutagen", "item"),
    "climate": ("Climate upgrade", (230, 120, 60), "Each one: queens tolerate 10 °C more heat or cold. Up to 4.", "game:ingot-iron", "item"),
    "automation": ("Automation upgrade", (200, 200, 210), "Puts each new princess (and a drone) straight back in, so breeding never stops. One is enough.", "game:gear-rusty", "item"),
}
ALLELES = {
    "speed": [("slowest", "Slowest"), ("slow", "Slow"), ("normal", "Normal"), ("fast", "Fast"), ("fastest", "Fastest")],
    "lifespan": [("shortest", "Shortest"), ("short", "Short"), ("normal", "Normal"), ("long", "Long"), ("longest", "Longest")],
    "fertility": [("1", "1 drone"), ("2", "2 drones"), ("3", "3 drones"), ("4", "4 drones")],
    "tolerance": [("none", "None"), ("low", "Low"), ("medium", "Medium"), ("high", "High")],
}


def w(path, obj):
    full = os.path.join(A, path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    with open(full, "w", encoding="utf-8") as f:
        json.dump(obj, f, indent=2, ensure_ascii=False)
        f.write("\n")


# ---------------------------------------------------------------- textures
def png_bytes(pixels):
    h = len(pixels); wd = len(pixels[0])
    raw = b"".join(b"\x00" + bytes(c for px in row for c in px) for row in pixels)

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", wd, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def png(path, pixels, root=False):
    full = path if root else os.path.join(A, "textures", path + ".png")
    os.makedirs(os.path.dirname(full) or ".", exist_ok=True)
    with open(full, "wb") as f:
        f.write(png_bytes(pixels))


def clamp(v):
    return max(0, min(255, int(v)))


def rgb(c):
    return ((c >> 16) & 255, (c >> 8) & 255, c & 255)


rng = random.Random(7)


def tex(fn, size=16):
    return [[fn(x, y) for x in range(size)] for y in range(size)]


def noisy(base, amt=10):
    d = rng.randint(-amt, amt)
    return (clamp(base[0] + d), clamp(base[1] + d), clamp(base[2] + d), 255)


def bee_body(color):
    c = rgb(color)

    def f(x, y):
        if y % 5 in (3, 4):  # dark stripes
            return noisy((30, 24, 18), 6)
        return noisy(c, 12)
    return tex(f)


def planks(x, y):
    base = (156, 112, 64)
    if y in (0, 5, 10, 15):
        return (clamp(base[0] - 45), clamp(base[1] - 38), clamp(base[2] - 25), 255)
    d = rng.randint(-8, 8)
    return (clamp(base[0] + d), clamp(base[1] + d * 0.8), clamp(base[2] + d * 0.5), 255)


def comb(x, y):
    # hexagon-ish honeycomb cells
    cx = (x + (4 if (y // 4) % 2 else 0)) % 8
    cy = y % 4
    edge = cx in (0, 7) or cy == 0
    return noisy((150, 100, 30) if edge else (235, 175, 40), 8)


def entrance_side(x, y):
    if 10 <= y <= 11 and 4 <= x <= 11:
        return (25, 18, 10, 255)
    if y == 12 and 3 <= x <= 12:
        return (120, 82, 46, 255)
    return planks(x, y)


def metal(x, y, base=(120, 124, 130)):
    if x in (0, 15) or y in (0, 15):
        return noisy((70, 72, 78), 4)
    if (x, y) in ((2, 2), (13, 2), (2, 13), (13, 13)):
        return (200, 200, 205, 255)
    return noisy(base, 6)


def machine_top(x, y):
    if 5 <= x <= 10 and 5 <= y <= 10:
        return (60, 50, 40, 255) if (4 < x < 11 and 4 < y < 11 and (x in (5, 10) or y in (5, 10))) else (150, 110, 60, 255)
    return metal(x, y)


def front(accent):
    def f(x, y):
        if 3 <= x <= 12 and 3 <= y <= 9:
            if x in (3, 12) or y in (3, 9):
                return (40, 40, 44, 255)
            g = 0.6 + 0.4 * math.sin((x + y) * 0.9)
            return (clamp(accent[0] * g), clamp(accent[1] * g), clamp(accent[2] * g), 255)
        if 5 <= x <= 10 and y == 12:
            return (accent[0], accent[1], accent[2], 255)
        return metal(x, y)
    return tex(f)


def flat(color, amt=8):
    return tex(lambda x, y: noisy(color, amt))


def glass(x, y):
    return (200, 225, 235, 140) if (x + y) % 5 else (240, 250, 255, 170)


for code, _, color in SPECIES:
    png(f"item/bee-{code}", bee_body(color))
png("item/wing", tex(lambda x, y: (235, 245, 255, 150) if (x + y) % 4 else (255, 255, 255, 190)))
png("item/crown-gold", flat((235, 190, 40)))
png("item/crown-silver", flat((205, 210, 220)))
png("item/beehead", flat((35, 28, 22), 5))
png("item/glass", tex(glass))
png("item/mutagen", flat((90, 230, 70), 14))
png("item/sample", flat((200, 80, 200), 14))
png("item/jelly", flat((245, 235, 200), 6))
png("item/cork", flat((150, 110, 60)))
png("item/copper", flat((190, 110, 60), 10))
png("item/circuit", tex(lambda x, y: (220, 190, 80, 255) if (x % 4 == 0 or y % 5 == 0) else noisy((40, 90, 50), 6)))
png("item/iron", tex(lambda x, y: metal(x, y)))
png("item/stick", flat((120, 85, 45), 10))
png("item/net", tex(lambda x, y: (235, 230, 210, 255) if (x % 3 == 0 or y % 3 == 0) else (0, 0, 0, 0)))
for kind, (_, col, _, _, _) in UPGRADES.items():
    png(f"item/upgrade-{kind}", tex(lambda x, y, col=col: (col[0], col[1], col[2], 255) if (4 <= x <= 11 and 4 <= y <= 11) else noisy((40, 90, 50), 6)))

png("block/apiary-side", tex(entrance_side))
png("block/apiary-plain", tex(planks))
png("block/apiary-top", tex(comb))
png("block/machine-side", tex(lambda x, y: metal(x, y)))
png("block/machine-top", tex(machine_top))
for key, (_, _, accent, _) in MACHINES.items():
    png(f"block/front-{key}", front(accent))


# ---------------------------------------------------------------- shapes
def box(name, x1, y1, z1, x2, y2, z2, t, faces=None, skip=()):
    sx, sy, sz = x2 - x1, y2 - y1, z2 - z1
    tf = faces or {}

    def uv(u1, v1, du, dv):
        return [float(u1), float(v1), float(u1 + max(du, 0.5)), float(v1 + max(dv, 0.5))]
    uvs = {
        "north": uv(16 - x2, 16 - y2, sx, sy), "south": uv(x1, 16 - y2, sx, sy),
        "east": uv(16 - z2, 16 - y2, sz, sy), "west": uv(z1, 16 - y2, sz, sy),
        "up": uv(x1, z1, sx, sz), "down": uv(x1, 16 - z2, sx, sz),
    }
    el = {"name": name, "from": [float(x1), float(y1), float(z1)], "to": [float(x2), float(y2), float(z2)], "faces": {}}
    for f, u in uvs.items():
        if f in skip:
            continue
        el["faces"][f] = {"texture": "#" + tf.get(f, t), "uv": u}
    return el


def shape(textures, elements):
    return {"textureWidth": 16, "textureHeight": 16, "textures": textures, "elements": elements}


def bee_shape(kind):
    # body runs along z; queens are bigger and wear a crown, princesses a small silver one
    big = kind == "queen"
    small = kind == "drone"
    x1, x2 = (5, 11) if big else (5.5, 10.5) if not small else (6, 10)
    z2 = 13 if big else 12 if not small else 11
    els = [
        box("Body", x1, 3, 5, x2, 3 + (x2 - x1), z2, "body"),
        box("Head", 6, 3.5, 2, 10, 7.5, 5, "head"),
        box("WingL", x2 - 0.5, 3 + (x2 - x1), 5, x2 + 3, 3.3 + (x2 - x1), 10, "wing"),
        box("WingR", x1 - 3, 3 + (x2 - x1), 5, x1 + 0.5, 3.3 + (x2 - x1), 10, "wing"),
    ]
    tx = {"body": f"{MODID}:item/bee-forest", "head": f"{MODID}:item/beehead", "wing": f"{MODID}:item/wing"}
    if kind != "drone":
        els.append(box("Crown", 6.5, 7.5, 2.5, 9.5, 9 if big else 8.5, 4.5, "crown"))
        tx["crown"] = f"{MODID}:item/crown-gold" if big else f"{MODID}:item/crown-silver"
    return shape(tx, els)


for kind, _ in BEE_TYPES:
    w(f"shapes/item/bee-{kind}.json", bee_shape(kind))


def vial(liquid):
    tx = {"glass": f"{MODID}:item/glass", "cork": f"{MODID}:item/cork"}
    els = [box("Glass", 6, 0, 6, 10, 8, 10, "glass"), box("Cork", 6.5, 8, 6.5, 9.5, 10, 9.5, "cork")]
    if liquid:
        tx["liquid"] = f"{MODID}:item/{liquid}"
        els.insert(0, box("Liquid", 6.5, 0.5, 6.5, 9.5, 6, 9.5, "liquid"))
    return shape(tx, els)


w("shapes/item/mutagen.json", vial("mutagen"))
w("shapes/item/genesample-blank.json", vial(None))
w("shapes/item/genesample-filled.json", vial("sample"))
w("shapes/item/royaljelly.json", shape({"jelly": f"{MODID}:item/jelly", "cork": f"{MODID}:item/cork"},
                                       [box("Jar", 5, 0, 5, 11, 6, 11, "jelly"), box("Lid", 5.5, 6, 5.5, 10.5, 7, 10.5, "cork")]))
w("shapes/item/genetemplate.json", shape({"copper": f"{MODID}:item/copper", "circuit": f"{MODID}:item/circuit"},
                                         [box("Plate", 3, 0, 2, 13, 1, 14, "copper", faces={"up": "circuit"})]))
w("shapes/item/machinecasing.json", shape({"iron": f"{MODID}:item/iron"}, [box("Casing", 3, 0, 3, 13, 10, 13, "iron")]))
for kind in UPGRADES:
    w(f"shapes/item/upgrade-{kind}.json", shape({"chip": f"{MODID}:item/upgrade-{kind}", "copper": f"{MODID}:item/copper"},
                                                [box("Chip", 4, 0, 3, 12, 1.5, 13, "copper", faces={"up": "chip"})]))
w("shapes/item/beescoop.json", shape({"stick": f"{MODID}:item/stick", "net": f"{MODID}:item/net"}, [
    box("Handle", 7.5, 0, 7.5, 8.5, 10, 8.5, "stick"),
    box("Rim", 5, 10, 5, 11, 11, 11, "stick"),
    box("Net", 5.5, 11, 5.5, 10.5, 15, 10.5, "net"),
]))

w("shapes/block/apiary.json", shape({"side": f"{MODID}:block/apiary-side", "plain": f"{MODID}:block/apiary-plain",
                                     "top": f"{MODID}:block/apiary-top"},
                                    [box("Box", 0, 0, 0, 16, 16, 16, "plain", faces={"north": "side", "up": "top"})]))
w("shapes/block/machine.json", shape({"front": f"{MODID}:block/front-mutatron", "side": f"{MODID}:block/machine-side",
                                      "top": f"{MODID}:block/machine-top"},
                                     [box("Box", 0, 0, 0, 16, 16, 16, "front", faces={"up": "top", "down": "top"})]))

# ---------------------------------------------------------------- block / item types
HANDBOOK = {"extraSections": [{"title": f"{MODID}:handbook-guide-title", "text": f"{MODID}:handbook-guide-text"}]}
TAB = {"general": ["*"], MODID: ["*"]}
ITEM_T = {
    "guiTransform": {"translation": {"x": 0, "y": 1, "z": 0}, "rotation": {"x": -22, "y": -45, "z": 0},
                     "origin": {"x": 0.5, "y": 0.3, "z": 0.5}, "scale": 2.4},
    "groundTransform": {"origin": {"x": 0.5, "y": 0, "z": 0.5}, "scale": 2.5},
    "tpHandTransform": {"translation": {"x": -0.75, "y": -0.2, "z": -0.6}, "rotation": {"x": 0, "y": 0, "z": 0},
                        "origin": {"x": 0.5, "y": 0, "z": 0.5}, "scale": 0.8},
    "fpHandTransform": {"translation": {"x": 0, "y": 0.2, "z": 0}, "rotation": {"x": 0, "y": -30, "z": 0},
                        "origin": {"x": 0.5, "y": 0.2, "z": 0.5}, "scale": 2.2},
}
BLOCK_COMMON = {
    "drawtype": "json",
    "sideopaque": {"all": True},
    "sidesolid": {"all": True},
    "resistance": 2,
    "heldTpIdleAnimation": "holdbothhandslarge", "heldRightReadyAnimation": "heldblockready", "heldTpUseAnimation": "twohandplaceblock",
    "tpHandTransform": {"translation": {"x": -1.23, "y": -0.91, "z": -0.8}, "rotation": {"x": -2, "y": 25, "z": -78}, "scale": 0.4},
}

# clear generated folders so removed things don't linger
for sub in ("blocktypes", "itemtypes", "recipes"):
    shutil.rmtree(os.path.join(A, sub), ignore_errors=True)

w("itemtypes/bee.json", {
    "code": "bee",
    "class": "beegenetics.Bee",
    "variantgroups": [{"code": "type", "states": [t for t, _ in BEE_TYPES]},
                      {"code": "species", "states": [s for s, _, _ in SPECIES]}],
    "maxstacksizeByType": {"*-drone-*": 16, "*": 1},
    "shapeByType": {f"*-{t}-*": {"base": f"{MODID}:item/bee-{t}"} for t, _ in BEE_TYPES},
    "texturesByType": {f"*-{s}": {"body": {"base": f"{MODID}:item/bee-{s}"}} for s, _, _ in SPECIES},
    "creativeinventory": {"general": ["bee-princess-*", "bee-drone-*"], MODID: ["*"]},
    "attributes": {"handbook": HANDBOOK},
    **ITEM_T,
})
w("itemtypes/genesample.json", {
    "code": "genesample",
    "class": "beegenetics.GeneSample",
    "variantgroups": [{"code": "state", "states": ["blank", "filled"]}],
    "maxstacksize": 16,
    "shapeByType": {"*-blank": {"base": f"{MODID}:item/genesample-blank"}, "*-filled": {"base": f"{MODID}:item/genesample-filled"}},
    "creativeinventory": {"general": ["genesample-blank"], MODID: ["genesample-blank"]},
    "attributes": {"handbook": HANDBOOK},
    **ITEM_T,
})
w("itemtypes/genetemplate.json", {
    "code": "genetemplate", "class": "beegenetics.GeneTemplate", "maxstacksize": 1,
    "shape": {"base": f"{MODID}:item/genetemplate"}, "creativeinventory": TAB, "attributes": {"handbook": HANDBOOK}, **ITEM_T,
})
w("itemtypes/beescoop.json", {
    "code": "beescoop", "class": "beegenetics.BeeScoop", "maxstacksize": 1, "durability": 32,
    "shape": {"base": f"{MODID}:item/beescoop"}, "creativeinventory": TAB, "attributes": {"handbook": HANDBOOK}, **ITEM_T,
})
for code, stack in (("mutagen", 16), ("royaljelly", 16), ("machinecasing", 8)):
    w(f"itemtypes/{code}.json", {"code": code, "maxstacksize": stack, "shape": {"base": f"{MODID}:item/{code}"},
                                  "creativeinventory": TAB, "attributes": {"handbook": HANDBOOK}, **ITEM_T})
w("itemtypes/upgrade.json", {
    "code": "upgrade",
    "variantgroups": [{"code": "kind", "states": list(UPGRADES)}],
    "maxstacksize": 8,
    "shapeByType": {f"*-{k}": {"base": f"{MODID}:item/upgrade-{k}"} for k in UPGRADES},
    "creativeinventory": TAB, "attributes": {"handbook": HANDBOOK}, **ITEM_T,
})

w("blocktypes/apiary.json", {
    "code": "apiary", "class": "beegenetics.Apiary", "entityClass": "beegenetics.Apiary",
    "shape": {"base": f"{MODID}:block/apiary"},
    "textures": {"side": {"base": f"{MODID}:block/apiary-side"}, "plain": {"base": f"{MODID}:block/apiary-plain"},
                 "top": {"base": f"{MODID}:block/apiary-top"}},
    "creativeinventory": TAB, "attributes": {"handbook": HANDBOOK},
    "blockmaterial": "Wood",
    "sounds": {"place": "game:block/planks", "break": "game:block/planks", "hit": "game:block/planks", "walk": "game:walk/wood"},
    **BLOCK_COMMON,
})
for key, (name, ecls, _, _) in MACHINES.items():
    w(f"blocktypes/{key}.json", {
        "code": key, "class": "beegenetics.Machine", "entityClass": ecls,
        "entityBehaviors": [{"name": "beegenetics.MPMachine", "properties": {"resistance": 0.2}}],
        "shape": {"base": f"{MODID}:block/machine"},
        "textures": {"front": {"base": f"{MODID}:block/front-{key}"}, "side": {"base": f"{MODID}:block/machine-side"},
                     "top": {"base": f"{MODID}:block/machine-top"}},
        "creativeinventory": TAB, "attributes": {"handbook": HANDBOOK},
        "blockmaterial": "Metal",
        "sounds": {"place": "game:block/anvil", "break": "game:block/anvil", "hit": "game:block/anvil"},
        **BLOCK_COMMON,
    })


# ---------------------------------------------------------------- recipes
def ing(kind, code, q=1):
    return {"type": kind, "code": code, "quantity": q}


def out(kind, code, q=1):
    return {"type": kind, "code": f"{MODID}:{code}", "quantity": q}


def shapeless(letters, ingredients, output):
    # the grid is at most 3 wide: split into rows of 3, padding the last row with empty cells
    width = min(3, len(letters))
    rows = [letters[i:i + width].ljust(width, "_") for i in range(0, len(letters), width)]
    return {"ingredientPattern": ",".join(rows), "shapeless": True, "ingredients": ingredients,
            "width": width, "height": len(rows), "output": output}


P, H, I, C, Q, G, R, W = (ing("item", "game:plank-*"), ing("item", "game:honeycomb"), ing("item", "game:ingot-iron"),
                          ing("item", "game:ingot-copper"), ing("item", "game:clearquartz"), ing("item", "game:gear-rusty"),
                          ing("item", "game:resin"), ing("item", "game:beeswax"))
CASE = ing("item", f"{MODID}:machinecasing")
recipes = [
    {"ingredientPattern": "FF,FF,S_", "ingredients": {"F": ing("item", "game:flaxfibers"), "S": ing("item", "game:stick")},
     "width": 2, "height": 3, "output": out("item", "beescoop")},
    {"ingredientPattern": "PPP,PHP,PPP", "ingredients": {"P": P, "H": H}, "width": 3, "height": 3, "output": out("block", "apiary")},
    {"ingredientPattern": "III,IGI,III", "ingredients": {"I": I, "G": G}, "width": 3, "height": 3, "output": out("item", "machinecasing")},
    shapeless("KACC", {"K": CASE, "A": ing("block", f"{MODID}:apiary"), "C": C}, out("block", "industrialapiary")),
    shapeless("KQQH", {"K": CASE, "Q": Q, "H": H}, out("block", "mutatron")),
    shapeless("KQCC", {"K": CASE, "Q": Q, "C": C}, out("block", "sampler")),
    shapeless("KGQC", {"K": CASE, "G": G, "Q": Q, "C": C}, out("block", "imprinter")),
    shapeless("KGGQQ", {"K": CASE, "G": G, "Q": Q}, out("block", "replicator")),
    shapeless("QHR", {"Q": Q, "H": H, "R": R}, out("item", "mutagen", 4)),
    shapeless("QW", {"Q": Q, "W": W}, out("item", "genesample-blank", 4)),
    shapeless("CQW", {"C": C, "Q": Q, "W": W}, out("item", "genetemplate")),
    shapeless("TS", {"T": ing("item", f"{MODID}:genetemplate"), "S": ing("item", f"{MODID}:genesample-filled")}, out("item", "genetemplate")),
]
for kind, (_, _, _, extra, etype) in UPGRADES.items():
    recipes.append(shapeless("CXX", {"C": C, "X": ing(etype, extra)}, out("item", f"upgrade-{kind}")))
w("recipes/grid/beegenetics.json", recipes)

# ---------------------------------------------------------------- lang
lang = {
    "game:tabname-beegenetics": "Bee Genetics",
    "item-genesample-blank": "Blank gene sample",
    "itemdesc-genesample-blank": "An empty sample vial. The genetic sampler stores one gene from a bee on it.",
    "item-genesample-filled": "Gene sample",
    "itemdesc-genesample-filled": "Holds one gene. Use it in the imprinter, or craft it with a gene template to add the gene to the template.",
    "name-genesample": "Gene sample: {0} {1}",
    "item-genetemplate": "Gene template",
    "itemdesc-genetemplate": "A set of genes. Craft it with gene samples to add genes; the imprinter writes them into bees and the replicator grows new bees from it.",
    "item-beescoop": "Bee scoop",
    "itemdesc-beescoop": "Right-click a wild beehive or a populated skep to catch a princess and two drones. Which species you get depends on the local temperature. To pick a skep up, hold something else.",
    "item-mutagen": "Mutagen",
    "itemdesc-mutagen": "Used by the mutatron and the replicator.",
    "item-royaljelly": "Royal jelly",
    "itemdesc-royaljelly": "Made by noble and imperial bees. The replicator makes a princess instead of a drone when it has royal jelly.",
    "item-machinecasing": "Machine casing",
    "itemdesc-machinecasing": "The frame every bee machine is built on.",
    "block-apiary": "Apiary",
    "blockdesc-apiary": "Put in a princess and a drone. They mate into a queen, who makes honeycomb and other products and, at the end of her life, a new princess and drones.",
    "blockhelp-open": "Open",
    "machine-apiary": "Apiary",
    "info-genes": "Genes:",
    "info-gene-pure": "  {0}: {1}",
    "info-gene-mixed": "  {0}: {1} (hidden: {2})",
    "info-climate": "Works between {0} and {1} °C",
    "info-mate": "Mated with: {0}",
    "info-age": "Age: {0} / {1} cycles",
    "info-template-empty": "No genes yet: craft it with gene samples.",
    "info-template-nospecies": "Needs a species gene before the replicator can use it.",
    "info-progress": "({0}%)",
    "info-power": "Power: speed {0}",
    "info-notconnected": "Not connected to mechanical power (put an axle above or below)",
    "chromosome-species": "Species", "chromosome-speed": "Speed", "chromosome-lifespan": "Lifespan",
    "chromosome-fertility": "Fertility", "chromosome-tolerance": "Temperature tolerance",
    "slot-queen": "Queen / princess", "slot-drone": "Drone", "slot-products": "Products", "slot-upgrades": "Upgrades",
    "slot-princess": "Princess", "slot-mutagen": "Mutagen", "slot-output": "Output", "slot-bee": "Bee",
    "slot-blanksample": "Blank sample", "slot-template": "Sample or template", "slot-jelly": "Royal jelly (princess)",
    "status-idle": "Idle",
    "status-working": "Working",
    "status-nopower": "No mechanical power",
    "status-full": "Not enough room in the output",
    "status-noqueen": "Needs a princess and a drone",
    "status-nodrone": "Needs a drone to mate the princess",
    "status-toocold": "Too cold for this queen",
    "status-toohot": "Too hot for this queen",
    "status-needprincess": "Needs a princess",
    "status-needdrone": "Needs a drone",
    "status-needmutagen": "Needs mutagen",
    "status-nomutation": "These two species can't mutate into anything",
    "status-needbee": "Needs a bee",
    "status-needblank": "Needs a blank gene sample",
    "status-needtemplate": "Needs a gene sample or template",
    "status-nospecies": "The template has no species gene",
    "handbook-guide-title": "Bee genetics",
}
for code, name, _ in SPECIES:
    lang[f"species-{code}"] = name
    for t, tname in BEE_TYPES:
        lang[f"item-bee-{t}-{code}"] = f"{name} {tname}"
for chrom, vals in ALLELES.items():
    for v, n in vals:
        lang[f"allele-{chrom}-{v}"] = n
for key, (name, _, _, desc) in MACHINES.items():
    lang[f"block-{key}"] = name
    lang[f"blockdesc-{key}"] = desc + " Runs on mechanical power from an axle above or below."
    lang[f"machine-{key}"] = name
for kind, (name, _, desc, _, _) in UPGRADES.items():
    lang[f"item-upgrade-{kind}"] = name
    lang[f"itemdesc-upgrade-{kind}"] = "For the industrial apiary. " + desc
lang["handbook-guide-text"] = (
    "Catching bees: craft a bee scoop and right-click a wild beehive or a populated skep. You get a princess and two "
    "drones. Cold places give Tundra bees, hot places Arid bees, and everywhere else Forest or Meadow bees.\n\n"
    "Breeding: put a princess and a drone in an apiary. They mate into a queen. Every few hours she makes her species' "
    "products (honeycomb, beeswax, resin, royal jelly...) while the temperature suits her. When her life is over she "
    "leaves a princess and some drones. Each gene of the young comes from one parent or the other, and when two species "
    "that can mutate breed, the young may become a new species.\n\n"
    "Mutations: Forest + Meadow (or Forest + Tundra, Meadow + Arid) make Common. Any wild species + Common make "
    "Cultivated. Common + Cultivated make Noble or Diligent. Cultivated + Diligent make Industrious. Noble + Industrious "
    "make Imperial. Imperial + Industrious make the rare Temporal bee.\n\n"
    "Genes: every bee has two copies of each gene (species, speed, lifespan, fertility, temperature tolerance). The one "
    "that shows is the dominant one; the other is hidden but can still be passed on. Hold a bee to read its genes.\n\n"
    "Machines (they need mechanical power from an axle above or below, like a quern; power goes straight through a machine, "
    "so you can stack them): the mutatron forces a mutation "
    "with mutagen; the genetic sampler copies one gene of a bee onto a blank sample; craft samples with a gene template "
    "to collect genes; the imprinter writes a sample or template into a bee; the replicator grows new drones (or "
    "princesses, with royal jelly) from a template. The industrial apiary is a faster powered apiary with upgrade slots.")
w("lang/en.json", lang)


# ---------------------------------------------------------------- modicon (128x128)
def modicon(x, y):
    # honeycomb background with a big striped bee in the middle
    cx, cy = x - 64, y - 64
    # wings
    for wx in (-22, 22):
        if ((cx - wx) / 20) ** 2 + ((cy + 22) / 14) ** 2 < 1:
            return (225, 240, 255, 255)
    if (cx / 26) ** 2 + ((cy - 6) / 36) ** 2 < 1:
        band = int((cy + 40) / 11) % 2
        return (30, 24, 18, 255) if band else (240, 190, 30, 255)
    if cx ** 2 + (cy + 38) ** 2 < 15 ** 2:
        return (30, 24, 18, 255)
    hx = (x + (8 if (y // 14) % 2 else 0)) % 16
    hy = y % 14
    if hx in (0, 15) or hy == 0:
        return (120, 80, 20, 255)
    return (205, 145, 35, 255)


png(os.path.join(ROOT, "modicon.png"), [[modicon(x, y) for x in range(128)] for y in range(128)], root=True)
print("assets generated")
