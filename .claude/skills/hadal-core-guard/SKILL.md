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
