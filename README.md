# RancherKit

[![English](docs/english.svg)](README.en.md)

**0.0.3 · Slime Rancher 1 · Windows x64 · BepInEx 5**

RancherKit — неофициальный набор инструментов для модов первой Slime Rancher. Он добавляет в главное меню «Модификации» и «Кампании». Можно разделять прохождения по профилям и прикреплять свет или простые объекты к игровым сущностям через XML.

## Попробовать «Живой огонь»

После установки плагина скопируйте папку [emberlight](examples/emberlight) в `RancherKit/Packages` рядом с игровым EXE. Запустите игру, откройте «Модификации» и проверьте, что у «Живого огня» указан статус «Ресурсы загружены». Найдите огненного слайма в мире. Под ним появится тёплая подсветка. Сам пакет не создаёт слаймов и не меняет сохранения.

Весь мод помещается в одном файле [package.xml](examples/emberlight/package.xml).

```xml
<package schema="1" id="emberlight" name="Emberlight" ru="Живой огонь" version="0.0.3" kind="mod">
  <resources>
    <prefab id="ember" light="#FF8038" range="5.5" intensity="2.4" height="0.25" groundGlow="true" />
    <attach target="FIRE_SLIME" prefab="ember" />
  </resources>
</package>
```

Меняйте цвет `light`, радиус `range`, яркость `intensity` и смещение по высоте `height`. Параметр `groundGlow` добавляет пятно света на статических поверхностях. Оно помогает там, где материал игнорирует свет Unity. На ступенях и у обрывов возможны артефакты. Нет трассировки лучей и динамических теней.

Чтобы выключить мод, добавьте `enabled="false"` в открывающий тег `package`. Изменения ресурсов применяются после перезапуска. [Формат ресурсов, ограничения и примеры](docs/resources.md).

## Сборка и установка

1. Понадобятся Slime Rancher 1 для Windows с Mono, [BepInEx 5.4.23.6 x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6), .NET SDK и .NET Framework 4.7.2 Targeting Pack. Рекомендуем сделать резервную копию сохранений. Копирование каталога игры само по себе не разделяет профили Unity.
2. Скопируйте `Local.props.example` в `Local.props`. В `GameDir` укажите каталог, в котором находятся `SlimeRancher.exe` и папка `BepInEx`.
3. Откройте `RancherKit.sln` в Rider или выполните в PowerShell из корня проекта

```powershell
dotnet build RancherKit.sln -c Release -m:1
.\tests\bin\Release\net472\RancherKit.Tests.exe
```

4. Закройте игру. Из `src/SlimeRancher/bin/Release/net472` скопируйте только `RancherKit.Core.dll` и `RancherKit.SlimeRancher.dll` в `BepInEx/plugins/RancherKit`. Для удаления плагина уберите эти две библиотеки при закрытой игре.

## Кампании и профили

Скопируйте папки [valley](examples/valley) и [coast](examples/coast) в `RancherKit/Packages`. В разделе «Кампании» выберите «Долина» или «Побережье», подтвердите выход и снова запустите игру. Теперь у каждого профиля свои настройки, сохранения и кнопка «Продолжить». Для возврата выберите «Обычная игра».

Примеры используют стандартную карту и сюжет. Собственные сценарии пока не исполняются. [Пути к файлам и восстановление выбора](docs/profiles.md).

## Для разработчиков

[Ядро](src/Core) проверяет пакеты и хранит выбор профиля без зависимости от Unity. [Адаптер Slime Rancher](src/SlimeRancher) подключается к игре и создаёт объекты. Сторонние плагины BepInEx работают во всех профилях. Файлы игры и BepInEx в репозиторий не входят.
