# RancherKit Studio · 0.0.7

[English](#english) · [RancherKit](../README.md)

Это первый инструмент расстановки объектов в загруженном мире. Для пробы создайте отдельное ранчо в [профиле кампании](profiles.md). Установите [outpost](../examples/outpost) и перезапустите игру. Откройте «Модификации» и проверьте, что ресурсы загрузились. Выйдите из дома на свободную площадку.

## Управление

| Клавиши | Действие |
| --- | --- |
| F7 | Открыть или закрыть Studio. Игра продолжает идти. |
| F6 | Выбрать следующий шаблон. Надпись 7Zee указывает требуемый уровень. |
| G | Включить или выключить сетку с шагом 0,5 по горизонтали. |
| R | Повернуть на 15°. |
| Enter | Подтвердить установку или перенос. Прицельтесь в ровную неподвижную поверхность в пределах 30 игровых единиц. |
| M / X | Начать перенос или убрать ближайший объект. Направьте прицел на землю у основания в радиусе 1,5. |
| Backspace | Отменить перенос. |
| Ctrl+Z / Ctrl+Y | Отменить или повторить правку. Доступны последние 40 шагов до выгрузки карты. |
| F8 | Переключать фильтры, включая режим без фильтра. Работает и вне Studio с пакетом [softlight](../examples/softlight). |

Зарядная станция восстанавливает до 12 единиц энергии раз в секунду в радиусе 3. Из нескольких станций действует самая мощная. Маяк доступен с первого ранга 7Zee. Мод не добавляет позиций в магазин и меню T.

## Свой объект

Сохраните этот пример как `RancherKit/Packages/garden/package.xml` в папке игры и перезапустите её. Найдите «Фонарь» клавишей F6.

```xml
<package schema="1" id="garden" name="Garden" ru="Сад" version="1.0" kind="mod">
  <resources>
    <building id="lamp" name="Lamp" ru="Фонарь" effect="glow">
      <part shape="cylinder" color="#254360" y="0.6" w="0.2" h="1.2" d="0.2"/>
      <part shape="sphere" color="#FFCE76" y="1.4" w="0.5" h="0.5" d="0.5"/>
    </building>
    <prefab id="glow" light="#FFB851" height="1.4" range="4" intensity="1.2"/>
  </resources>
</package>
```

- В одном `building` или `gadget` от 1 до 24 деталей. Формы — `cube`, `cylinder`, `sphere`. Центр задают `x y z`, размеры — `w h d`, наклон вокруг оси Z — `tilt` в градусах. Высота отсчитывается от поверхности по Y.
- `rank` задаёт минимальный ранг 7Zee, `effect` ссылается на prefab внутри пакета. У `gadget` есть `charge` (1–100) и `radius` (0,5–8). [Пример мастерской](../examples/outpost/package.xml).
- [Aurora](../examples/aurora/package.xml) выбирает вариант по идентификатору сущности и проценту `chance`. Скорость и прыжок умножаются на `speed` и `jump` при наличии SlimeRandomMove. Слайм сохраняет исходный вид в инвентаре, еду и плорт. После вакпака у новой сущности может быть другой вариант. Видимый цвет зависит от шейдера тела.
- `particles` задаёт цвет, число частиц в секунду, время жизни, размер, скорость и радиус. В одном источнике до 96 частиц одновременно. Укажите его ID в атрибуте `particles` у prefab. [Формат ресурсов](resources.md).
- [Soft Light](../examples/softlight/package.xml) задаёт цветовой слой `grade`, его непрозрачность `strength` от 0 до 0,35 и затемнение краёв `vignette` от 0 до 0,7. После запуска фильтр выключен.

## Где хранятся изменения

Каждая правка сразу записывается в XML, отдельно от игрового сохранения. В Windows ищите `%LOCALAPPDATA%\RancherKit\SlimeRancher\original\Studio` или `profile-<id>\Studio` в том же корне. Для каждого имени сохранения и набора регионов есть свой файл. При повторном использовании имени в том же профиле может вернуться старая расстановка. Предыдущая запись хранится в `.bak`. При закрытой игре сделайте копию обоих файлов перед восстановлением.

В одном файле до 128 объектов. При отключении пакета записи остаются и учитываются в лимите. Верните пакет с прежними ID, чтобы снова увидеть объекты. Редактор не изменяет ландшафт или исходные объекты. Детали не имеют коллизий и могут пересекаться. Время и автосохранение игры не останавливаются.

## English

Install [outpost](../examples/outpost) under `RancherKit/Packages`, restart and check Mods. Use a test save in a [campaign profile](profiles.md). The world keeps running while you edit, including regular autosaves.

| Keys | Action |
| --- | --- |
| F7 / F6 | Toggle Studio / select next template. A 7Zee number indicates a rank requirement. |
| G / R | Toggle the 0.5-unit horizontal grid / rotate 15°. |
| Enter | Place or confirm a move. Aim at a fairly level, static surface within 30 units. |
| M / X | Move or remove the closest Studio object. Aim at the ground within 1.5 units of its base. |
| Backspace | Cancel a move. |
| Ctrl+Z / Ctrl+Y | Undo or redo up to 40 edits until the map unloads. |
| F8 | Cycle filters including off, also available outside Studio with [softlight](../examples/softlight). |

Save the [lamp example](#свой-объект) as `RancherKit/Packages/garden/package.xml`, restart and select Lamp using F6. Each building or gadget consists of 1–24 parts. Choose `cube`, `sphere` or `cylinder`, set the local center with `x y z`, dimensions with `w h d` and rotation around Z in degrees with `tilt`. Y is up. Use `rank` to require a 7Zee level and `effect` to reference a local prefab. A gadget restores `charge` energy (1–100) every second within `radius` (0.5–8). Only the strongest nearby station applies. There are no store or T menu entries.

[Aurora](../examples/aurora/package.xml) selects a variant by actor ID and percentage `chance`. Movement and jump multipliers require SlimeRandomMove. Inventory, diet and plorts use the original type. A new actor after vacuuming may get a different variant. Body tint depends on shader support. A prefab can reference a `particles` emitter by ID with color, rate per second, lifetime, speed, radius and size, limited to 96 live particles per emitter. [Soft Light](../examples/softlight/package.xml) defines a color overlay with strength 0–0.35 and vignette 0–0.7. Filters start disabled.

Each edit writes separate XML under `%LOCALAPPDATA%\RancherKit\SlimeRancher\original\Studio` or `profile-<id>\Studio` in the same root. Files are keyed by save name and region set. Reusing the same name may restore an earlier layout. The previous revision is kept as `.bak`. Back up both files with the game closed before restoring. Missing packages retain their entries and count toward the 128-object limit per file. Reinstall the same IDs to see the objects again. Studio edits package objects only. Parts have no collision and can overlap. Terrain and native structures are outside this prototype.
