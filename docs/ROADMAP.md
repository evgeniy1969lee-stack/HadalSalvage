# Дорожная карта Dev 2

| № | Срок | Задача | Модель | Effort | Харнесс | Статус |
|---|------|--------|--------|--------|---------|--------|
| 0 | Нед. 0 | Чеклист URP и Global Volume, эталонная сцена света | sonnet | medium | Claude Code (Max) | сделана |
| 1 | Нед. 1 | Контроллер водолаза, камера, задержка дыхания, raycast взаимодействия | opusplan | high | Claude Code (Max) | сделана |
| 2 | Нед. 2 | Фонарик, гарпун, шкафчик-укрытие | sonnet | medium | Claude Code (Max) | сделана |
| 3 | Нед. 3 | Наручный сонар, плазменный резак, флаер | opus → sonnet | high | Claude Code (Max) | сделана |
| 4 | Нед. 4 | UI тетрис-рюкзака, заплатка скафандра | sonnet | medium | Claude Code (Max) | сделана (проверена в Play Mode) |
| 5 | Нед. 5 | Модули Сектора 2 в Blender | sonnet | medium | Claude Code (Max) + MCP for Blender | сделана (FBX, материалы, префабы RoomArt, шкаф с LockerHidable, витрина в песочнице) |
| 6 | Нед. 6 | Шейдер визора шлема | opus | xhigh + ultrathink | Claude Code (Max) | сделана (проверена в Play Mode; Shader Graph-версия: схема в docs/VISOR_SHADERGRAPH.md, граф руками не собран; FPS на GTX 1060/Steam Deck не мерили) |
| 7 | Нед. 7 | FMOD: дыхание, окклюзия, эмбиент | sonnet | high | Claude Code (Max) | сделана (FMOD подключён, 34 события; звуки — заглушки) |
| 8 | Нед. 8 | Подлодка-хаб, меню, настройки | sonnet | medium | Claude Code (Max) | не начата |
| 9 | Мес. 3 | SFX-библия и сценарий трейлера | Sonnet 5.5 | Medium | Claude Pro (браузер, Project) | не начата |
| 10 | Мес. 4–7 | Секторы 1/3/4, Левиафан за стеклом, финал | sonnet (Левиафан: opus) | high (Левиафан) | Claude Code (Max) | не начата |
| 11 | Мес. 8 | Оптимизация под Steam Deck, 60+ FPS | opus | high | Claude Code (Max) | не начата |

Таблица с выпадающим статусом: https://claude.ai/artifact/Af2v8DXiD7hBLzpyuYyVJ1

## Расхождения в плейбуке (проверить после установки скиллов)
1. Задача 1 вызывает `physics-tuning`, в списке скиллов есть `unity-physics`.
2. Задача 11 вызывает `performance-optimization`, которого нет в перечисленных скиллах.
3. Шкала сроков: задачи 0–8 по неделям, дальше по месяцам.
