// [DEV2-TEMP] Временная заглушка контракта. Dev 1: заменить своей версией (сохранив имя TakeDamage) или удалить этот файл.
using UnityEngine;

namespace Hadal.Core
{
    /// <summary>Всё, что можно ранить: враги, разбиваемые объекты. Гарпун Dev 2 станит врага через этот вызов.</summary>
    public interface IDamageable
    {
        /// <param name="amount">Урон (у гарпуна — станящий удар).</param>
        /// <param name="hitPoint">Точка попадания в мире.</param>
        /// <param name="hitDirection">Направление полёта снаряда (для отбрасывания).</param>
        void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection);
    }
}
