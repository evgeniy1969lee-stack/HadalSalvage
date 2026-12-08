# ЗАДАЧА 1 (Неделя 1): Подводный контроллер водолаза и Камера от 1-го лица

Claude Code (`Max`) · **Модель:** `opusplan` *(план на Opus → код на Sonnet)* · **Effort:** `high`

**Перед запуском:** переключи `/model` и `/effort` как указано выше. **После завершения:** `/clear`.

## Промпт

```text
Используй `/hadal-core-guard`, `camera-systems` и `physics-tuning`.
Спроектируй в `Assets/_Project/Scripts/Player/` контроллер водолаза под Unity 6 + New Input System:
1. `UnderwaterPlayerController.cs`: два режима — тихий тяжёлый шаг в магнитных ботинках (прижат к полу, тихо) и быстрое плавание (плавная инерция воды, сопротивление damping). Скорость снижается в зависимости от веса рюкзака (подписывается на модификатор скорости).
2. `PlayerCameraRig.cs` (на базе Cinemachine 3): плавный наклон при стрейфе, лёгкое покачивание при дыхании, без укачивания.
3. Задержка дыхания (Shift/Ctrl): вызывает событие/метод для `PlayerVitals` напарника, слегка сужает FOV и приглушает движение.
4. Периодически вызывает `NoiseBus.Emit(transform.position, radius, NoiseType.Footstep)` при беге/рывке.
5. `PlayerInteractionRaycaster.cs`: луч из центра экрана подсвечивает `PromptText` у `IInteractable` / `IHidable` и вызывает `Interact` по E.
```
