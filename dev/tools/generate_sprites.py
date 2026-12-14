"""Build the game-size BioniXe sprites from the approved art and Lucide pictograms."""
from io import BytesIO
from pathlib import Path
from urllib.request import urlopen

from PIL import Image, ImageFilter
import resvg_py


ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "dev" / "ArtSource"
TEXTURES = ROOT / "prod" / "Textures" / "Bionix"
MODULES = TEXTURES / "Modules"
SOURCES = ART / "Lucide"
for folder in (MODULES, SOURCES):
    folder.mkdir(parents=True, exist_ok=True)

base = Image.open(ART / "ModuleBase.png").convert("RGBA").resize((128, 128), Image.Resampling.LANCZOS)
base.save(TEXTURES / "ModuleBase.png")

# Each name maps to a distinct pictogram. The same casing is used for every module.
ICONS = {
    "BionixEfficiency1": "gauge", "BionixPerformance1": "zap", "BionixBattery1": "battery-charging",
    "BionixModuleDrill": "drill", "BionixModuleDeepDrill": "pickaxe", "BionixModuleField": "sprout",
    "BionixModuleBuild": "hammer", "BionixModuleDoctor": "stethoscope", "BionixModuleChef": "cooking-pot",
    "BionixModuleButcher": "axe", "BionixModuleWorker": "wrench", "BionixModuleResearch": "flask-conical",
    "BionixModuleExtractor": "shovel", "BionixModuleHarvester": "wheat", "BionixModuleTrader": "handshake",
    "BionixModulePsyfocus": "brain", "BionixModuleHearing": "ear", "BionixModulePrecision": "crosshair",
    "BionixModuleCrafting": "cog", "BionixModuleStability": "anchor", "BionixModuleStamina": "heart-pulse",
    "BionixModuleLearner": "book-open", "BionixModuleConversion": "refresh-cw",
    "BionixModuleConsciousness": "scan-face", "BionixModuleHeal": "heart-handshake",
    "BionixModuleAntiPain": "shield-minus", "BionixModuleCarrying": "package", "BionixModuleMoving": "move",
    "BionixModuleArmor": "shield", "BionixModuleManipulation": "hand", "BionixModuleMovement": "footprints",
    "BionixModuleDodge": "route", "BionixModuleToxic": "biohazard", "BionixModuleBlood": "droplet",
    "BionixModuleShooting": "target", "BionixModuleAiming": "focus", "BionixModuleAssembler": "blocks",
    "BionixModuleCalibration": "sliders-horizontal",
}

for module, icon in ICONS.items():
    source = SOURCES / f"{icon}.svg"
    if not source.exists():
        source.write_bytes(urlopen(f"https://raw.githubusercontent.com/lucide-icons/lucide/main/icons/{icon}.svg").read())
    svg = source.read_text(encoding="utf-8")
    svg = svg.replace('stroke="currentColor"', 'stroke="#b9eff0"')
    svg = svg.replace('stroke-width="2"', 'stroke-width="1.8"')
    symbol = Image.open(BytesIO(resvg_py.svg_to_bytes(svg_string=svg, width=74, height=74))).convert("RGBA")
    overlay = Image.new("RGBA", (128, 128))
    overlay.alpha_composite(symbol, ((128 - 74) // 2, (128 - 74) // 2))
    glow = overlay.filter(ImageFilter.GaussianBlur(2))
    glow.putalpha(glow.getchannel("A").point(lambda x: round(x * 0.28)))
    overlay = Image.alpha_composite(glow, overlay)
    # Keep the intermediate layer in memory; RimWorld loads only the composed sprite.
    final = Image.alpha_composite(base, overlay)
    final.save(MODULES / f"{module}.png")

print(f"Generated 1 casing and {len(ICONS)} final module sprites; use build_building_sprites.py for buildings")
