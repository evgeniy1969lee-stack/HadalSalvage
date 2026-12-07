namespace HadalSalvage.Core
{
    /// <summary>
    /// Contract for station bulkhead doors that can be toggled by player/AI or cut open when welded.
    /// </summary>
    public interface IDoor
    {
        bool IsOpen { get; }
        bool IsWelded { get; }
        void Toggle(bool byEnemy);
        void CutProgress(float delta);
    }
}
