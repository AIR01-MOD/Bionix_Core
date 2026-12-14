"""Check generated Bionix XML links without launching RimWorld."""

import xml.etree.ElementTree as ET
import os
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "prod"
paths = list((root / "Defs").rglob("*.xml")) + list((root / "Languages").rglob("*.xml")) + list((root / "Patches").rglob("*.xml"))
for path in paths:
    ET.parse(path)

items = ET.parse(root / "Defs" / "BionixItems.xml").getroot()
specials = ET.parse(root / "Defs" / "BionixWorkModules.xml").getroot()
buildings = ET.parse(root / "Defs" / "Buildings" / "BionixBuildings.xml").getroot()
all_defs = [node for path in (root / "Defs").rglob("*.xml") for node in ET.parse(path).getroot()]
by_type = {}
for node in all_defs:
    name = node.findtext("defName")
    if name:
        key = (node.tag, name)
        assert key not in by_type, f"Duplicate {key}"
        by_type[key] = node

# Stale DefInjected keys produce translation warnings when RimWorld loads the mod.
for path in (root / "Languages" / "French" / "DefInjected").rglob("*.xml"):
    def_type = path.parent.name
    for translation in ET.parse(path).getroot():
        def_name = translation.tag.split(".", 1)[0]
        assert (def_type, def_name) in by_type, f"Stale translation {path}: {translation.tag}"

parts = {n.findtext("defName") for n in all_defs if n.tag == "ThingDef" and n.find("modExtensions/li/baseConsumption") is not None}
module_items = {n.findtext("defName"): n for n in specials.findall("ThingDef")}
required_modules = {"Learner", "Conversion", "Psyfocus", "Consciousness", "Heal", "AntiPain",
    "Carrying", "Moving", "Armor", "Manipulation", "Movement", "Dodge", "Toxic", "Blood", "Shooting", "Aiming"}
assert {f"BionixModule{name}" for name in required_modules} <= module_items.keys()
assert "BionixSpine" in module_items["BionixModuleWorker"].findtext("modExtensions/li/allowedParts").split(",")
assert "BionixJaw" in module_items["BionixModuleTrader"].findtext("modExtensions/li/allowedParts").split(",")
assert "BionixHeart" in items.find("ThingDef[defName='BionixBattery1']").findtext("modExtensions/li/allowedParts").split(",")
assert {("StatDef", "BionixCraftSpeed"), ("StatDef", "BionixQuality")} <= by_type.keys()
assert set(module_items["BionixModuleAssembler"].findtext("modExtensions/li/allowedParts").split(",")) == {"BionixArm", "BionixHand"}
assert module_items["BionixModuleCalibration"].findtext("modExtensions/li/allowedParts") == "BionixBrain"
for node in items.findall("RecipeDef") + specials.findall("RecipeDef"):
    if node.findtext("defName", "").startswith("BionixMake"):
        assert node.findtext("workSpeedStat") == "BionixCraftSpeed", node.findtext("defName")
effects = {name for tag, name in by_type if tag == "HediffDef"}
recipes = {name for tag, name in by_type if tag == "RecipeDef"}
for node in specials.findall("ThingDef"):
    extension = node.find("modExtensions/li")
    assert set(extension.findtext("allowedParts").split(",")) <= parts, node.findtext("defName")
    effect = extension.findtext("effectHediff")
    assert effect is None or effect in effects, node.findtext("defName")
for node in buildings.findall("ThingDef"):
    for recipe in node.findall("recipes/li"):
        assert recipe.text in recipes, recipe.text
craft_giver = by_type[("WorkGiverDef", "BionixCraftWork")]
assert {n.text for n in craft_giver.findall("fixedBillGiverDefs/li")} >= {"BionixWorkbench", "BionixModuleWorkbench"}
assert ("JobDef", "BionixCraftSelectedModule") in by_type
assert by_type[("WorkGiverDef", "BionixCraftSelectedModuleWork")].findtext("workType") == "Crafting"
assert buildings.find("ThingDef[defName='BionixModuleWorkbench']").findtext("thingClass") == "Bionix.Core.Building_BionixModuleWorkbench"
for module in list(module_items) + ["BionixEfficiency1", "BionixPerformance1", "BionixBattery1"]:
    upgrade = by_type[("RecipeDef", "BionixUpgrade" + module)]
    assert upgrade.find("products")[0].tag == module
    assert upgrade.findtext("uiIconThing") == module
assert not {"BionixModuleRancher", "BionixModulePharmacist"} & {name for tag, name in by_type if tag == "ThingDef"}
for node in specials.findall("RecipeDef"):
    assert node.findtext("defName") in [r.text for r in buildings.find("ThingDef[defName='BionixModuleWorkbench']").findall("recipes/li")]
    assert node.findtext("products/*") == "1"
    product = list(node.find("products"))[0].tag
    assert product in {name for tag, name in by_type if tag == "ThingDef"}
    assert "MkII" not in product and "MkIII" not in product

# When game XML is available, also verify every surgery target exists in Core.
game = Path(os.environ.get("RIMWORLD_DIR", r"C:\Program Files (x86)\Steam\steamapps\common\RimWorld"))
body_dir = game / "Data" / "Core" / "Defs" / "Bodies"
if body_dir.exists():
    body_parts = {"BionixEnergySocket"}
    for path in body_dir.rglob("*.xml"):
        for node in ET.parse(path).getroot().findall("BodyPartDef"):
            if node.findtext("defName"):
                body_parts.add(node.findtext("defName"))
    for node in items.findall("RecipeDef"):
        if node.findtext("defName", "").startswith("BionixInstall"):
            assert node.findtext("appliedOnFixedBodyParts/li") in body_parts, node.findtext("defName")
    stat_names = {name for tag, name in by_type if tag == "StatDef"}
    for path in (game / "Data").rglob("*.xml"):
        for node in ET.parse(path).getroot().findall("StatDef"):
            if node.findtext("defName"):
                stat_names.add(node.findtext("defName"))
    for node in specials.findall("ThingDef"):
        for stat in node.findall("modExtensions/li/workStats/*"):
            assert stat.tag in stat_names, f"Unknown work stat {stat.tag}"
            assert stat.tag != "li", "StatModifier must use <StatDefName>value</StatDefName>"
            float(stat.text)
    capacities = set()
    for path in (game / "Data" / "Core" / "Defs").rglob("*.xml"):
        for node in ET.parse(path).getroot().findall("PawnCapacityDef"):
            if node.findtext("defName"):
                capacities.add(node.findtext("defName"))
    for node in specials.findall("ThingDef"):
        capacity = node.findtext("modExtensions/li/capacity")
        assert capacity is None or set(capacity.split(",")) <= capacities, f"Unknown pawn capacity {capacity}"

print(f"OK: {len(paths)} XML files, {len(parts)} Bionix parts, {len(specials.findall('ThingDef'))} work modules")
