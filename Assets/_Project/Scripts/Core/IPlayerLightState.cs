// [DEV2-TEMP] Временная заглушка контракта. Dev 1: заменить своей версией; враги читают её, чтобы реагировать на свет.
namespace Hadal.Core
{
    /// <summary>Состояние фонаря игрока. Реализует FlashlightTool (Dev 2), читают враги (Dev 1).</summary>
    public interface IPlayerLightState
    {
        /// <summary>Фонарь включён (в том числе в момент мигания).</summary>
        bool IsLightOn { get; }

        /// <summary>Реально излучаемая яркость 0..1 с учётом батареи и мигания: 0 = тьма.</summary>
        float EmittedIntensity01 { get; }
    }
}
