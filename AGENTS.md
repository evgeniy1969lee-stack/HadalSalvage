# AGENTS.md — HADAL SALVAGE

Project: **HADAL SALVAGE** — 1st-Person Underwater Survival-Horror Extraction  
Engine: **Unity 6 LTS (URP)**  
Repo workflow: `main` (stable), `dev1/systems` (Dev 1), `dev2/world` (Dev 2).

---

## 1. Strict Folder Ownership

Never modify files outside your assigned ownership boundaries without explicit coordination via PR / Core contract review.

### Shared Contract Layer (Coordinate changes with both devs!)
- `Assets/_Project/Scripts/Core/` — interfaces, event buses, and shared `ScriptableObject` schemas.
  - Changes here affect both Dev 1 and Dev 2. Keep contracts minimal, stable, and backwards-compatible.

### Dev 1 — Core Systems, AI & Economy (`dev1/systems`)
- `Assets/_Project/Data/` — `ScriptableObjects` (LootItems, Enemies, Biomes, Upgrades, LoreNotes)
- `Assets/_Project/Prefabs/Enemies/` — AI brains, colliders, `NavMeshAgent` wrappers (art model nested inside from Dev 2)
- `Assets/_Project/Prefabs/Rooms/` — root room prefabs with `RoomMetadata`, `DoorSocket`, spawners (nested `RoomArt` from Dev 2)
- `Assets/_Project/Scenes/Sandbox_Dev1.unity`
- `Assets/_Project/Tests/EditMode/`
- `Assets/_Project/Scripts/Inventory/`
- `Assets/_Project/Scripts/Generation/`
- `Assets/_Project/Scripts/Enemies/`
- `Assets/_Project/Scripts/Economy/`
- `Assets/_Project/Scripts/SaveSystem/`
- `Assets/_Project/Scripts/Localization/`
- `Assets/_Project/Scripts/Steam/`
- `Assets/_Project/Scripts/EditorTools/`

### Dev 2 — World, Atmosphere, Tools, Shaders & Sound (`dev2/world`)
- `Assets/_Project/Art/`
- `Assets/_Project/Shaders/`
- `Assets/_Project/Prefabs/Player/`
- `Assets/_Project/Prefabs/RoomArt/`
- `Assets/_Project/Scenes/Sandbox_Dev2.unity`
- `Assets/_Project/Scripts/Player/`
- `Assets/_Project/Scripts/Tools/`
- `Assets/_Project/Scripts/Visuals/`
- `Assets/_Project/Scripts/Audio/`
- `Assets/_Project/Scripts/UI/`

---

## 2. Hard Rules (Unity 6 & Architecture)

1. **NEVER hand-edit Unity YAML/binary assets as text:**
   - Do **NOT** create or text-edit `.unity`, `.prefab`, `.mat`, `.asset`, `.controller`, `.anim`, or `.meta` files manually.
   - Use **Unity MCP** or **C# Editor scripts** in `Assets/_Project/Scripts/EditorTools/` instead.
2. **MonoBehaviour Size Limit (`<= 250 lines`):**
   - Keep every `MonoBehaviour` thin (`<= 250` lines).
   - Extract pure domain logic (oxygen math, grid inventory, procedural layout, economy, save serialization, AI decision helpers) into plain C# classes with zero `MonoBehaviour` dependency so they are testable in NUnit `EditMode` tests.
3. **Zero Silent Allocation in Hot Paths:**
   - Avoid LINQ, `GetComponent`, `Physics.OverlapSphere` (prefer `OverlapSphereNonAlloc`), and string concatenation in `Update` / `FixedUpdate`.
4. **Static Event Bus Hygiene:**
   - Always unsubscribe in `OnDisable` / `OnDestroy`.
   - Call `NoiseBus.Clear()` and `PlayerVitalsEvents.Clear()` in `EditMode` test `[TearDown]` / `[SetUp]` and on scene unload when needed.
5. **Namespaces & Assembly Structure:**
   - Root namespace: `HadalSalvage`.
   - Sub-namespaces mirror folders: `HadalSalvage.Core`, `HadalSalvage.Core.Data`, `HadalSalvage.Inventory`, `HadalSalvage.Generation`, `HadalSalvage.Enemies`, `HadalSalvage.Economy`, `HadalSalvage.SaveSystem`, `HadalSalvage.Localization`, `HadalSalvage.Steam`, `HadalSalvage.EditorTools`.
6. **Git & Git LFS Discipline:**
   - Binary art/audio files (`.fbx`, `.png`, `.wav`, `.mp3`, `.psd`, `.tga`, `.bank`, etc.) are tracked via Git LFS (`.gitattributes`).
   - Never commit `Library/`, `Temp/`, `Obj/`, `Logs/`, or generated `.csproj`/`.sln` files.
   - Never commit secrets, Steam credentials, or API keys.

---

## 3. Core Contracts Quick Reference (`Assets/_Project/Scripts/Core/`)

- `IInteractable` — player world interaction (`PromptText`, `CanInteract`, `Interact`)
- `IHidable` — lockers & hiding spots (`IsOccupied`, `IsDoorClosed`, `HideCameraPoint`, `Enter`, `Exit`)
- `IDamageable` — damage intake (`TakeDamage(DamageType, float, Vector3)`)
- `ISonarProvider` — radar blips (`GetBlipsInRadius(Vector3, float)`)
- `IPlayerLightState` — flashlight state (`IsLightOn`)
- `IDoor` — doors & welded bulkheads (`IsOpen`, `IsWelded`, `Toggle(bool byEnemy)`, `CutProgress(float delta)`)
- `NoiseBus` — static noise propagation bus (`Emit(Vector3, float, NoiseType)`)
- `PlayerVitalsEvents` — vitals & horror state events (`OnOxygenChanged`, `OnSuitLeakChanged`, `OnVisorDamageChanged`, `OnBreathHoldState`, `OnPlayerDied`)

---

## 4. Skills to Load

Before editing C# or prefabs in this repository:
- Always apply **`hadal-core-guard`** (`.agents/skills/hadal-core-guard/SKILL.md`).
- When touching room prefabs or validation tools, apply **`hadal-room-validator`**.
- Use the installed **`awesome-gamedev-agent-skills`** Unity 6 skills (`unity-csharp-scripting`, `unity-scriptableobjects`, `unity-navmesh`, `game-ai`, `procedural-gen`, `save-systems`, `roguelike`, `performance-optimization`, `unity-build-pipeline`, `steam-publish`).
