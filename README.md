# BioniXe — Modular Bionics

RimWorld 1.7 mod by Air01: customizable bionic implants with upgradeable modules, energy management, and Nichrome.

- [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3856139759)
- [Mod guide (French)](dev/DOCUMENTATION.md)
- [Workshop assets and instructions](dev/Workshop/README.md)
- [Steam description](dev/Workshop/STEAM_DESCRIPTION.txt)
- [Steam description with hosted images](dev/Workshop/STEAM_DESCRIPTION_IMAGES.txt)
- [Patch notes](dev/Workshop/PATCH_01.txt) · [File cleanup update](dev/Workshop/PATCH_02.txt)

![BioniXe cover](dev/Workshop/BioniXe-cover.png)

`prod/` is the installable mod. `dev/` contains the C# source, art sources, documentation, build tools, and Workshop materials. The small root `Workshop/` directory retains public image URLs already used by the live Steam description.

Build the release assembly with `dotnet build dev/Source/Bionix.Core.csproj -c Release`. For a Steam upload, use `prod/` as the mod folder; it contains the existing Workshop ID in `prod/About/PublishedFileId.txt`. Do not upload the repository root or `dev/`.
