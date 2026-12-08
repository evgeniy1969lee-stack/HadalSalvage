// [DEV2-TEMP] Временная заглушка контракта из плейбука. Dev 1: заменить своей версией (можно удалить этот файл).
using UnityEngine;

namespace Hadal.Core
{
    /// <summary>Укрытие (шкафчик): игрок прячется внутри, враги его не видят.</summary>
    public interface IHidable
    {
        string PromptText { get; }
        bool IsOccupied { get; }

        /// <summary>Точка, в которую заезжает камера, пока игрок внутри.</summary>
        Transform HideCameraPoint { get; }

        void Enter(GameObject hider);
        void Exit(GameObject hider);
    }
}
