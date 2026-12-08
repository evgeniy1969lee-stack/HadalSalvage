# HADAL SALVAGE (рабочее название)

1st-person underwater survival-horror extraction. Unity 6 LTS (URP).
Этот репозиторий — рабочая папка **Dev 2** (технический художник и геймплей-дизайнер): 3D-модули, свет и туман, игрок, инструменты, шейдеры, звук (FMOD), UI, трейлер/Steam.

## Структура

```text
.claude/skills/          # hadal-core-guard, hadal-shader-vfx, hadal-blender-metrics
Assets/_Project/         # только папки Dev 2 (Art, Audio, Shaders, Prefabs/Player, Prefabs/RoomArt, Scenes, Scripts/{Player,Tools,Visuals,Audio,UI})
docs/PLAYBOOK_DEV2.md    # исходный плейбук (источник правды)
docs/ROADMAP.md         # дорожная карта задач 0–11
docs/prompts/            # готовые промпты TASK_00 … TASK_11
docs/CHAT_LOG.md         # итог чата, с которого начат проект
```

## Не создано намеренно (зона Dev 1 / ещё не передано)
- `AGENTS.md` и `Assets/_Project/Scripts/Core/` (интерфейсы `IInteractable`, `IHidable`, `IDamageable`, `ISonarProvider`, `IPlayerLightState`, `IDoor`, `NoiseBus`, `PlayerVitalsEvents`) — готовит напарник, у тебя зеркальная копия.
- Папки Dev 1: `Inventory/`, `Generation/`, `Enemies/`, `Economy/`, `SaveSystem/`, `Localization/`, `Steam/`, `EditorTools/`, `Tests/`, `Data/`, `Prefabs/Rooms/`, `Prefabs/Enemies/`.
- Сама сцена `Sandbox_Dev2.unity` создаётся в Unity (Задача 0), `.unity`/`.prefab`/`.mat`/`.asset` текстом не правим.

## Порядок работы
1. Поставить скиллы: `npx skills add gamedev-skills/awesome-gamedev-agent-skills` (см. плейбук, раздел 2).
2. Подключить MCP: MCP for Blender, MCP for Unity, Context7.
3. Идти по `docs/prompts/` по порядку; перед каждым промптом `/model` и `/effort`, после — `/clear`.
