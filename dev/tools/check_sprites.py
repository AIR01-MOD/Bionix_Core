"""Verify every referenced custom sprite and every generated module layer."""
from pathlib import Path
import xml.etree.ElementTree as ET
from PIL import Image

project = Path(__file__).resolve().parents[2]
root = project / "prod"
textures = root / "Textures"
references = []
for path in (root / "Defs").rglob("*.xml"):
    for item in ET.parse(path).getroot():
        graphic = item.find("graphicData")
        if graphic is None:
            continue
        tex = graphic.findtext("texPath", "")
        if tex.startswith("Bionix/"):
            references.append((tex, graphic.findtext("graphicClass")))

missing = []
for tex, kind in references:
    base = textures / tex
    if kind == "Graphic_Multi":
        for direction in ("north", "south", "east", "west"):
            if not Path(f"{base}_{direction}.png").exists():
                missing.append(f"{tex}_{direction}")
    elif not base.with_suffix(".png").exists():
        missing.append(tex)

assert not missing, f"Missing textures: {missing}"
assert len(list((textures / "Bionix" / "Modules").glob("*.png"))) == 38
for name, south_size in (("BionixWorkbench", (768, 256)),
                         ("BionixModuleWorkbench", (512, 256)),
                         ("BionixOperationTable", (256, 512))):
    originals = project / "dev" / "ArtSource" / "BuildingComplete"
    for direction in ("north", "south", "east", "west"):
        assert (originals / f"{name}_{direction}.png").exists(), (name, direction)
        expected = south_size[::-1] if direction in ("east", "west") else south_size
        path = textures / "Bionix" / "Buildings" / f"{name}_{direction}.png"
        with Image.open(path) as sprite:
            assert sprite.size == expected, (path, sprite.size, expected)
            assert sprite.mode == "RGBA" and sprite.getpixel((0, 0))[3] == 0, path
            # The fascia must stay on the image's south edge after every rotation.
            assert sprite.getpixel((sprite.width // 2, sprite.height - 8))[3] > 100, path
            # At the center, roof and facade form one continuous building silhouette.
            alpha = sprite.getchannel("A")
            center = sprite.width // 2
            covered = [y for y in range(sprite.height) if alpha.getpixel((center, y)) > 100]
            assert covered and len(covered) == covered[-1] - covered[0] + 1, path
print(f"OK: {len(references)} custom texture references, 38 final module sprites")
