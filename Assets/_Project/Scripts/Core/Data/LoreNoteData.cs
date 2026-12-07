using UnityEngine;

namespace HadalSalvage.Core.Data
{
    [CreateAssetMenu(fileName = "LoreNoteData", menuName = "Hadal Salvage/Data/Lore Note")]
    public class LoreNoteData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string noteId = "lore_01";
        [SerializeField, Range(1, 4)] private int sectorIndex = 1;
        [SerializeField, Min(0)] private int chronologicalOrder;

        [Header("Localization Keys")]
        [SerializeField] private string titleLocKey = "lore.01.title";
        [SerializeField] private string authorLocKey = "lore.01.author";
        [SerializeField] private string bodyLocKey = "lore.01.body";

        [Header("Optional Visual")]
        [SerializeField] private Sprite attachmentSprite;

        public string NoteId => noteId;
        public int SectorIndex => sectorIndex;
        public int ChronologicalOrder => chronologicalOrder;
        public string TitleLocKey => titleLocKey;
        public string AuthorLocKey => authorLocKey;
        public string BodyLocKey => bodyLocKey;
        public Sprite AttachmentSprite => attachmentSprite;

        private void OnValidate()
        {
            sectorIndex = Mathf.Clamp(sectorIndex, 1, 4);
            chronologicalOrder = Mathf.Max(0, chronologicalOrder);
        }
    }
}
