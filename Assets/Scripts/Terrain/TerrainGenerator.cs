using UnityEngine;

/// <summary>
/// Шаг генерации: строит рельеф терейна из шума Перлина.
/// Терейн делается больше игровой области на ширину буфера по краям.
/// Буфер недоступен для игрока (ходить можно только там, где есть NavMesh),
/// а туман прячет его, поэтому обрыв у края терейна никогда не виден.
/// Границы игровой области записываются в общие настройки для остальных шагов.
/// Должен идти первым в списке шагов: всё остальное считается от высоты земли.
/// </summary>
[RequireComponent(typeof(Terrain))]
public class TerrainGenerator : EnvironmentStep
{
    [Tooltip("Разрешение карты высот. Должно быть вида 2^n + 1: 257, 513, 1025.")]
    [SerializeField] private int resolution = 513;

    [Tooltip("Полный размер терейна в метрах (ширина, высота, длина), вместе с буфером по краям.")]
    [SerializeField] private Vector3 size = new Vector3(360f, 40f, 360f);

    [Tooltip("Ширина недоступного буфера с каждой стороны, в метрах. Игровая область равна размеру терейна минус две такие ширины. Должна быть больше расстояния, на котором туман полностью скрывает землю.")]
    [SerializeField] private float borderWidth = 80f;

    [Tooltip("Размер форм рельефа в метрах. Больше значение даёт широкие плавные холмы.")]
    [SerializeField] private float noiseScale = 60f;

    [Tooltip("Сколько слоёв шума складывается. 1 это гладкие волны, 4 уже похоже на природу.")]
    [SerializeField] private int octaves = 4;

    [Tooltip("Насколько слабее каждый следующий слой шума (от 0 до 1).")]
    [SerializeField] private float persistence = 0.5f;

    [Tooltip("Во сколько раз каждый следующий слой шума мельче предыдущего.")]
    [SerializeField] private float lacunarity = 2f;

    [Tooltip("Степень, в которую возводится высота. Больше 1 даёт широкие равнины с редкими вершинами.")]
    [SerializeField] private float flatten = 1.5f;

    /// <summary>
    /// Главный метод шага: настраивает терейн, записывает границы игровой области
    /// в общие настройки и заполняет карту высот.
    /// </summary>
    public override void Generate()
    {
        TerrainData data = GetComponent<Terrain>().terrainData;

        // Порядок важен: смена разрешения сбрасывает высоты
        data.heightmapResolution = resolution;
        data.size = size;

        Settings.playableArea = CalculatePlayableArea();

        data.SetHeights(0, 0, BuildHeights());
    }

    /// <summary>
    /// Считает игровую область: терейн без буфера по краям.
    /// </summary>
    /// <returns>Прямоугольник игровой области в метрах от края терейна (x это X, y это Z).</returns>
    private Rect CalculatePlayableArea()
    {
        // Буфер не может съесть всю карту: оставляем игровую область минимум 10 метров
        float maxBorder = Mathf.Min(size.x, size.z) * 0.5f - 5f;
        float border = Mathf.Clamp(borderWidth, 0f, maxBorder);

        return new Rect(border, border, size.x - 2f * border, size.z - 2f * border);
    }

    /// <summary>
    /// Считает карту высот из нескольких слоёв шума.
    /// </summary>
    /// <returns>Двумерный массив высот, значения от 0 до 1 (доля высоты терейна).</returns>
    private float[,] BuildHeights()
    {
        float[,] heights = new float[resolution, resolution];
        Vector2 offset = GetNoiseOffset();
        float maxValue = GetMaxAmplitude();

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                // Позиция точки в метрах от края терейна
                float worldX = (float)x / (resolution - 1) * size.x;
                float worldZ = (float)y / (resolution - 1) * size.z;

                // Сумма слоёв шума, приведённая к диапазону от 0 до 1
                float h = SampleOctaves(worldX, worldZ, offset) / maxValue;
                heights[y, x] = Mathf.Pow(Mathf.Clamp01(h), flatten);
            }
        }

        return heights;
    }

    /// <summary>
    /// Складывает несколько слоёв шума Перлина: крупные формы и мелкие неровности.
    /// </summary>
    /// <param name="worldX">Позиция по оси X в метрах.</param>
    /// <param name="worldZ">Позиция по оси Z в метрах.</param>
    /// <param name="offset">Смещение шума, зависящее от сида.</param>
    /// <returns>Сумма слоёв шума (до приведения к диапазону от 0 до 1).</returns>
    private float SampleOctaves(float worldX, float worldZ, Vector2 offset)
    {
        float amplitude = 1f;
        float frequency = 1f;
        float total = 0f;

        for (int i = 0; i < octaves; i++)
        {
            total += GetNoise(worldX * frequency, worldZ * frequency, noiseScale, offset) * amplitude;
            amplitude *= persistence;
            frequency *= lacunarity;
        }

        return total;
    }

    /// <summary>
    /// Считает максимально возможную сумму слоёв шума, чтобы привести результат к диапазону от 0 до 1.
    /// </summary>
    /// <returns>Сумма амплитуд всех слоёв.</returns>
    private float GetMaxAmplitude()
    {
        float amplitude = 1f;
        float sum = 0f;

        for (int i = 0; i < octaves; i++)
        {
            sum += amplitude;
            amplitude *= persistence;
        }

        return sum;
    }
}
