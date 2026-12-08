using Hadal.Player;
using Hadal.UI;
using Hadal.Visuals;
using UnityEngine;

namespace Hadal.Audio
{
    /// <summary>
    /// Звуки взаимодействия: шкаф (забраться / выбраться), окно рюкзака (открыть / закрыть), трещина визора.
    /// Слушает LockerHidable.PlayerHiddenChanged, InventoryScreenUI.OpenChanged и SuitVisorController.CrackHit. Вешается на корень PlayerRig.
    /// </summary>
    public class InteractionAudio : MonoBehaviour
    {
        SuitVisorController visor;
        IAudioService sound;

        void Awake() => visor = GetComponentInChildren<SuitVisorController>(true);

        void OnEnable()
        {
            sound = AudioService.Current;
            LockerHidable.PlayerHiddenChanged += OnHidden;
            InventoryScreenUI.OpenChanged += OnInventory;
            if (visor != null) visor.CrackHit += OnCrack;
        }

        void OnDisable()
        {
            LockerHidable.PlayerHiddenChanged -= OnHidden;
            InventoryScreenUI.OpenChanged -= OnInventory;
            if (visor != null) visor.CrackHit -= OnCrack;
        }

        Vector3 Here => sound.Listener != null ? sound.Listener.position : transform.position;

        void OnHidden(bool hidden) => sound.PlayOneShot(hidden ? AudioEvents.LockerEnter : AudioEvents.LockerExit, Here);
        void OnInventory(bool open) => sound.PlayOneShot(open ? AudioEvents.InventoryOpen : AudioEvents.InventoryClose, Here);
        void OnCrack(int hits) => sound.PlayOneShot(AudioEvents.VisorCrack, Here);
    }
}
