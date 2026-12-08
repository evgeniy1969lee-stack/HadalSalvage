// [DEV2-TEMP] Временная заглушка контракта: в плейбуке сигнатура не описана. Dev 1: заменить своей версией
// (PlasmaCutterTool вызывает IsWelded и CutProgress) или удалить этот файл и поправить вызов.
using UnityEngine;

namespace Hadal.Core
{
    /// <summary>Дверь сектора. Заваренную дверь режет плазменный резак игрока.</summary>
    public interface IDoor
    {
        /// <summary>Дверь заварена и поддаётся резаку.</summary>
        bool IsWelded { get; }

        /// <summary>Резак греет дверь: <paramref name="seconds"/> — сколько секунд резки прошло с прошлого вызова.
        /// Дверь сама решает, сколько секунд нужно, и открывается по завершении.</summary>
        void CutProgress(float seconds, Vector3 hitPoint);
    }
}
