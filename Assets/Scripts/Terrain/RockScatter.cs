/// <summary>
/// Шаг генерации: расставляет камни по карте.
/// Вся логика расстановки (шум, склоны, берег, случайный размер) лежит в ScatterStep,
/// здесь задаётся только имя контейнера, в который складываются созданные камни.
/// </summary>
public class RockScatter : ScatterStep
{
    /// <summary>Имя объекта-контейнера для сгенерированных камней в Hierarchy.</summary>
    protected override string ContainerName => "Generated Rocks";
}
