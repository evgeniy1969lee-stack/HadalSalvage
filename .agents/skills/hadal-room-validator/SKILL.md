---
name: hadal-room-validator
description: Автоматическая валидация префабов комнат станции в Unity Editor перед подключением к процедурному генератору.
---

# Hadal Room Validator

Каждый префаб комнаты в `Assets/_Project/Prefabs/Rooms/` и вложенный арт-префаб в `Assets/_Project/Prefabs/RoomArt/` обязан проходить следующие проверки перед подключением к процедурному генератору:

1. **Метаданные и сетка 4.0м:**
   - На корневом префабе комнаты присутствует компонент `RoomMetadata`.
   - Размеры `Bounds` по осям `X` и `Z` кратны шагу сетки `4.0f` м (допуск на погрешность float `<= 0.01f`).
2. **Дверные сокеты (`DoorSocket`):**
   - Минимум 1 `DoorSocket` на границе комнаты.
   - Локальная ось `+Z` (`socket.transform.forward`) каждого `DoorSocket` направлена строго наружу от центра комнаты (`Vector3.Dot(socket.transform.forward, (socket.transform.position - roomCenter)) > 0.5f`).
3. **Навигация (`NavMeshWalkable`):**
   - Коллайдеры пола назначены на слой (Layer) `NavMeshWalkable`, чтобы рантаймовый `NavMeshSurface.BuildNavMesh()` гарантированно запекал проходимую поверхность.
4. **Геймплейные точки:**
   - В комнате присутствует хотя бы 1 `LootSpawnPoint` или укрытие `IHidable` (исключение: явно помеченные соединительные коридоры/повороты или стартовый шлюз/капсула эвакуации).
5. **Целостность префаба:**
   - Отсутствуют `Missing Scripts` на корне и всех дочерних объектах.
   - Нет `null`-ссылок в обязательных полях `RoomMetadata`.

## Реализация в редакторе
- Реализуй валидатор в `Assets/_Project/Scripts/EditorTools/RoomValidatorWindow.cs` под пунктом меню **`Hadal/Validate All Rooms`**.
- Никогда не исправляй префабы текстовым редактированием `.prefab` — используй `PrefabUtility.LoadPrefabContents` / `SaveAsPrefabAsset` или Unity MCP.
