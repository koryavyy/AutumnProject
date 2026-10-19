using UnityEngine;

/// <summary>
/// Базовый класс для шагов, которые работают с уже построенным терейном:
/// расстановка объектов, трава, вода, покраска. Хранит ссылку на терейн
/// и общие проверки «можно ли здесь расти».
/// Позиции в этом классе задаются нормализованными координатами (от 0 до 1) вдоль терейна.
/// </summary>
public abstract class TerrainStep : EnvironmentStep
{
    [Tooltip("Терейн, с которым работает шаг.")]
    [SerializeField] private Terrain terrain;

    [Tooltip("Отступ от воды в метрах по высоте: ниже уровня воды плюс этот отступ растительность не растёт.")]
    [SerializeField] private float shoreMargin = 1f;

    [Tooltip("Максимальный уклон в градусах, на котором ещё растёт растительность.")]
    [SerializeField] private float maxSlope = 30f;

    [Tooltip("На сколько метров за границу игровой области продолжается растительность. Нужно, чтобы буфер не выглядел голым в тумане. 0 ограничивает растительность игровой областью.")]
    [SerializeField] private float extraMargin = 0f;

    /// <summary>Терейн, с которым работает шаг.</summary>
    protected Terrain TargetTerrain
    {
        get
        {
            return terrain;
        }
    }

    /// <summary>Данные терейна: карта высот, размеры, слои.</summary>
    protected TerrainData Data
    {
        get
        {
            return terrain.terrainData;
        }
    }

    /// <summary>
    /// Проверяет, подходит ли точка для растительности: внутри игровой области
    /// (с учётом отступа), выше воды и не на слишком крутом склоне.
    /// </summary>
    /// <param name="nx">Позиция по оси X вдоль терейна, от 0 до 1.</param>
    /// <param name="nz">Позиция по оси Z вдоль терейна, от 0 до 1.</param>
    /// <returns>true, если здесь можно что-то ставить.</returns>
    protected bool IsLand(float nx, float nz)
    {
        if (!IsInsidePlayableArea(nx, nz))
        {
            return false;
        }

        if (GetWorldHeight(nx, nz) < WaterLevel + shoreMargin)
        {
            return false;
        }

        return Data.GetSteepness(nx, nz) <= maxSlope;
    }

    /// <summary>
    /// Проверяет, лежит ли точка внутри игровой области, расширенной на extraMargin.
    /// Если границы ещё не заданы (например, шаг запущен без генератора рельефа),
    /// считается, что игровая область занимает весь терейн.
    /// </summary>
    /// <param name="nx">Позиция по оси X вдоль терейна, от 0 до 1.</param>
    /// <param name="nz">Позиция по оси Z вдоль терейна, от 0 до 1.</param>
    /// <returns>true, если точка внутри расширенной игровой области.</returns>
    protected bool IsInsidePlayableArea(float nx, float nz)
    {
        if (Settings == null)
        {
            return true;
        }

        Rect area = Settings.playableArea;

        if (area.width <= 0f || area.height <= 0f)
        {
            return true;
        }

        // Расширяем область на extraMargin со всех сторон
        Rect expanded = new Rect(
            area.xMin - extraMargin,
            area.yMin - extraMargin,
            area.width + 2f * extraMargin,
            area.height + 2f * extraMargin);

        Vector3 size = Data.size;
        return expanded.Contains(new Vector2(nx * size.x, nz * size.z));
    }

    /// <summary>
    /// Возвращает мировую высоту земли в точке.
    /// </summary>
    /// <param name="nx">Позиция по оси X вдоль терейна, от 0 до 1.</param>
    /// <param name="nz">Позиция по оси Z вдоль терейна, от 0 до 1.</param>
    /// <returns>Высота Y в мировых координатах.</returns>
    protected float GetWorldHeight(float nx, float nz)
    {
        return Data.GetInterpolatedHeight(nx, nz) + terrain.transform.position.y;
    }

    /// <summary>
    /// Возвращает точку на поверхности земли в мировых координатах.
    /// </summary>
    /// <param name="nx">Позиция по оси X вдоль терейна, от 0 до 1.</param>
    /// <param name="nz">Позиция по оси Z вдоль терейна, от 0 до 1.</param>
    /// <returns>Точка на земле в мировых координатах.</returns>
    protected Vector3 GetWorldPoint(float nx, float nz)
    {
        Vector3 size = Data.size;
        Vector3 point = terrain.transform.position + new Vector3(nx * size.x, 0f, nz * size.z);
        point.y = GetWorldHeight(nx, nz);
        return point;
    }
}
