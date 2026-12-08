# ЗАДАЧА 8 (Неделя 8): Подлодка-хаб, Главное меню и Настройки

Claude Code (`Max`) · **Модель:** `sonnet` · **Effort:** `medium`

**Перед запуском:** переключи `/model` и `/effort` как указано выше. **После завершения:** `/clear`.

## Промпт

```text
Используй `/hadal-core-guard`, `game-ui-ux` и `unity-input-system`.
Создай в `Scripts/UI/`:
1. `SubmarineTerminalUI.cs`: интерфейс настенного ЭЛТ-монитора в подлодке — вкладки «Контракты», «Магазин и Страховка», «Апгрейды», «Выбор сектора и Спуск» (все данные забирает из `SubmarineEconomyService` напарника).
2. `SettingsMenuUI.cs` и `PauseMenuUI.cs`: чувствительность мыши, FOV (65–100), инверсия Y, слайдеры громкости (Master/SFX/Ambience в дБ через `audio-design`), качество тумана/теней и переназначение клавиш через New Input System Rebinding с сохранением в `PlayerPrefs`.
```
