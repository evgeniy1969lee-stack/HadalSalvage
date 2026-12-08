# Экран наручного сонара: схема URP Unlit Shader Graph (`SG_SonarScreen`)

Живая рабочая версия — `Assets/_Project/Shaders/SonarScreen.shader` (`Hadal/SonarScreen`, тот же результат, один HLSL-проход).
Эта схема нужна, чтобы художник мог переделать экран в графе, **не трогая C#**: имена свойств совпадают 1-в-1,
`SonarScreenDisplay` заполняет их через `Shader.PropertyToID`. Весь расчёт — в пространстве экрана `P = UV*2-1`
(центр = игрок, +Y = «вперёд» по взгляду).

## Настройки графа
- Graph Settings → Active Targets: **Universal**; Material: **Unlit**; Surface Type: **Opaque**; Render Face: **Both**; Alpha Clipping: off.
- Без Transparent и без Depth Texture/Opaque Texture — бюджет 60+ FPS на GTX 1060 / Steam Deck: один дешёвый проход.

## Blackboard (Exposed ✔ = видно в материале)
| Имя / Reference | Тип | Значение | Кем задаётся |
|---|---|---|---|
| `_BaseColor` | Color | (0.22, 1.0, 0.42) HDR-интенсивность 1 | материал |
| `_BgColor` | Color | (0.004, 0.028, 0.014) | материал |
| `_TargetsTex` | Texture2D (Default: Black, **Use Tiling & Offset: off**) | 8×1 RGBAFloat, Point, Clamp | `SonarScreenDisplay` |
| `_Power` | Float, Slider 0–1 | 1 | `SonarScreenDisplay` (плавное включение при подъёме руки) |
| `_PingProgress` | Float | 2 (= выключено) | `SonarScreenDisplay` (0→1 за 1.6 с после пинга) |
| `_SweepSpeed` | Float | 0.45 (оборотов/с) | материал |
| `_GridCells` | Float | 8 | материал |
| `_Range` | Float | 6 | `SonarScreenDisplay` (только для справки/подписей, расчёт не требует) |

Все Reference-имена начинаются с `_` и должны совпадать с таблицей буква в букву.

## Ноды (слева направо)

### 1. Координаты
- `UV` → **Multiply** (2) → **Subtract** (1) = `P` (Vector2).
- `P` → **Length** = `r`.
- `P` → **Arctangent2** (A = `P.x`, B = `P.y` **− 0.0001**: `atan2(0,0)` даёт NaN на GPU и «глушит» весь сигнал) → **Divide** (6.2831853) → **Fraction** = `ang01` (0 вверху, по часовой).
- Split `P` = `Px`, `Py`.

### 2. Сетка
- **Кольца:** `r` → Multiply (3) → Add (0.5) → Fraction → Subtract (0.5) → Absolute → Divide (3) = `ringD`; `ringD` → **Smoothstep** (Edge1 0, Edge2 0.012, In=ringD) → **One Minus** = `rings`.
- **Перекрестие:** Absolute(`Px`), Absolute(`Py`) → **Minimum** → Smoothstep (0, 0.008) → One Minus = `cross`.
- **Мелкая клетка:** `P` → Multiply (`_GridCells` × 0.5) → Add (0.5) → Fraction → Subtract (0.5) → Absolute → Split → Minimum(x,y) → Smoothstep (0, 0.018) → One Minus → Multiply (0.35) = `fine`.
- `grid` = **Saturate**( `rings`×0.9 + `cross`×0.55 + `fine` ).

### 3. Бегущий радиальный луч
- **Time** (Time) × `_SweepSpeed` → Fraction = `sweep`.
- `sweep` − `ang01` → Fraction = `behind` (0 у луча, растёт назад по ходу).
- `behind` → Multiply (−7) → **Exponential** → Multiply (0.85) = `tail`.
- `behind` → **Step** (Edge `behind`, In 0.004 → т.е. 1 у самой кромки) → Multiply (0.6) = `edge`.
- `beam` = `tail` + `edge`.

### 4. До 8 затухающих целей (Vector4 → текстура 8×1)
В Shader Graph нельзя вывести `Vector4[]` как свойство, поэтому цели идут текстурой `_TargetsTex` (так «Vector4-массив» передаётся без ограничений SRP Batcher).
- **Custom Function** (Type = **File**, Name = `SonarTargets`, Source = `Assets/_Project/Shaders/SonarTargets.hlsl`):
  входы `P (Vector2)`, `Targets (Texture2D)` ← свойство `_TargetsTex`, `SweepPhase (Float)` ← `sweep`; выход `Blips (Float)`.
- Внутри (см. `.hlsl`): 8 итераций `SAMPLE_TEXTURE2D_LOD` по `((k+0.5)/8, 0.5)`; для каждой цели — яркая точка (`smoothstep(0.075, 0.03, d)`), у целей выше/ниже игрока (|w| > 0.3) — пустое кольцо, мягкое гало, множитель `z` (затухание, считается в C#), подсветка при проходе луча.

### 5. Кольцо дальнего пинга
- `abs(r − _PingProgress)` → Smoothstep (0, 0.035) → One Minus → Multiply (**One Minus** `_PingProgress`) = `ringPing`.
- **Branch** (Predicate: `_PingProgress` ≥ 0 **And** ≤ 1, True = `ringPing`, False = 0). Дёшево: без ветвления по пикселям можно заменить на Multiply с `Step`.

### 6. Сборка сигнала
- `signal` = **Saturate**( `grid`×0.42 + `beam`×0.55 + `Blips` + `ringPing`×0.9 ).

### 7. Эффект CRT
- **Развёртка:** `UV.y` × 260 + `Time`×5 → **Sine** → Multiply (0.14) → Add (0.86) = `scan`.
- **Шум:** `UV` × 180 → Floor, + Floor(`Time`×24) → **Simple Noise**/хэш → Subtract (0.5) → Multiply (0.07) = `noise`.
- **Виньетка:** **Smoothstep** (Edge1 1.0, Edge2 0.72, In=`r`) = `vignette`.
- **Круглая маска:** One Minus( Smoothstep (0.965, 0.985, `r`) ) = `mask`.

### 8. Цвет и выход
- `col` = `_BgColor` + `_BaseColor` × ( `signal` × `scan` + `noise` ) × `vignette`.
- `col` × `_Power` → **Multiply** `mask` → **Add** (0.003, 0.006, 0.005) × (1 − `mask`) (тёмная рамка вне круга).
- Результат → **Base Color** (Fragment). Smoothness/Metallic/Emission не используем: экран сам «светится» цветом.

## Как подменить
1. Создай граф по схеме, сохрани как `Assets/_Project/Shaders/SG_SonarScreen.shadergraph`.
2. В материале `M_Dev2_SonarScreen` смени Shader на `Shader Graphs/SG_SonarScreen`.
3. `SonarScreenDisplay` менять не нужно: он пишет только `_TargetsTex`, `_Power`, `_PingProgress`, `_Range`.

## Параметры для арт-тюнинга
- Цвет экрана — `_BaseColor` (HDR-интенсивность 1.2–2 даёт бленд с Bloom в Global Volume).
- Скорость луча — `_SweepSpeed`; плотность клетки — `_GridCells`.
- Дальность в метрах (6 пассивно / 40 пинг) и время жизни точек — только в `WristSonarTool` / `SonarScreenDisplay`.
