# RancherKit 0.0.2

An unofficial, experimental modding toolkit for the first Slime Rancher on Windows x64.
The first prototype adds Mods and Campaigns to the main menu. English and Russian are supported.
The catalog displays BepInEx plugins, dependency diagnostics and local package metadata.
Campaign packages can opt into separate local profiles. Custom stories, maps and package code are not loaded.

## Build with Rider or the .NET CLI

1. Use a local installation of Slime Rancher (Mono), [BepInEx 5.4.23.6 x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6), the .NET SDK and .NET Framework 4.7.2 targeting pack.
2. Copy `Local.props.example` to `Local.props`. Set GameDir to the folder containing SlimeRancher.exe and BepInEx. Keep local binaries outside source control.
3. Open `RancherKit.sln` in Rider or run the commands below from PowerShell.

```powershell
dotnet build RancherKit.sln -c Release -m:1
.\tests\bin\Release\net472\RancherKit.Tests.exe
```

With the game closed, copy only RancherKit.Core.dll and RancherKit.SlimeRancher.dll from
`src/SlimeRancher/bin/Release/net472` to the game's `BepInEx/plugins/RancherKit` folder.
Remove those two files to uninstall this plugin. Back up saves before testing mods.
A second game directory alone does not isolate a Unity player profile.

## Catalog

Put one manifest in each `RancherKit/Packages/<folder>/package.xml` under the game directory.
Open the catalog again to refresh. Use lowercase IDs and numeric versions. The optional
`enabled="false"` flag marks an entry as disabled in this catalog only.

```xml
<package schema="1" id="sample" name="Test campaign" ru="Тестовая кампания"
         kind="campaign" profile="isolated" version="0.0.2" />
```

Use `kind="mod"` for a mod entry. Invalid metadata appears in Mods. Duplicate IDs are flagged.
The core has no Unity dependencies. Only the SlimeRancher adapter references game assemblies.
No game files or BepInEx binaries are included.

## Isolated profiles

Copy the valley and coast directories from [examples](examples) to RancherKit/Packages.
Select a campaign, confirm **Choose & quit**, then start the game again. Use **Original game** to return.
The selection persists. Old packages without the profile attribute remain metadata only.
Windows campaign saves, settings and Continue are scoped to %LOCALAPPDATA%\RancherKit\SlimeRancher\profile-&lt;id&gt;.
Keep IDs stable and unique. Close the game and back up the entire profile before changes.
To reset selection, rename active.txt in the parent directory. If a selected package is missing or invalid,
the plugin reports the issue and the game uses its original storage. Steam and external plugin state are outside this isolation.

## По-русски

Откройте «Модификации» для просмотра плагинов BepInEx или «Кампании» для просмотра описаний.
Для возврата нажмите «Назад» или Esc. Язык определяется по подписи кнопки настроек.
В 0.0.2 есть отдельные профили кампаний с переключением через перезапуск. [Примеры и восстановление](docs/profiles.md).

Для сборки укажите локальный путь к игре с BepInEx в Local.props по образцу Local.props.example.
Откройте RancherKit.sln в Rider и соберите конфигурацию Release. Команды сборки и проверки приведены выше.
Перед тестами сделайте резервную копию сохранений. Копирование папки игры само по себе не разделяет профили.
