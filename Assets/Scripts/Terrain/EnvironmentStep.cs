using UnityEngine;

/// <summary>
/// Базовый класс для всех шагов генерации окружения. Задаёт общий контракт:
/// Configure получает общие настройки, Generate строит объекты или рельеф,
/// Clear убирает результат. Также даёт общие инструменты для шума и сида.
/// </summary>
public abstract class EnvironmentStep : MonoBehaviour
{
    [Tooltip("Смещение сида для этого шага. Разные значения дают разные места роста у деревьев, кустов и травы при одном общем сиде.")]
    [SerializeField] private int seedOffset;

    private EnvironmentSettings settings;

    /// <summary>Общие настройки генерации, переданные генератором окружения.</summary>
    protected EnvironmentSettings Settings => settings;

    /// <summary>Итоговый сид шага: общий сид плюс смещение этого шага.</summary>
    protected int Seed => settings.seed + seedOffset;

    /// <summary>Мировая высота воды из общих настроек.</summary>
    protected float WaterLevel => settings.waterLevel;

    /// <summary>
    /// Получает общие настройки от генератора окружения. Вызывается перед Generate.
    /// </summary>
    /// <param name="newSettings">Общие настройки, по ссылке.</param>
    public void Configure(EnvironmentSettings newSettings)
    {
        settings = newSettings;
    }

    /// <summary>Строит результат шага. Реализуется в каждом наследнике.</summary>
    public abstract void Generate();

    /// <summary>
    /// Убирает результат шага. По умолчанию ничего не делает: не каждому шагу нужно очищать.
    /// </summary>
    public virtual void Clear()
    {
    }

    /// <summary>
    /// Возвращает смещение шума, зависящее от сида. Одинаковый сид даёт одинаковое смещение.
    /// </summary>
    /// <returns>Двумерное смещение для выборки шума Перлина.</returns>
    protected Vector2 GetNoiseOffset()
    {
        System.Random random = new System.Random(Seed);
        return new Vector2(random.Next(0, 10000), random.Next(0, 10000));
    }

    /// <summary>
    /// Выборка шума Перлина с масштабом и смещением.
    /// </summary>
    /// <param name="x">Позиция по оси X в метрах.</param>
    /// <param name="z">Позиция по оси Z в метрах.</param>
    /// <param name="scale">Размер пятен шума в метрах.</param>
    /// <param name="offset">Смещение из GetNoiseOffset.</param>
    /// <returns>Значение от 0 до 1 (примерно, в основном около 0.5).</returns>
    protected float GetNoise(float x, float z, float scale, Vector2 offset)
    {
        return Mathf.PerlinNoise(x / scale + offset.x, z / scale + offset.y);
    }
}
