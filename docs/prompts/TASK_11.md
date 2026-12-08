# ЗАДАЧА 11 (Месяц 8): Графическая оптимизация под Steam Deck / 60+ FPS

Claude Code (`Max`) · **Модель:** `opus` · **Effort:** `high`

**Перед запуском:** переключи `/model` и `/effort` как указано выше. **После завершения:** `/clear`.

## Промпт

```text
Используй `performance-optimization` и `/hadal-shader-vfx`.
Проведи аудит всех скриптов в `Scripts/Visuals/`, `Scripts/Tools/`, `Scripts/UI/` и наших шейдеров:
1. Проверь количество `Shadow Casting` источников света в модульных комнатах (чтобы в кадре не было 10 тяжёлых ламп с тенями — замени декоративные огни на `No Shadows` + эмиссию).
2. Настрой `Occlusion Culling` и автоматические группы `LOD0/LOD1` для модулей комнат и пропсов.
3. Убери лишние вызовы `FindFirstObjectByType`, `Shader.Property` по строкам и перерисовки Canvas в `Update`.
```
