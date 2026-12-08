// [DEV2-TEMP] Временная заглушка контракта: в плейбуке сигнатура не описана. Dev 1: заменить своей версией
// (WristSonarTool вызывает GetSonarTargets) или удалить этот файл и поправить вызов.
using System.Collections.Generic;
using UnityEngine;

namespace Hadal.Core
{
    /// <summary>Источник целей для наручного сонара: враги, лут, двери. Реализует Dev 1 на своих объектах/менеджерах.</summary>
    public interface ISonarProvider
    {
        /// <summary>Добавляет в <paramref name="results"/> мировые позиции целей в радиусе от точки; возвращает их число.</summary>
        int GetSonarTargets(Vector3 origin, float radius, List<Vector3> results);
    }
}
