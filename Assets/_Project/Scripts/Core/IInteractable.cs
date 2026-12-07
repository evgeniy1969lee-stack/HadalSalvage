namespace HadalSalvage.Core
{
    /// <summary>
    /// Contract for any world object the player can interact with (loot containers, doors, pods, lore notes).
    /// </summary>
    public interface IInteractable
    {
        string PromptText { get; }
        bool CanInteract(PlayerContext ctx);
        void Interact(PlayerContext ctx);
    }
}
