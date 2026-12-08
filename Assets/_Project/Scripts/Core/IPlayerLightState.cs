namespace HadalSalvage.Core
{
    /// <summary>
    /// Exposes the player's flashlight state so AI perception (Light Lurker, Stalker Mimic)
    /// and hallucination systems can react without coupling to Dev 2's player controller.
    /// </summary>
    public interface IPlayerLightState
    {
        bool IsLightOn { get; }

        /// <summary>Normalized emitted light intensity (0..1) factoring in battery level and flicker.</summary>
        float EmittedIntensity01 { get; }
    }
}
