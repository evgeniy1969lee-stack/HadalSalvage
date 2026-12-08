# FMOD: проект Studio и подключение к Unity (Задача 7)

Код: `Assets/_Project/Scripts/Audio/`. Проект Studio: `FMODProject/HadalSalvage/HadalSalvage.fspro` (FMOD Studio 2.03.15, FMOD for Unity 2.03.15 в `Assets/Plugins/FMOD`).
Редакторский `FmodDefineSync` включает символ `HADAL_FMOD`, когда в проекте есть FMOD for Unity; без него работает тихая `NullAudioService`.

## Новая машина / после git clone
Плагин FMOD for Unity в git **не лежит**: репозиторий публичный, а лицензия FMOD запрещает публичную раздачу его библиотек (`/Assets/Plugins/` в `.gitignore`). Без плагина проект компилируется и работает на тихой `NullAudioService`.
1. Скачать с fmod.com (бесплатный аккаунт, Download): **FMOD Studio 2.03.15** (Windows 64-бит) и **FMOD for Unity 2.03.15** (`.unitypackage`). Версии должны совпадать.
2. В Unity: `Assets → Import Package → Custom Package…` → `fmodstudio20315.unitypackage` → Import.
3. После компиляции `FmodDefineSync` сам включит `HADAL_FMOD`, а `FmodProjectSetup` пропишет в FMOD Settings пути к `FMODProject/HadalSalvage` (вручную: `Tools/Hadal/Setup FMOD Paths`).
4. Банки (`Build/` в git не лежит): `fmodstudiocl.exe -build FMODProject\HadalSalvage\HadalSalvage.fspro`, затем в Unity `FMOD → Refresh Banks`.
Символ `HADAL_FMOD` не коммитим (его ставит `FmodDefineSync`), иначе проект без плагина не скомпилируется.

## Как это устроено
- **Содержимое проекта Studio собирает скрипт** `FMODProject/Scripts/BuildHadalProject.js` (шины, глобальные параметры, 7 событий, автоматизация). Он идемпотентный. Запуск при закрытом Studio:
  `fmodstudiocl.exe -script FMODProject\Scripts\BuildHadalProject.js FMODProject\HadalSalvage\HadalSalvage.fspro`
  Проверка: `-script FMODProject\Scripts\VerifyProject.js`. Банки: `fmodstudiocl.exe -build FMODProject\HadalSalvage\HadalSalvage.fspro` (→ `Build/Desktop`, не в git).
- **Звуки пока заглушки** — синтетика из `FMODProject/PlaceholderAudio/` (`Scripts/GenerateSounds.ps1`). Настоящие записи подменяются в Studio: события уже настроены.
- **Unity**: `FMOD → Edit Settings`: Source Type = Studio Project, путь `FMODProject/HadalSalvage/HadalSalvage.fspro` (относительно корня проекта), Build Path = `FMODProject/HadalSalvage/Build`. После пересборки банков — `FMOD → Refresh Banks`.
- **Сцены**: `Tools/Hadal/Add Audio To Scene` ставит `PlayerAudioController` в префаб `PlayerRig` и `Audio_Ambience` в открытую сцену (то же делают CreatePlayerRig и Sector2TestMapBuilder). `EnemyAudioOcclusion` вешается на корень монстра; если звуком рулит AI Dev 1 — выключи `autoStart` и вызывай `StartLoop()` / `StopLoop()`.

## Параметры
| Имя | Тип | Значение |
|---|---|---|
| `OxygenRatio` | глобальный 0..1 | 1 — баллон полон, 0 — пуст. Ниже — выше pitch (чаще дыхание) и громче |
| `HoldBreath` | глобальный 0..1 | растёт ~2.5 с после начала задержки, спадает ~1.2 с. Глушит регулятор, поднимает сердце, Low-Pass на шину `Ambience` (22 кГц → 700 Гц) |
| `Occlusion` | локальный у `Radio` 0..1 | 0 — чисто (+3 дБ), 1 — глухо (−14 дБ, Low-Pass до 700 Гц) |

Плавность считает код (`ignoreSeekSpeed = true`), Seek Speed в Studio не нужен.

## События (34, пути в `AudioIds.cs`, таблица — в `BuildHadalProject.js`)
| Группа | События | Кто играет |
|---|---|---|
| Игрок | `Player/Breath`, `Heartbeat`, `SuitLeak` (Leak), `Footstep` (4 вариации, Intensity), `SwimMove` (Speed), `SwimDash`, `BootsOn/Off`, `VisorCrack` | `PlayerAudioController`, `PlayerMovementAudio`, `InteractionAudio` |
| Инструменты | `Tools/Harpoon/Fire`, `Reload`, `Impact` (3D), `Cutter/Loop`, `Flashlight/Click`, `Sonar/Ping`, `Switch`, `Patch/Spray`, `Patch/Done`, `Flare/Throw`, `Flare/Burn` (3D) | `ToolAudio` (слушает события инструментов); `Flare/Burn` — `AudioLoopEmitter` на префабе шашки |
| Взаимодействие | `Interact/LockerEnter/Exit`, `UI/InventoryOpen/Close` | `InteractionAudio` |
| Эмбиент | `Ambience/AbyssBed`, `StationHum` (фоны), `HullCreak`, `Bubbles`, `DistantRumble`, `MetalKnock`, `Drips`, `LeviathanCall` (3D one-shot), `LampBuzz` (3D петля) | `AudioAmbienceDirector` (8–25 с), `LampBuzz` — `AudioLoopEmitter` на лампах с `EmergencyLampFlicker` |
| Враги | `Enemies/Stalker/Radio` (Occlusion) | `EnemyAudioOcclusion` |

**Петли**: у каждого зацикленного события скрипт ставит loop region на всю длину звука. Без него событие замолкает, когда курсор таймлайна уходит за конец звука (так и было в первой версии — «звук пропадает через 5 секунд»).

**После пересборки скриптом** события получают новые GUID, и Unity при обновлении банков спрашивает «Events Renamed… Update Event References?». Отвечай **No**: в коде события заданы строками-путями, ссылок EventReference нет.

## Шины (audio-design)
`Music → MusicDuck → Master`, `SFX`, `Ambience`, `UI`, `Voice`. Слайдеры громкости: `дБ = 20·log10(слайдер²)`, 0 = тишина. Цель громкости ≈ −24 LUFS, пик ≤ −1 dBTP — замерить на живой записи сессии.

## Проверка в Play Mode (скриптом)
`RuntimeManager.StudioSystem.getParameterByName("HoldBreath", ...)`; для петли монстра — `EventDescription.getInstanceList` → `getParameterByName("Occlusion", ...)`.
