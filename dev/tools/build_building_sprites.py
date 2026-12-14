"""Prepare the four complete, hand-composed building illustrations for RimWorld."""

from pathlib import Path
from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "dev" / "ArtSource" / "BuildingComplete"
OUTPUT = ROOT / "prod" / "Textures" / "Bionix" / "Buildings"
SIZES = {
    "BionixWorkbench": (768, 256),
    "BionixModuleWorkbench": (512, 256),
    "BionixOperationTable": (256, 512),
}
RESAMPLE = Image.Resampling.LANCZOS


def prepare(source: Image.Image, width: int, height: int, direction: str) -> Image.Image:
    """Trim transparent padding and fit complete artwork without layering parts."""
    image = source.convert("RGBA")
    # Generated PNGs can have faint isolated edge pixels outside the building.
    solid = image.getchannel("A").point(lambda alpha: 255 if alpha > 100 else 0)
    bounds = solid.getbbox()
    if bounds is None:
        raise ValueError("Building illustration has no visible pixels")
    image = image.crop(bounds)

    # East/west were previously made too broad by fitting both axes blindly.
    # Preserve the roof's width-to-height ratio when that would widen it.
    if direction in ("east", "west") and image.width / image.height < width / height:
        scaled_width = round(height * image.width / image.height)
        image = image.resize((scaled_width, height), RESAMPLE)
        result = Image.new("RGBA", (width, height))
        result.alpha_composite(image, ((width - scaled_width) // 2, 0))
        return result

    return image.resize((width, height), RESAMPLE)


def main() -> None:
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for name, south_size in SIZES.items():
        for direction in ("south", "north", "east", "west"):
            width, height = south_size if direction in ("south", "north") else south_size[::-1]
            source = Image.open(SOURCE / f"{name}_{direction}.png")
            image = prepare(source, width, height, direction)
            image.save(OUTPUT / f"{name}_{direction}.png")
            if direction == "south":
                image.save(OUTPUT / f"{name}.png")
            print(f"{name}_{direction}: {width}x{height}")


if __name__ == "__main__":
    main()
