namespace HadalSalvage.Core
{
    /// <summary>
    /// Exposes the player's flashlight state so AI perception (Light Lurker, Stalker Mimic)
    /// and hallucination systems can react without coupling to Dev 2's player controller.
    /// </summary>
    public interface IPlayerLightState
    {
        bool IsLightOn { get; }
    }
}
