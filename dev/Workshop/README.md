# Workshop page assets

- `WORKSHOP_PAGE.html`: local visual preview of the English page.
- `WORKSHOP_PAGE.md`: editable Markdown version.
- `STEAM_DESCRIPTION.txt`: English Steam BBCode without inline images.
- `STEAM_DESCRIPTION_IMAGES_TEMPLATE.txt`: English BBCode with placeholders for four image URLs.
- `STEAM_DESCRIPTION_IMAGES.txt`: English BBCode with direct links to the four images hosted on GitHub, ready to paste into Steam.
- `BioniXe-cover.png`: Workshop cover image under 2 MB.
- `../../prod/About/Preview.png`: in-game mod preview image.
- `section-workbench.png`, `section-operation.png`, `section-modules.png`, `section-nichrome.png`: English promotional images for the description, each under 2 MB.
- `implant-stats.png`: in-game BioniXe stat and slot example, also hosted in the root `Workshop/` directory for a stable Steam image URL.
- `workbench-menu.png`, `operation-menu.png`, `module-upgrades.png`, `nichrome-bar.png`: original game captures.
- `assets/`: mod sprites used by the local preview.
- `PATCH_01.txt` and `PATCH_02.txt`: short English update notes for the first two Workshop patches.

To update the published Steam page, open its author controls and select **Edit title & description**. Paste `STEAM_DESCRIPTION_IMAGES.txt`, save, and check the public rendering. If Steam does not display the externally hosted `[img]` links, add the four section images to the Workshop gallery instead.

The HTML preview is for local review. Steam accepts BBCode, not this page's HTML or CSS. The repository root `Workshop/` keeps copies of the public images already linked from the live Steam page.
