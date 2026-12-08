# ЗАДАЧА 2 (Неделя 2): Фонарик, Гарпун и Шкафчик-укрытие

Claude Code (`Max`) · **Модель:** `sonnet` · **Effort:** `medium`

**Перед запуском:** переключи `/model` и `/effort` как указано выше. **После завершения:** `/clear`.

## Промпт

```text
Используй `/hadal-core-guard` и `game-feel`.
Напиши строго в своих папках (`Scripts/Tools/` и `Scripts/Player/`):
1. `FlashlightTool.cs` (реализует `IPlayerLightState` из `Core/`): вкл/выкл по T/F, плавный расход батареи, нервное мигание света при заряде < 15%, принудительное выключение при входе в шкаф. Публичный `bool IsLightOn`.
2. `HarpoonTool.cs`: однозарядный гарпун — выстрел ЛКМ (Raycast + визуальный пролёт гарпуна), наносит `IDamageable.TakeDamage` (станит врага), отдача камеры, шум `NoiseBus.Emit(..., 18f, NoiseType.HarpoonShot)`, ручная перезарядка на R за 4 сек с прогрессом для UI.
3. `LockerHidable.cs`: реализует `IHidable` и `IInteractable`. По нажатию E камера плавно заезжает внутрь шкафа (`HideCameraPoint`), створка закрывается (видно узкую щель через жалюзи), по повторному E игрок выходит.
```
