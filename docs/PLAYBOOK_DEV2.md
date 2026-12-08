# 🎨 PLAYBOOK: РАЗРАБОТЧИК №2 (КЕНТ / ДРУГ) — World, Atmosphere, Tools & Sound
**Проект:** *HADAL SALVAGE* (рабочее название) — 1st-Person Underwater Survival-Horror Extraction  
**Движок:** Unity 6 LTS (URP)  
**Твоя роль:** *Технический художник и Геймплей-дизайнер: 3D-модули в Blender, Свет и Туман, Игрок от 1-го лица, Инструменты, Шейдеры (Шлем/Сонар), Звук (FMOD), UI и Трейлер/Steam*  
**Твой стек ИИ:** `Claude Max ($100)` + `Claude Pro ($20)`  
**Роль напарника (Dev 1):** *Core Systems & AI Architect* (`Google AI Pro / Antigravity` + `Codex Plus` + `Claude Pro`)

---

## 1. Точные модели, уровни мышления и харнессы (Твой конфиг)

У тебя два аккаунта Anthropic — `Claude Max ($100)` и `Claude Pro ($20)`. На декабрь 2026 года у Anthropic вышло 5.5-е поколение моделей и точная шкала усилий (`/effort`). Если просто гонять `Opus` на максималке в одном чате на всё подряд, даже квота `Max` начнёт тормозить. Вот оптимальная схема.

### А. Твои харнессы и точные модели

1. **Харнесс №1 (Основной): Claude Code CLI** (`Claude Max $100`) в терминале корня Unity-проекта (+ в связке с **Unity MCP** и **MCP for Blender**!)
   * **Модели и алиасы в Claude Code (`/model <имя>`):**
     * **`Claude Opus 5.5`** (`/model opus`) — **тяжёлый калибр:** сложные URP Shader Graph / HLSL шейдеры (визор шлема с преломлением капель, CRT-сонар), физика плавания под водой и плавная камера. Стоит вдвое дороже Sonnet по квоте.
     * **`Claude Sonnet 5.5`** (`/model sonnet`) — **главная рабочая лошадка (80% всех задач!):** невероятно быстрая и умная модель с контекстом 1M; идеально пишет инструменты (`FlashlightTool`, `HarpoonTool`, `PlasmaCutter`, `LockerHidable`), UI рюкзака, FMOD-триггеры и скрипты `bpy` для Blender.
     * **`opusplan`** (`/model opusplan`) — **секретное оружие в Claude Code!** Автоматически планирует архитектуру на **`Opus 5.5`**, а сам код пишет на быстрой **`Sonnet 5.5`**.
     * **`Claude Haiku 5.5`** (`/model haiku`) — мгновенные мелкие правки, переименования материалов, простые DOTween-скрипты.
     * *(Важно: НЕ переключайся случайно на `Fable 5.2` (`/model fable`), он может списывать отдельные `usage credits` поверх подписки!)*
   * **Уровни мышления в Claude Code (`/effort <уровень>` или ползунок `Tab`):**
     * `low` — быстрый черновик, переименования, мелкие правки UI под твоим контролем.
     * `medium` *(дефолт)* — повседневный кодинг инструментов и Blender-скриптов.
     * `high` — **шейдеры, физика камеры в воде, интеграция с FMOD и сложные баги.**
     * `xhigh` — очень трудные графические баги (проблемы URP Render Graph в Unity 6, преломление стекла).
     * `max` — абсолютный максимум, держи только для 1–2 тупиковых проблем в месяц (иначе на обычных задачах модель «передумывает» и жжёт лимит).
     * **Секретная фишка — слово `ultrathink` прямо в тексте промпта:** не меняет постоянную настройку `/effort`, а включает максимальное мышление **только на один конкретный сложный запрос**!
     * **Фишка `ultracode` (для масштабной сборки):** если нужно прогнать большой рефакторинг или аудит всех префабов сразу с субагентами, пиши в промпте `ultracode` (но ест больше токенов).

2. **Харнесс №2 (Второй пилот и страховка): Claude Web (`Claude Pro $20` в браузере)**
   * Открой **Claude Projects** на втором мониторе на базе **`Claude Sonnet 5.5`** (`medium`/`high`).
   * Загрузи туда наш концепт-арт водолаза от 1-го лица, список локаций и GDD. Там ты:
     * Составляешь ТЗ на звук (SFX-листы для FMOD) и дизайн уровней;
     * Пишешь сценарий трейлера и Shorts;
     * Проверяешь PR'ы от напарника;
     * Не засоряешь рабочий контекст терминала `Claude Max`!

### Б. Команды-спасатели в Claude Code CLI
* `/model sonnet` / `/model opus` / `/model opusplan` — переключение моделей.
* `/effort medium` / `/effort high` / `/effort xhigh` — переключение глубины мышления.
* `/clear` — **обязательно нажимай после КАЖДОЙ завершённой задачи** (закончил гарпун → `/clear` → делаешь сонар), чтобы не тащить старый контекст и не сжигать квоту зря!
* `/usage` — посмотреть текущий расход лимитов `Max`.

---

## 2. Готовые внешние MCP-серверы и библиотеки Скиллов (найдено под Unity 6 + Blender + Арт)

### 1. Библиотека из 79 игровых скиллов под Unity 6.3 LTS (СТАВИТЬ ОБЯЗАТЕЛЬНО!)
Напарник (или ты) ставит их одной командой в корень репо (либо как плагин прямо в Claude Code):
```bash
# Вариант 1: универсально для обоих (и для Claude Code, и для Antigravity/Codex друга):
npx skills add gamedev-skills/awesome-gamedev-agent-skills

# Вариант 2: через плагин Claude Code (роутер + только Unity, чтобы не тратить контекст):
claude plugin marketplace add gamedev-skills/awesome-gamedev-agent-skills
claude plugin install router@awesome-gamedev-agent-skills unity@awesome-gamedev-agent-skills
```
* **Какие готовые скиллы оттуда работают на ТЕБЯ автоматически (встроенный `router` сам их подгружает по сути запроса!):**
  * `unity-input-system` — `.inputactions`, `PlayerInput`, переназначение клавиш в настройках.
  * `unity-physics` — Rigidbody/коллайдеры в воде, слои, Raycast для гарпуна и шкафов.
  * `unity-animation` — Animator, Blend Trees, IK рук на оружии/сонаре.
  * `shader-programming` — эффекты (dissolve, fresnel rim, постобработка, аналоги GLSL/HLSL).
  * `audio-design` — шины, слайдеры громкости в децибелах, ducking, вариативность SFX, маппинги на Unity & FMOD!
  * `camera-systems` — настройка камеры от 1-го лица на базе Cinemachine 3.
  * `game-feel` — «сочность»: отдача гарпуна, тряска камеры от Левиафана, твины.
  * `game-ui-ux` — якоря, скейлинг экранов, навигация геймпадом, event-driven HUD.
  * `create-game-assets` — пайплайн создания единого стиля иконок/текстур и QA ассетов.
  * `level-design` — метрики игрока, ритм, блокинги комнат, проверка от софтлоков.
  * `game-docs` — поддержание GDD в актуальном состоянии.

### 2. Какие MCP-серверы подключить Тебе (это даёт `Claude Max` руки внутри Blender и Unity!)
1. **`MCP for Blender` (`ahujasid/mcp-for-blender`, MIT — раньше назывался `blender-mcp`):**
   * Установка: `uvx mcp-for-blender setup` + аддон в Blender 4.x.
   * Умеет прямо из Claude Code создавать/править 3D-модели в Blender через Python (`bpy`), настраивать материалы, рендерить и **подтягивать бесплатные CC0-модели с Poly Haven и Sketchfab** (трубы, вентили, лампы, ржавый металл)!
2. **`MCP for Unity` (`CoplayDev/unity-mcp`)** *(или официальный **Unity CLI MCP** `unity mcp configure claude`)*:
   * Даёт Claude доступ к логам консоли Unity, иерархии твоей сцены `Sandbox_Dev2.unity`, материалам и проверке Play Mode!
3. **`Aseprite MCP` (`diivi/aseprite-mcp`, MIT)** *(опционально)*:
   * Если будешь рисовать иконки для тетрис-рюкзака и трещины визора в Aseprite — агент может сам нарезать и экспортировать спрайты.
4. **Asset MCP для генерации текстур/иконок/3D-болванок (если захотите ускорить арт):**
   * **Sprixen MCP** (`claude mcp add --transport http sprixen https://api.sprixen.com/v1/mcp`) — держит единый стиль для иконок лута/UI-паков.
   * **Meshy MCP** (при наличии ключа) — быстрые черновые 3D-болванки монстров/пропсов, которые ты потом доводишь в Blender.
5. **Context7 MCP:** актуальная документация **Unity 6 URP Render Graph**, **Cinemachine 3** и **FMOD**.

---

## 3. Твой софт, плагины, папки и Контракт интерфейсов

### Софт и плагины Unity
* **Unity 6 LTS (URP)** (точная версия как у Dev 1), **Blender 4.x**, **FMOD Studio**, **Material Maker / ArmorPaint / Substance Painter**, **Figma**, **Aseprite / Krita**, **Reaper / Audacity**, **Git + Git LFS + Fork**.
* Плагины Unity: `ProBuilder`, `Cinemachine 3`, `Shader Graph`, `URP Decal Projector`, `DOTween` (бесплатный), `Steam Audio` (или окклюзия через FMOD).

### Твои папки (только твоя власть!)
```text
Assets/_Project/
├── Art/                  # Твои .fbx, материалы, декали ржавчины, текстуры, анимации
├── Audio/                # FMOD-проекты и банки, звуки дыхания, шагов, рации, Левиафана
├── Shaders/              # Визор шлема, CRT-сонар, вода/туман, биолюминесценция
├── Prefabs/Player/       # PlayerRig.prefab (камера, руки, шлем, инструменты)
├── Prefabs/RoomArt/      # Визуальная начинка комнат (вложенные префабы!)
├── Scenes/Sandbox_Dev2.unity   # ТОЛЬКО ТВОЯ тестовая сцена для света, игрока и комнат!
└── Scripts/
    ├── Player/           # Движение в воде, камера, магнитные ботинки, LockerHidable
    ├── Tools/            # Фонарик, Гарпун, Резак, Наручный сонар, Флаер, Заплатка
    ├── Visuals/          # SuitVisorController, трещины, капли, мигание ламп, Левиафан-скрипт
    ├── Audio/            # FMOD-интеграция, дыхание, сердцебиение, AudioAmbienceDirector
    └── UI/               # Визор HUD, UI рюкзака (Drag&Drop), Терминал подлодки UI, Меню
```

### Общий Контракт интерфейсов (`Assets/_Project/Scripts/Core/` — зеркально у Dev 1!)
* `IInteractable`, `IHidable`, `IDamageable`, `ISonarProvider`, `IPlayerLightState`, `IDoor`.
* `NoiseBus.Emit(pos, radius, NoiseType)` — кричат твои ноги, гарпун, резак, сонар.
* `PlayerVitalsEvents` — слушаешь события от систем напарника: `OnOxygenChanged`, `OnSuitLeakChanged`, `OnVisorDamageChanged`, `OnBreathHoldState`, `OnPlayerDied`.

---

## 4. Твои кастомные Скиллы (в дополнение к `awesome-gamedev-agent-skills`)

Положи в `.claude/skills/<имя>/SKILL.md` (вызов в Claude Code: `/имя-скилла`):

### Скилл `hadal-core-guard` (общий с напарником)
```markdown
---
name: hadal-core-guard
description: Обязательная проверка границ владения папками, контрактов Core/ и правил Unity 6 перед любой правкой C# в проекте HADAL SALVAGE.
---
1. Прочитай `AGENTS.md` и проверь интерфейсы в `Assets/_Project/Scripts/Core/`.
2. Строго соблюдай владение папками:
   - Dev 1 (Напарник): `Inventory/`, `Generation/`, `Enemies/`, `Economy/`, `SaveSystem/`, `Localization/`, `Steam/`, `EditorTools/`, `Tests/`, `Data/`, `Prefabs/Rooms/`, `Prefabs/Enemies/`
   - Dev 2 (Ты): `Player/`, `Tools/`, `Visuals/`, `Audio/`, `UI/`, `Art/`, `Shaders/`, `Prefabs/Player/`, `Prefabs/RoomArt/`
3. НИКОГДА не правь текстом `.unity`, `.prefab`, `.mat`, `.asset` (только C# или через Unity MCP).
4. Один `MonoBehaviour` <= 250 строк; используй современный Unity 6 API (`FindFirstObjectByType`, New Input System).
```

### Скилл `hadal-shader-vfx` (твой стандарт визуала)
```markdown
---
name: hadal-shader-vfx
description: Создание URP-шейдеров и Shader Graph эффектов (визор шлема, сонар, вода, туман) в Unity 6 URP Render Graph под 60+ FPS.
---
1. Целевой бюджет: стабильные 60+ FPS на GTX 1060 / Steam Deck (минимум прозрачного overdraw).
2. Палитра: глубокий тёмный teal, аварийный оранжево-красный, зелёный CRT-сонар, потёртая латунь.
3. При генерации Shader Graph давай точную схему нод + C#-контроллер с `Shader.PropertyToID`.
4. Весь HLSL / `ScriptableRendererFeature` должен быть строго совместим с Unity 6 URP Render Graph API.
```

### Скилл `hadal-blender-metrics` (твой чеклист модулей)
```markdown
---
name: hadal-blender-metrics
description: Генерация и проверка 3D-модулей комнат и пропсов в Blender через MCP/bpy для идеальной стыковки с генератором Dev 1.
---
1. Строгие метрики: ширина коридора 3.0 м (внутри) / 3.4 м (снаружи), высота 3.2 м, длина сегментов кратна 4.0 м, дверной проём 1.4 м × 2.2 м.
2. `Unit Scale = 1.0` (метры), обязательно `Apply Scale & Rotation` (`Ctrl+A`).
3. Origin (Pivot) комнаты стоит строго на полу `Y=0` в центре входного проёма, чтобы `DoorSocket` напарника стыковался без смещений.
4. При экспорте FBX используй Unity-ориентацию (`-Z Forward`, `Y Up`, `Apply Transform`).
```

---

## 5. ПОЛНЫЙ НАБОР ПРОМПТОВ НА ВСЕ ТВОИ ЗАДАЧИ (Неделя 0 → Релиз)

Просто копируй блок, переключай в Claude Code нужную `/model` и `/effort` (или используй `ultrathink`), а после завершения задачи пиши `/clear`!

---

### ЗАДАЧА 0 (Неделя 0): Проверка окружения, MCP и настройка Эталонной сцены света
* **Харнесс:** Claude Code (`Max`) | **Модель:** `sonnet` | **Effort:** `medium`
```text
Прочитай `AGENTS.md` и все интерфейсы в `Assets/_Project/Scripts/Core/` (которые подготовил напарник).
Проверь через Unity MCP (или опиши пошагово для редактора), что в проекте включён Unity 6 URP, настроены `Cinemachine 3`, `Shader Graph`, `DOTween`, и составь точный чеклист настроек URP Asset и Global Volume (Volumetric Fog тёмно-бирюзового цвета, Bloom для маячков и медуз, Vignette, Color Adjustments), чтобы сразу собрать эталонную сцену `Sandbox_Dev2.unity` по нашему концепт-арту.
```

---

### ЗАДАЧА 1 (Неделя 1): Подводный контроллер водолаза и Камера от 1-го лица
* **Харнесс:** Claude Code (`Max`) | **Модель:** `opusplan` *(план на Opus → код на Sonnet)* | **Effort:** `high`
```text
Используй `/hadal-core-guard`, `camera-systems` и `physics-tuning`.
Спроектируй в `Assets/_Project/Scripts/Player/` контроллер водолаза под Unity 6 + New Input System:
1. `UnderwaterPlayerController.cs`: два режима — тихий тяжёлый шаг в магнитных ботинках (прижат к полу, тихо) и быстрое плавание (плавная инерция воды, сопротивление damping). Скорость снижается в зависимости от веса рюкзака (подписывается на модификатор скорости).
2. `PlayerCameraRig.cs` (на базе Cinemachine 3): плавный наклон при стрейфе, лёгкое покачивание при дыхании, без укачивания.
3. Задержка дыхания (Shift/Ctrl): вызывает событие/метод для `PlayerVitals` напарника, слегка сужает FOV и приглушает движение.
4. Периодически вызывает `NoiseBus.Emit(transform.position, radius, NoiseType.Footstep)` при беге/рывке.
5. `PlayerInteractionRaycaster.cs`: луч из центра экрана подсвечивает `PromptText` у `IInteractable` / `IHidable` и вызывает `Interact` по E.
```

---

### ЗАДАЧА 2 (Неделя 2): Фонарик, Гарпун и Шкафчик-укрытие
* **Харнесс:** Claude Code (`Max`) | **Модель:** `sonnet` | **Effort:** `medium`
```text
Используй `/hadal-core-guard` и `game-feel`.
Напиши строго в своих папках (`Scripts/Tools/` и `Scripts/Player/`):
1. `FlashlightTool.cs` (реализует `IPlayerLightState` из `Core/`): вкл/выкл по T/F, плавный расход батареи, нервное мигание света при заряде < 15%, принудительное выключение при входе в шкаф. Публичный `bool IsLightOn`.
2. `HarpoonTool.cs`: однозарядный гарпун — выстрел ЛКМ (Raycast + визуальный пролёт гарпуна), наносит `IDamageable.TakeDamage` (станит врага), отдача камеры, шум `NoiseBus.Emit(..., 18f, NoiseType.HarpoonShot)`, ручная перезарядка на R за 4 сек с прогрессом для UI.
3. `LockerHidable.cs`: реализует `IHidable` и `IInteractable`. По нажатию E камера плавно заезжает внутрь шкафа (`HideCameraPoint`), створка закрывается (видно узкую щель через жалюзи), по повторному E игрок выходит.
```

---

### ЗАДАЧА 3 (Неделя 3): Наручный Сонар, Плазменный резак и Флаер
* **Харнесс:** Claude Code (`Max`) | **Модель:** `opus` *(для шейдера сонара)* → `sonnet` *(для C#)* | **Effort:** `high`
```text
Используй `/hadal-core-guard` и `/hadal-shader-vfx`.
1. `Scripts/Tools/WristSonarTool.cs`: по клавише Q левая рука с экраном плавно поднимается к глазам (`DOTween`). По ЛКМ запускает дальний пинг: запрашивает цели у `ISonarProvider` напарника, передаёт точки в материал экрана и кричит `NoiseBus.Emit(..., 22f, NoiseType.SonarPing)`. Есть тихий пассивный режим (радиус 6м без шума).
2. Дай точную схему URP Unlit Shader Graph для зелёного CRT-экрана сонара: сетка, бегущий радиальный луч, до 8 затухающих точек целей (отслеживаются через Vector4 массив или текстуру).
3. `Scripts/Tools/PlasmaCutterTool.cs`: зажим ЛКМ режет заваренные `IDoor` напарника (вызывает `CutProgress`), включает частицы подводных искр/пузырей и каждые 0.5 сек шлёт `NoiseBus.Emit(..., 25f, NoiseType.Cutter)`.
4. `Scripts/Tools/FlareTool.cs`: бросок светящейся шашки на G (`Rigidbody` с физикой падения в воде, красный `PointLight`, горит 25 сек).
```

---

### ЗАДАЧА 4 (Неделя 4): UI Тетрис-рюкзака и Ремкомплект скафандра
* **Харнесс:** Claude Code (`Max`) | **Модель:** `sonnet` | **Effort:** `medium` *(на сложные баги координат — `high`)*
```text
Используй `/hadal-core-guard` и `game-ui-ux`.
Прочитай (ТОЛЬКО чтение!) файлы напарника в `Assets/_Project/Scripts/Inventory/` и `LootItemData`.
Напиши в `Assets/_Project/Scripts/UI/` и `Scripts/Tools/`:
1. `InventoryGridUI.cs` и `InventoryItemView.cs`: отрисовка сетки W×H, Drag & Drop иконок, поворот предмета на 90° клавишей R во время перетаскивания, подсветка слотов зелёным (влезает) / красным (занято), окно открытого лут-контейнера рядом и выделенная рамка защищённого подсумка 2×1.
2. Отображение суммарного веса, стоимости и подсказок для геймпада/мыши.
3. `SuitPatchTool.cs`: удержание ЛКМ 3 секунды для наложения герметичной заплатки (снимает течь и трещины визора через метод у `PlayerVitals`).
```

---

### ЗАДАЧА 5 (Неделя 5): Генерация модульных 3D-комнат Сектора 2 через `MCP for Blender`!
* **Харнесс:** Claude Code (`Max`) + **MCP for Blender** | **Модель:** `sonnet` | **Effort:** `medium` *(сложный зал — `high`)*
```text
Используй `/hadal-blender-metrics`.
Подключись к открытому Blender через MCP (или сгенерируй чистый `bpy`-скрипт):
Собери модульные заготовки Сектора 2 в едином ретро-индустриальном стиле *Aquatis* (коридор 3.0×3.2×4.0м, проём 1.4×2.2м, Origin на Y=0 у входного порога):
1. `Corridor_Straight_4m`: скошенные силовые рёбра по бокам, массивные трубы под потолком, решётчатый пол с поддоном.
2. `Corridor_Window_4m`: слева огромная массивная рама разбитого обзорного иллюминатора с острыми кусками стекла.
3. `Corridor_Corner_L` и `Corridor_T_Junction`.
4. `Room_PowerBay_8x8`: большой затопленный энергоблок с турбиной и оборванными кабелями.
5. Пропсы: `Prop_Locker` (с отдельной створкой под `IHidable`), `Prop_Crate_Aquatis` (ящик с досками), `Prop_EmergencyLight`.
Назначь чистые слоты материалов (`M_RustySteel`, `M_GrateFloor`, `M_CrackedGlass`, `M_Brass`) и проверь `Apply Scale`.
```

---

### ЗАДАЧА 6 (Неделя 6): Финальный шейдер визора шлема (Главный визуальный вау-эффект!)
* **Харнесс:** Claude Code (`Max`) | **Модель:** `opus` | **Effort:** **`xhigh`** *(или впиши `ultrathink`!)*
```text
ultrathink
Используй `/hadal-shader-vfx` и `/hadal-core-guard`.
Спроектируй финальный шейдер визора водолазного шлема для Unity 6 URP Render Graph:
1. Эффект накладывается на стекло 3D-маски шлема (или как лёгкий URP Fullscreen/RenderFeature внутри рамки шлема).
2. Управляется из `Scripts/Visuals/SuitVisorController.cs` (подписка на `PlayerVitalsEvents` напарника):
   - `_WaterDrops`: стекающие по стеклу капли воды с лёгким преломлением (через карту нормалей капель + `_CameraOpaqueTexture`, без тяжёлого двойного рендера всей сцены!).
   - `_FogIntensity`: запотевание от краёв к центру при `O2 < 25%` или панике от задержки дыхания.
   - `_CrackMask`: нарастающие трещины стекла (0..3 удара) с лёгким хроматическим сдвигом вдоль трещин.
   - Диегетический TMP-текст в правом нижнем углу: `O2: 78% | DEPTH: 412m` (меняет цвет на мигающий оранжевый/красный при критическом уровне).
Дай точный HLSL `Custom Function` код для Shader Graph (совместимый с Unity 6 URP) и полный C#-контроллер `SuitVisorController.cs`.
```

---

### ЗАДАЧА 7 (Неделя 7): Подводный звук FMOD + Окклюзия через двери
* **Харнесс:** Claude Code (`Max`) | **Модель:** `sonnet` | **Effort:** `high`
```text
Используй `/hadal-core-guard` и `audio-design`.
Построй аудио-слой в `Assets/_Project/Scripts/Audio/` (через чистый интерфейс `IAudioService` с реализацией под FMOD Studio):
1. `PlayerAudioController.cs`: подписывается на `PlayerVitalsEvents`. Управляет FMOD-параметрами `OxygenRatio` (0..1, дыхание в регуляторе становится глубже и чаще) и `HoldBreath` (0..1, внешний эмбиент уходит под Low-Pass фильтр, нарастает громкий стук сердца).
2. `EnemyAudioOcclusion.cs`: пускает `Raycast` от монстра (особенно Сталкера с радиопомехами) к игроку — если на пути закрытая `IDoor` или стена, плавно зажимает FMOD-параметр `Occlusion` (0..1), чтобы через металл звук шёл глухо, а при открытии двери бил в уши!
3. `AudioAmbienceDirector.cs`: каждые 15–45 сек играет случайный 3D-звук треска корпуса, пузырей или далёкого гула в бездне.
```

---

### ЗАДАЧА 8 (Неделя 8): Подлодка-хаб, Главное меню и Настройки
* **Харнесс:** Claude Code (`Max`) | **Модель:** `sonnet` | **Effort:** `medium`
```text
Используй `/hadal-core-guard`, `game-ui-ux` и `unity-input-system`.
Создай в `Scripts/UI/`:
1. `SubmarineTerminalUI.cs`: интерфейс настенного ЭЛТ-монитора в подлодке — вкладки «Контракты», «Магазин и Страховка», «Апгрейды», «Выбор сектора и Спуск» (все данные забирает из `SubmarineEconomyService` напарника).
2. `SettingsMenuUI.cs` и `PauseMenuUI.cs`: чувствительность мыши, FOV (65–100), инверсия Y, слайдеры громкости (Master/SFX/Ambience в дБ через `audio-design`), качество тумана/теней и переназначение клавиш через New Input System Rebinding с сохранением в `PlayerPrefs`.
```

---

### ЗАДАЧА 9 (Месяц 3): SFX-библия и Сценарий трейлера (в браузере `Claude Pro`)
* **Харнесс:** `Claude Pro` в браузере (Claude Project с концепт-артом!) | **Модель:** `Claude Sonnet 5.5` | **Thinking:** `Medium`
```text
Вот наш концепт-арт от 1-го лица и описание 20-минутной демки.
1. Составь детальный SFX-лист на 30 звуков для FMOD (название события, характер звука, как обработать в Reaper: Low-pass, реверберация, искажение рации).
2. Напиши посекундный сценарий 45-секундного трейлера Steam (секунды 0–3 сразу цепляют: пинг сонара, красная мигалка, глаза Левиафана в окне, бег в шкаф и задержка дыхания под шаги Сталкера).
3. Подготовь 6 сценариев коротких клипов (15–25 сек) для TikTok/YouTube Shorts.
```

---

### ЗАДАЧА 10 (Месяцы 4–7): Секторы 1/3/4, Левиафан за стеклом и Финал
* **Харнесс:** Claude Code (`Max`) | **Модель:** `sonnet` *(для триггеров Левиафана — `opus`, `high`)*
```text
Используй `/hadal-core-guard` и `game-feel`.
Напиши в `Scripts/Visuals/` скрипт окружения для Секторов 3–4 `LeviathanPassbyDirector.cs`:
1. Когда игрок проходит мимо больших окон в бездну (или во время финального побега), срабатывает скриптовый проплыв гигантской 3D-модели Левиафана в глубине за стеклом (на расстоянии 25–40м).
2. При проплыве включается тряска камеры (Cinemachine Impulse), все лампы в комнате судорожно мигают на 4 секунды, проигрывается низкий саб-бас гул, а от труб сыпятся частицы ржавчины и искр.
3. Также добавь `EmergencySirenVisuals.cs` для 4-го сектора — вращающиеся красные маячки и пар из повреждённых труб при запуске финального таймера от `ReactorFinaleController` напарника.
```

---

### ЗАДАЧА 11 (Месяц 8): Графическая оптимизация под Steam Deck / 60+ FPS
* **Харнесс:** Claude Code (`Max`) | **Модель:** `opus` | **Effort:** `high`
```text
Используй `performance-optimization` и `/hadal-shader-vfx`.
Проведи аудит всех скриптов в `Scripts/Visuals/`, `Scripts/Tools/`, `Scripts/UI/` и наших шейдеров:
1. Проверь количество `Shadow Casting` источников света в модульных комнатах (чтобы в кадре не было 10 тяжёлых ламп с тенями — замени декоративные огни на `No Shadows` + эмиссию).
2. Настрой `Occlusion Culling` и автоматические группы `LOD0/LOD1` для модулей комнат и пропсов.
3. Убери лишние вызовы `FindFirstObjectByType`, `Shader.Property` по строкам и перерисовки Canvas в `Update`.
```
