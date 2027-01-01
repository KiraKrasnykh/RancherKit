# Визуальные ресурсы

[Studio 0.0.8 · Постройки, слаймы, частицы и фильтры](studio.md) · [English guide](studio.md#english)

[English](#english)

Положите `package.xml` и PNG в одну папку внутри `RancherKit/Packages`. Содержимое одного блока `resources` загружается при запуске. Пакеты `kind="mod"` работают во всех профилях. Ресурсы `kind="campaign"` действуют только в выбранном изолированном профиле. У пакетов с одинаковым ID загрузка ресурсов блокируется. Ошибки смотрите в `BepInEx/LogOutput.log`. Загружайте только доверенные пакеты.

## Пример с текстурой

Для примера подготовьте собственный файл `tile.png`. После загрузки у розовых слаймов появится маленькая декоративная сфера. Физических столкновений у неё нет.

```xml
<package schema="1" id="marker" name="Marker" ru="Метка" version="1.0" kind="mod">
  <resources>
    <texture id="tile" file="tile.png" />
    <material id="paint" texture="tile" color="#FFCC88" />
    <prefab id="orb" shape="sphere" material="paint" size="0.22" height="1.2" />
    <attach target="PINK_SLIME" prefab="orb" />
  </resources>
</package>
```

| Элемент | Параметры и ограничения |
| --- | --- |
| texture | До 4 PNG на пакет. Каждый до 4 МиБ и 2048 × 2048. В имени файла допустимы латинские буквы, цифры, дефис и подчёркивание перед .png. Вложенные пути запрещены. |
| material | Шейдер Sprites/Default. Необязательные текстура и цвет #RRGGBB. По умолчанию цвет белый. |
| prefab | Сфера sphere или куб cube с материалом. Размер 0,01–4. Смещение height по локальной оси Y от −5 до 5. Можно использовать один свет без геометрии. |
| light | Атрибут prefab в формате #RRGGBB. Радиус range от 0,1 до 15, яркость intensity от 0 до 8. |
| groundGlow | Атрибут prefab. При true добавляет градиент на поверхности под источником. По умолчанию выключен. |
| attach | Имя игрового Identifiable.Id и локальный ID шаблона. Одна привязка на тип объекта в пакете. |

В блоке до 64 элементов. Имена ресурсов уникальны внутри пакета, начинаются со строчной латинской буквы и содержат до 48 знаков из a–z, цифр, дефисов и подчёркиваний. Дробные числа в XML пишите через точку.

## Как работает свет

[Живой огонь](../examples/emberlight/package.xml) создаёт точечный источник без теней. Материалы могут его игнорировать. Для таких поверхностей опция groundGlow строит дополнительную сетку по попаданиям вертикальных лучей физики. Учитываются статические коллайдеры. Пятно ограничено 58% радиуса света и максимум четырьмя единицами мира. Это приближение не моделирует отражения или преграды. Возле стен, ступеней и подвижных объектов возможны погрешности.

В `BepInEx/config/org.rancherkit.slimerancher.cfg` настройка `MaxPointLights` ограничивает число ближайших активных источников на расстоянии до 40 единиц от основной камеры. По умолчанию 8, диапазон 0–32. Значение 0 отключает свет и пятна. После правок перезапустите игру.

## English

Place `package.xml` and your own `tile.png` together in one folder under `RancherKit/Packages`. The XML example above attaches a small decorative sphere to pink slimes. A mod runs in every profile, while a campaign loads resources only in its selected profile. Use one resources block per package. Restart to apply changes. Check `BepInEx/LogOutput.log` for load errors.

Up to 64 elements, 4 PNGs per package, 4 MiB and 2048 × 2048 per file. Use simple filenames without paths. Local IDs must start with a lowercase ASCII letter and contain up to 48 lowercase letters, digits, underscores or hyphens. Materials use Sprites/Default, an optional texture and an optional #RRGGBB tint. A prefab can combine a sphere or cube and a point light. Size is 0.01–4, height is −5 to 5, light range is 0.1–15 and intensity is 0–8. Use one attachment per Identifiable.Id per package.

The optional groundGlow projects an additive gradient onto static colliders. It does not account for walls and may clip on ledges. Edit MaxPointLights (0–32, default 8) in `BepInEx/config/org.rancherkit.slimerancher.cfg` to limit nearby lights within 40 world units. Zero disables both point lights and ground projections.

## C# API

```csharp
var visual = RancherKit.SlimeRancher.Plugin.SpawnVisual("marker", "orb", ownerTransform);
```

Вызывайте на главном потоке Unity после загрузки RancherKit. Метод возвращает дочерний объект или null, если пакет, шаблон или родитель недоступны. Общие материалы и текстуры принадлежат плагину.

Call on the Unity main thread after RancherKit loads. Returns a child GameObject or null if unavailable. Shared materials and textures belong to the plugin.
