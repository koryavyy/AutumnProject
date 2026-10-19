using UnityEngine;

/// <summary>
/// Расстановка деревьев. Вся логика лежит в ScatterStep, здесь задаётся только
/// имя контейнера в Hierarchy.
/// </summary>
public class TreeScatter : ScatterStep
{
    /// <summary>Имя объекта-контейнера для сгенерированных деревьев.</summary>
    protected override string ContainerName => "Generated Trees";
}
