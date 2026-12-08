# Стекло визора шлема: схема URP Shader Graph (`SG_VisorGlass`), Задача 6

Рабочая версия: `Assets/_Project/Shaders/VisorGlass.shader` (`Hadal/VisorGlass`, материал `Art/Materials/M_VisorGlass.mat`).
Вся математика лежит в **`Assets/_Project/Shaders/VisorGlass.hlsl`**. Граф подключает этот файл одной нодой Custom Function,
поэтому граф и `.shader` дают одинаковую картинку. Имена свойств совпадают 1-в-1: `SuitVisorController` задаёт их
через `Shader.PropertyToID` и работает с любым из двух шейдеров.

## Как устроено (и почему без RenderFeature)

- **Стекло = меш-чаша на камере.** `MainCamera/Visor/VisorGlass`: процедурный меш (`VisorGlassMesh`, строит
  `SuitVisorController` сразу за near plane 0.05 м) закрывает обзор до ±74° по горизонтали, то есть FOV 75–85 и мониторы до 32:9.
  Вместо него можно поставить модель шлема: шейдер считает всё в экранных UV.
- **Очередь Transparent+50 (3050), ZTest Always, ZWrite Off.** Стекло рисуется после воды и частиц, но раньше строки визора (3100).
- **Сцена берётся из `_CameraOpaqueTexture`.** URP и так копирует её после опаков (в `PC_RPAsset` она включена).
  Для `Mobile_RPAsset` (Steam Deck) контроллер включает её только камере игрока: `requiresColorOption = On`.
  Второго рендера сцены нет, `ScriptableRendererFeature` не нужен, Render Graph не меняется.
- **Ограничение opaque-текстуры:** в ней нет прозрачных объектов (лучи `LightShaft`, частицы). Поэтому картинку
  заменяют только крупные капли, ореол трещин и туман. Мелкая морось лишь бликует и затеняет край, иначе в дымке
  каждая капля «вырезала» бы тёмную точку.
- **Стоимость:** чистый визор = 1 выборка сцены и суперэллипс рамки на пиксель. Капли (2 процедурных слоя и 1 текстура),
  трещины (3 выборки маски и 2 выборки сцены в ореоле) и туман (6 выборок размытия только в запотевших пикселях)
  считаются только при ненулевых значениях: ветки по uniform и по маскам, без переключения ключевых слов и вариантов.

## Graph Settings
- Active Targets: **Universal**; Material: **Unlit**; Surface Type: **Transparent**.
- Blending Mode: **Premultiply** (URP Unlit не домножает Base Color на альфу, а функция отдаёт уже премультиплированный цвет).
- Render Face: **Both**; Depth Write: **Force Disabled**; Depth Test: **Always**; Alpha Clipping: off; Cast Shadows: off.
- Allow Material Override: off. Очередь 3050 ставит `SuitVisorController` (`renderQueue = Transparent + 50`).

## Blackboard (все Exposed, Reference строго как в таблице)
| Reference | Тип | Значение по умолчанию | Кем задаётся |
|---|---|---|---|
| `_WaterDrops` | Float, Slider 0–1 | 0 | `SuitVisorController`: течь скафандра + `AddSplash` |
| `_FogIntensity` | Float, Slider 0–1 | 0 | `SuitVisorController`: O2 < 25 %, паника от задержки дыхания, выдохи |
| `_CrackMask` | Float, Slider 0–3 | 0 | `SuitVisorController`: число ударов; дробная часть = трещина бежит от точки удара |
| `_CrackFlash` | Float, Slider 0–1 | 0 | `SuitVisorController`: вспышка в момент удара |
| `_CrackTransform` | Vector4 | (1, 1, 0, 0) | `SuitVisorController`: xy = отражение рисунка, zw = сдвиг (своя раскладка на каждую серию) |
| `_DropsTex` | Texture2D, **Use Tiling & Offset: off**, Mode: Default | `T_VisorDrops` | материал |
| `_CrackTex` | Texture2D, **Use Tiling & Offset: off**, Mode: Black | `T_VisorCracks` | материал |
| `_FogColor` | Color | (0.42, 0.55, 0.57, 1); a = молочная подсветка в темноте | материал |
| `_FrameColor` | Color | (0.62, 0.45, 0.22, 1), латунь | материал |
| `_Refraction` | Float, Slider 0–3 | 1.6 (сила линзы капель; больше 1 = перевёрнутый вид) | материал |
| `_Chromatic` | Float, Slider 0–0.02 | 0.004 (сдвиг RGB вдоль трещин, в UV) | материал |
| `_FrameInset` | Float, Slider 0.9–1.3 | 1.06 (1 = стекло касается краёв кадра, рамка только в углах) | материал |

## Ноды

1. **Screen Position** (Mode: **Default**) → порт `ScreenUV` (Vector2 берёт xy сам; можно через Swizzle `xy`).
2. **Time** → выход `Time` → порт `TimeSec`.
3. Все свойства Blackboard тянутся прямо в одноимённые порты.
4. **Custom Function**: Type **File**; Source `Assets/_Project/Shaders/VisorGlass.hlsl`; Name **`VisorGlass`**
   (Precision: Single или Inherit; граф вызовет `VisorGlass_float`). Порты строго в этом порядке:

   | # | Вход | Тип | Подключить |
   |---|---|---|---|
   | 1 | `ScreenUV` | Vector 2 | Screen Position (Default) |
   | 2 | `TimeSec` | Float | Time.Time |
   | 3 | `WaterDrops` | Float | `_WaterDrops` |
   | 4 | `FogIntensity` | Float | `_FogIntensity` |
   | 5 | `CrackMask` | Float | `_CrackMask` |
   | 6 | `CrackFlash` | Float | `_CrackFlash` |
   | 7 | `DropsTex` | Texture 2D | `_DropsTex` |
   | 8 | `CrackTex` | Texture 2D | `_CrackTex` |
   | 9 | `CrackTransform` | Vector 4 | `_CrackTransform` |
   | 10 | `FogColor` | Vector 4 | `_FogColor` |
   | 11 | `FrameColor` | Vector 4 | `_FrameColor` |
   | 12 | `Refraction` | Float | `_Refraction` |
   | 13 | `Chromatic` | Float | `_Chromatic` |
   | 14 | `FrameInset` | Float | `_FrameInset` |

   | Выход | Тип | Подключить |
   |---|---|---|
   | `Color` | Vector 3 | Fragment → **Base Color** |
   | `Alpha` | Float | Fragment → **Alpha** |

5. Сэмплер отдельной нодой не нужен: функция берёт его из `UnityTexture2D` (`DropsTex.samplerstate`).
   Wrap задаёт импорт текстур: морось Repeat, трещины Clamp.

В превью графа сцены нет (`SHADERGRAPH_PREVIEW`): вместо неё рисуется градиент, остальное работает как в игре.

## Что внутри функции (по шагам, для художника)
1. **Капли**: два процедурных слоя стекающих капель (4.5 и 10 колонок на высоту кадра). Капля ползёт рывками,
   набухает и усыхает, оставляет мокрый след с бусинками. Внутри капли сцена сдвинута на `-вектор от центра × _Refraction`
   (капля-линза переворачивает вид), тонкий тёмный ободок, блик-полумесяц сверху и каустика снизу.
   Неподвижная морось берётся из `_DropsTex`: доля видимых капель = `_WaterDrops × 0.5`, каждая медленно появляется и высыхает.
2. **Трещины**: `_CrackTex.rgb` хранит трещины 1-го, 2-го и 3-го удара, `a` хранит путь от точки удара. Удар k раскрывается,
   когда `_CrackMask − (k−1)` пробегает путь 0→1. По градиенту маски строится нормаль скола: вдоль неё сцена
   ломается и расходится по каналам (R на +сдвиг, B на −сдвиг). Ядро трещины даёт блик (одна грань светлее), `_CrackFlash` усиливает всё в момент удара.
3. **Запотевание**: фронт идёт от краёв кадра (скруглённый прямоугольник плюс 2 октавы шума). При `_FogIntensity = 1` доходит до центра.
   Внутри фронта: размытие сцены диском из 6 точек, повёрнутым шумом на пиксель, и молочное рассеяние `_FogColor`.
   Мокрые следы капель протирают туман.
4. **Рамка шлема**: суперэллипс (степень 6, размер `_FrameInset`). За кромкой тёмная резина и латунная кромка,
   которую подсвечивает свет сцены. Внутри стекло слегка темнеет у края рамки.
5. Слои складываются премультиплированно: преломление → морось → туман → трещины → тень у рамки → рамка.

## Текстуры (Tools → Hadal → Bake Visor Textures)
- `Art/Textures/Visor/T_VisorDrops.png`, 512×512, бесшовный тайл: **RG** = вектор от центра капли / 10 текселей (0.5 = 0),
  **B** = купол капли (0 край → 1 центр), **A** = зерно 1..255 (порог плотности и фаза жизни).
- `Art/Textures/Visor/T_VisorCracks.png`, 2048×1024 (кадр вписан по высоте; 16:9 видит x ≈ 0.06..0.94):
  **R/G/B** = трещины 1/2/3-го удара (1 в ядре, 0 на краю ореола ~4.5 ширины линии), **A** = путь от точки удара 0..1.
- Импорт: sRGB **off**, без мипов, Bilinear, BC7 (Compressed HQ). Обе можно перерисовать вручную (Aseprite),
  сохранив раскладку каналов.

## Перевод материала на граф
1. Собрать граф по схеме, сохранить как `Assets/_Project/Shaders/SG_VisorGlass.shadergraph`.
2. В `M_VisorGlass` сменить Shader на `Shader Graphs/SG_VisorGlass`; текстуры и значения сохранятся по Reference-именам.
3. `Tools/Hadal/CreatePlayerRig` шейдер у существующего материала не трогает, только текстуры и очередь.

## Проверка в игре (Sector2_Test или Sandbox_Dev2)
- **F9**: течь 0.6 и визор 0.5 (капли + 2 удара); **3 (ЛКМ)**: заплатка всё снимает.
- **F10**: следующий удар по стеклу (после третьего снова целое); **F11**: слив O2 до нуля и обратно; **F12**: брызги на стекло.
- **Ctrl** дольше 3 с: паника и запотевание, на выдохе после задержки вспышка тумана.
