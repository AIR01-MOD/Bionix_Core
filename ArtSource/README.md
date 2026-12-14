# BioniXe sprites

Four transparent source images were generated with the built-in image generator:

- `BionixWorkbench.png`: vanilla-inspired top-down 3×1 implant bench, blue steel, copper clamps and diagnostic panel.
- `BionixModuleWorkbench.png`: matching 2×1 module bench with a circular socket and precision tools.
- `BionixOperationTable.png`: matching 1×2 surgical bed with rails, restraints and monitors.
- `ModuleBase.png`: empty circular blue-steel module casing with copper contacts, no badge or dot.

Each prompt required a single isolated object, transparent background, no text and no star. For each building, the north, east and west views rotate the tabletop layout while keeping the visible vertical facade along the bottom edge of the image. The north and south source files in `BuildingComplete` are named for their final in-game directions. `tools/build_building_sprites.py` prepares the four directional building sprites; `tools/generate_sprites.py` composes module-specific pictograms on the shared casing. The 38 pictograms are derived from [Lucide](https://github.com/lucide-icons/lucide) SVG files under `ArtSource/Lucide`, whose ISC license is included there.
