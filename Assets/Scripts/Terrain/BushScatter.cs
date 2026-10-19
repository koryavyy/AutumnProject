using UnityEngine;

/// <summary>
/// Расстановка кустов. Вся логика лежит в ScatterStep, здесь задаётся только
/// имя контейнера в Hierarchy.
/// </summary>
public class BushScatter : ScatterStep
{
    /// <summary>Имя объекта-контейнера для сгенерированных кустов.</summary>
    protected override string ContainerName => "Generated Bushes";
}
