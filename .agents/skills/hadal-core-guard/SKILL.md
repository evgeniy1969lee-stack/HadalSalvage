---
name: hadal-core-guard
description: Обязательная проверка границ владения папками, контрактов Core/ и правил Unity 6 перед любой правкой C# в проекте HADAL SALVAGE.
---

# Hadal Core Guard

Выполняй этот чеклист **перед каждой правкой** C#-скриптов или ассетов в репозитории `HADAL SALVAGE`:

1. **Прочитай `AGENTS.md` и проверь контракты в `Assets/_Project/Scripts/Core/`** (`IInteractable`, `IHidable`, `IDamageable`, `ISonarProvider`, `IPlayerLightState`, `IDoor`, `NoiseBus`, `PlayerVitalsEvents` и `ScriptableObject`-схемы в `Core/Data/`).
2. **Строго соблюдай границы владения папками:**
   - **Dev 1 (Systems / AI / Economy, ветка `dev1/systems`):**
     - `Assets/_Project/Data/`
     - `Assets/_Project/Prefabs/Enemies/`
     - `Assets/_Project/Prefabs/Rooms/`
     - `Assets/_Project/Scenes/Sandbox_Dev1.unity`
     - `Assets/_Project/Tests/EditMode/`
     - `Assets/_Project/Scripts/{Inventory,Generation,Enemies,Economy,SaveSystem,Localization,Steam,EditorTools}/`
   - **Dev 2 (World / Atmosphere / Tools / Shaders / Sound, ветка `dev2/world`):**
     - `Assets/_Project/Art/`, `Assets/_Project/Shaders/`
     - `Assets/_Project/Prefabs/Player/`, `Assets/_Project/Prefabs/RoomArt/`
     - `Assets/_Project/Scenes/Sandbox_Dev2.unity`
     - `Assets/_Project/Scripts/{Player,Tools,Visuals,Audio,UI}/`
   - **Общий слой `Assets/_Project/Scripts/Core/`:** изменять только согласованно, сохраняя обратную совместимость контрактов.
3. **НИКОГДА не правь текстом `.unity`, `.prefab`, `.mat`, `.asset`, `.controller`, `.anim`, `.meta`** — для работы со сценами, префабами и ассетами используй C# Editor-скрипты в `Assets/_Project/Scripts/EditorTools/` или Unity MCP.
4. **Архитектура Unity 6:**
   - Один `MonoBehaviour` <= 250 строк; чистую доменную логику выноси в обычные C#-классы без `MonoBehaviour`, чтобы их можно было покрыть `EditMode`-тестами NUnit.
   - Без скрытых аллокаций в `Update` / `FixedUpdate` (никакого LINQ, `GetComponent`, `Physics.OverlapSphere` вместо `OverlapSphereNonAlloc`, конкатенаций строк).
   - Обязательная отписка от статических событий (`NoiseBus`, `PlayerVitalsEvents`) в `OnDisable` / `OnDestroy`.
