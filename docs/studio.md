# RancherKit Studio · 0.0.8

[English](#english) · [RancherKit](../README.md)

## Первые пять минут

1. Установите [outpost](../examples/outpost), перезапустите игру и загрузите [тестовое сохранение](profiles.md). Нажмите **F7** в мире. Studio ставит игру на паузу и включает отдельную камеру. Если поблизости уже есть постройка Studio, камера покажет её.
2. Выберите «Арка ранчо» в **Библиотеке** слева, наведите курсор на землю и щёлкните левой кнопкой. Можно искать по названию или идентификатору пакета. Прокручивайте длинный список колёсиком. Если указан ранг 7Zee, сначала достигните его в игре.
3. Потяните красную, зелёную или синюю ручку **X, Y, Z**. Высота меняется по Y. Отпустите кнопку, чтобы записать всю правку одним действием. Для отмены во время перетаскивания нажмите Esc.
4. В **Свойствах** справа нажмите на число, введите значение и нажмите Enter. Подходят и запятая, и точка. Кнопки «+» и «−» меняют координату на текущий шаг, поворот — на 15°. Сетка округляет позицию на земле по X и Z, при перетаскивании по оси — величину сдвига. Прямой ввод точных чисел работает и с включённой сеткой.
5. Нажмите «Копия» и укажите место для второй арки. Перейдите на вкладку **Сцена** и выберите нужную арку по номеру. Камера приблизится к ней. Попробуйте отмену и повтор. Нажмите **F7** для возврата к игре.

## Управление

| Действие | Клавиши и мышь |
| --- | --- |
| Открыть или закрыть Studio, открыть справку, скрыть боковые панели | F7, F1, Tab |
| Выбрать объект или поставить шаблон | ЛКМ по объекту или поверхности. Enter также подтверждает установку |
| Осмотреться, сдвинуть камеру, приблизиться | Удерживайте ПКМ, среднюю кнопку или крутите колесо над миром |
| Лететь, менять высоту, ускориться | WASD, Q / E, Shift |
| Показать выбранный объект, вернуться к стартовому виду | F, Home |
| Перенести, сделать копию, удалить | M, Ctrl+D, Delete или X |
| Следующий шаблон, поворот, сетка | F6, R, G. Кнопка «Шаг» переключает 0,1 / 0,5 / 1 / 2 |
| Отменить текущую операцию | Esc. Backspace также отменяет перенос вне полей ввода |
| Отменить или повторить правку | Ctrl+Z / Ctrl+Y либо стрелки вверху. До 40 шагов до выгрузки карты |
| Цветовой фильтр | F8 с [softlight](../examples/softlight) |

Камера работает в пределах загруженного мира. Далёкие области могут не отображаться. При установке выберите неподвижную, достаточно ровную поверхность не дальше 100 игровых единиц. Перемещение по оси и ввод координат позволяют оставить объект в воздухе или под землёй. Чтобы снова найти его, используйте вкладку «Сцена».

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

В одном файле до 128 объектов. При отключении пакета записи остаются и учитываются в лимите. Верните пакет с прежними ID, чтобы снова увидеть объекты. Редактор не изменяет ландшафт или исходные объекты. Детали не имеют коллизий и могут пересекаться. Формат карт 0.0.7 сохранён.

## English

Install [outpost](../examples/outpost), restart and load a [test save](profiles.md). **F7** pauses gameplay and opens Studio. Choose a Library thumbnail and click on level ground to place it. Scroll the list or search by name or package ID. Click a Scene row to focus the camera. Drag a colored X/Y/Z handle, then release to commit one edit. Y is up. Click a number in Properties to replace it, then press Enter. Both decimal separators work.

| Keys | Action |
| --- | --- |
| F7 / F1 / Tab | Enter or leave Studio / controls / toggle side panels |
| LMB / Enter | Select an object or confirm placement / confirm placement or text |
| RMB / MMB / wheel | Look around / pan / dolly |
| WASD / Q E / Shift | Fly / altitude / boost |
| F / Home | Focus selection / reset view |
| M / Ctrl+D / Delete or X | Move to surface / duplicate / remove |
| F6 / R / G | Next template / rotate 15° / toggle snapping |
| Esc | Cancel the current operation |
| Ctrl+Z / Ctrl+Y | Undo / redo up to 40 edits until the map unloads |
| F8 | Cycle [softlight](../examples/softlight) filters |

Step cycles 0.1, 0.5, 1 and 2. Snap rounds ground X/Z positions or the distance moved along an axis. Number input bypasses snapping. New objects require a fairly level static surface within 100 units. Axis drags can move objects underground or into the air. Use Scene to find them again. The camera only shows loaded areas.

Save the [lamp example](#свой-объект) as `RancherKit/Packages/garden/package.xml`, restart and select Lamp using F6. Each building or gadget consists of 1–24 parts. Choose `cube`, `sphere` or `cylinder`, set the local center with `x y z`, dimensions with `w h d` and rotation around Z in degrees with `tilt`. Y is up. Use `rank` to require a 7Zee level and `effect` to reference a local prefab. A gadget restores `charge` energy (1–100) every second within `radius` (0.5–8). Only the strongest nearby station applies. There are no store or T menu entries.

[Aurora](../examples/aurora/package.xml) selects a variant by actor ID and percentage `chance`. Movement and jump multipliers require SlimeRandomMove. Inventory, diet and plorts use the original type. A new actor after vacuuming may get a different variant. Body tint depends on shader support. A prefab can reference a `particles` emitter by ID with color, rate per second, lifetime, speed, radius and size, limited to 96 live particles per emitter. [Soft Light](../examples/softlight/package.xml) defines a color overlay with strength 0–0.35 and vignette 0–0.7. Filters start disabled.

Each edit writes separate XML under `%LOCALAPPDATA%\RancherKit\SlimeRancher\original\Studio` or `profile-<id>\Studio` in the same root. Files are keyed by save name and region set. Reusing the same name may restore an earlier layout. The previous revision is kept as `.bak`. Back up both files with the game closed before restoring. Missing packages retain their entries and count toward the 128-object limit per file. Reinstall the same IDs to see the objects again. Studio edits package objects only. Parts have no collision and can overlap. Terrain and native structures are outside this prototype.
