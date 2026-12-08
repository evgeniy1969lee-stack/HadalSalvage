namespace Hadal.Audio
{
    /// <summary>Имена FMOD-параметров. Должны совпадать с FMODProject/Scripts/BuildHadalProject.js.</summary>
    public static class AudioParams
    {
        /// <summary>Глобальный, 0..1: 1 — баллон полон, 0 — пуст. Дыхание становится глубже и чаще.</summary>
        public const string OxygenRatio = "OxygenRatio";

        /// <summary>Глобальный, 0..1: задержка дыхания. Low-Pass на эмбиент и нарастающее сердцебиение.</summary>
        public const string HoldBreath = "HoldBreath";

        /// <summary>Локальный у события монстра, 0..1: 0 — слышно чисто, 1 — глухо сквозь металл.</summary>
        public const string Occlusion = "Occlusion";

        /// <summary>Локальный у шагов, 0..1: 0 — шаг, 1 — бег.</summary>
        public const string Intensity = "Intensity";

        /// <summary>Локальный у шелеста воды при плавании, 0..1.</summary>
        public const string Speed = "Speed";

        /// <summary>Локальный у шипения течи скафандра, 0..1.</summary>
        public const string Leak = "Leak";
    }

    /// <summary>Пути FMOD-событий. Если в Studio они названы иначе — меняй здесь или в Инспекторе компонентов.</summary>
    public static class AudioEvents
    {
        // игрок
        public const string PlayerBreath = "event:/Player/Breath";
        public const string PlayerHeartbeat = "event:/Player/Heartbeat";
        public const string SuitLeak = "event:/Player/SuitLeak";
        public const string Footstep = "event:/Player/Footstep";
        public const string SwimMove = "event:/Player/SwimMove";
        public const string SwimDash = "event:/Player/SwimDash";
        public const string BootsOn = "event:/Player/BootsOn";
        public const string BootsOff = "event:/Player/BootsOff";
        public const string VisorCrack = "event:/Player/VisorCrack";

        // инструменты
        public const string HarpoonFire = "event:/Tools/Harpoon/Fire";
        public const string HarpoonReload = "event:/Tools/Harpoon/Reload";
        public const string HarpoonImpact = "event:/Tools/Harpoon/Impact";
        public const string CutterLoop = "event:/Tools/Cutter/Loop";
        public const string FlashlightClick = "event:/Tools/Flashlight/Click";
        public const string SonarPing = "event:/Tools/Sonar/Ping";
        public const string ToolSwitch = "event:/Tools/Switch";
        public const string PatchSpray = "event:/Tools/Patch/Spray";
        public const string PatchDone = "event:/Tools/Patch/Done";
        public const string FlareThrow = "event:/Tools/Flare/Throw";
        public const string FlareBurn = "event:/Tools/Flare/Burn";

        // взаимодействие и UI
        public const string LockerEnter = "event:/Interact/LockerEnter";
        public const string LockerExit = "event:/Interact/LockerExit";
        public const string InventoryOpen = "event:/UI/InventoryOpen";
        public const string InventoryClose = "event:/UI/InventoryClose";

        // эмбиент
        public const string AbyssBed = "event:/Ambience/AbyssBed";
        public const string StationHum = "event:/Ambience/StationHum";
        public const string HullCreak = "event:/Ambience/HullCreak";
        public const string Bubbles = "event:/Ambience/Bubbles";
        public const string DistantRumble = "event:/Ambience/DistantRumble";
        public const string MetalKnock = "event:/Ambience/MetalKnock";
        public const string Drips = "event:/Ambience/Drips";
        public const string LeviathanCall = "event:/Ambience/LeviathanCall";
        public const string LampBuzz = "event:/Ambience/LampBuzz";

        // враги
        public const string StalkerRadio = "event:/Enemies/Stalker/Radio";
    }
}
