// [DEV2-TEMP] Временная заглушка контракта из плейбука. Dev 1: заменить своей версией (можно удалить этот файл).
using UnityEngine;

namespace Hadal.Core
{
    /// <summary>Объект, с которым игрок взаимодействует по E (лут, двери, терминалы, шкафчики).</summary>
    public interface IInteractable
    {
        /// <summary>Текст подсказки, который показывается при наведении.</summary>
        string PromptText { get; }

        void Interact(GameObject interactor);
    }
}
