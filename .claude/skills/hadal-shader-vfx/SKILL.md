---
name: hadal-shader-vfx
description: Создание URP-шейдеров и Shader Graph эффектов (визор шлема, сонар, вода, туман) в Unity 6 URP Render Graph под 60+ FPS.
---
1. Целевой бюджет: стабильные 60+ FPS на GTX 1060 / Steam Deck (минимум прозрачного overdraw).
2. Палитра: глубокий тёмный teal, аварийный оранжево-красный, зелёный CRT-сонар, потёртая латунь.
3. При генерации Shader Graph давай точную схему нод + C#-контроллер с `Shader.PropertyToID`.
4. Весь HLSL / `ScriptableRendererFeature` должен быть строго совместим с Unity 6 URP Render Graph API.
