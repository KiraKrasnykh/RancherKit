# RancherKit

[![Русский](docs/russian.svg)](README.md)

**0.0.7 · Slime Rancher 1 · Windows x64 · BepInEx 5**

RancherKit is an unofficial toolkit for the first Slime Rancher. It adds Mods and Campaigns to the main menu. You can keep playthroughs in separate profiles and attach lights or simple objects to actors using XML.

## RancherKit Studio · first prototype

Copy [outpost](examples/outpost) into `RancherKit/Packages` beside the game executable. Restart the game, load a test save and press **F7**. Aim at the ground. **F6** cycles objects, **R** rotates and **Enter** places. Try putting a ranch arch near the entrance and an energy well beside it. The beacon requires 7Zee rank 1.

Studio keeps placements in a separate XML file. Only package objects are editable. There are no collisions or terrain tools yet. The game keeps running, the well restores energy and regular autosaves continue.

Two optional packs are available. [Aurora](examples/aurora) gives some pink slimes a polar tint, sparkles and a higher jump. [Soft Light](examples/softlight) adds two color filters on **F8**.

[Controls, storage and creating a first object](docs/studio.md#english)

## Try Emberlight

After installing the plugin, copy [emberlight](examples/emberlight) into `RancherKit/Packages` next to the game executable. Launch the game and check for **Resources loaded** under Mods. Find a fire slime in the world to see the warm light beneath it. The package does not spawn slimes or change save data.

The entire mod fits in one [package.xml](examples/emberlight/package.xml).

```xml
<package schema="1" id="emberlight" name="Emberlight" ru="Живой огонь" version="0.0.3" kind="mod">
  <resources>
    <prefab id="ember" light="#FF8038" range="5.5" intensity="2.4" height="0.25" groundGlow="true" />
    <attach target="FIRE_SLIME" prefab="ember" />
  </resources>
</package>
```

Edit the color, range, intensity and vertical offset. The optional ground glow overlays static surfaces that ignore extra Unity lights. It can clip on steps and ledges. This effect uses no ray tracing or dynamic shadows.

To disable the mod add `enabled="false"` to the opening package tag. Restart after resource changes. [Resource format and limits](docs/resources.md#english).

## Build and install

1. Use Slime Rancher 1 for Windows (Mono), [BepInEx 5.4.23.6 x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6), .NET SDK and .NET Framework 4.7.2 targeting pack. Back up saves first. A second game directory alone does not isolate a Unity player profile.
2. Copy `Local.props.example` to `Local.props`. Set GameDir to the folder containing SlimeRancher.exe and BepInEx.
3. Open `RancherKit.sln` in Rider or run these commands from the repository root in PowerShell.

```powershell
dotnet build RancherKit.sln -c Release -m:1
.\tests\bin\Release\net472\RancherKit.Tests.exe
```

4. Close the game. Copy only `RancherKit.Core.dll` and `RancherKit.SlimeRancher.dll` from `src/SlimeRancher/bin/Release/net472` into `BepInEx/plugins/RancherKit`. Remove those two libraries with the game closed to uninstall.

## Campaign profiles

Copy [valley](examples/valley) and [coast](examples/coast) to `RancherKit/Packages`. Select a campaign and confirm **Choose & quit**. Start the game again. Each profile has its own saves, settings and Continue button. Select **Original game** to return. The examples use the original map and story. Custom scripts are not executed.

Profiles live in `%LOCALAPPDATA%\RancherKit\SlimeRancher\profile-<id>`. Keep IDs stable. Close the game and back up the entire profile before changes. To reset selection, rename active.txt in the parent directory. If a selected package is missing or invalid, the plugin reports the issue and the game uses its original storage. Steam and external plugin state are outside this isolation.

## Development

[Core](src/Core) validates packages and stores profile selection independently of Unity. The [Slime Rancher adapter](src/SlimeRancher) integrates with the game and creates visual objects. BepInEx plugins are shared across profiles. No game files or BepInEx binaries are included.
