using UnityEngine;

/// <summary>
/// Шаг генерации: красит песком полосу вдоль воды (и дно реки).
/// Работает с текстурными слоями терейна (те, что рисуются в Paint Texture).
/// Каждый запуск сначала заливает всю карту основным слоем (трава),
/// а потом смешивает песок там, где земля близко к уровню воды.
/// Повторный запуск не накапливает старую покраску, но ручная покраска слоёв стирается.
/// Должен идти после воды: уровень воды берётся из общих настроек.
/// </summary>
public class SandPainter : TerrainStep
{
    [Tooltip("Номер основного слоя (трава) в списке Terrain Layers, начиная с нуля.")]
    [SerializeField] private int baseLayer = 0;

    [Tooltip("Номер слоя песка в списке Terrain Layers, начиная с нуля.")]
    [SerializeField] private int sandLayer = 1;

    [Tooltip("Насколько высоко над уровнем воды идёт песок, в метрах.")]
    [SerializeField] private float sandHeight = 1.2f;

    [Tooltip("Ширина плавного перехода от песка к траве, в метрах высоты. Не ставь 0.")]
    [SerializeField] private float edgeBlend = 0.6f;

    [Tooltip("Размер пятен шума, который делает границу песка неровной, в метрах.")]
    [SerializeField] private float noiseScale = 12f;

    [Tooltip("На сколько метров высоты шум смещает границу песка. 0 даёт ровную линию.")]
    [SerializeField] private float noiseAmount = 0.5f;

    /// <summary>
    /// Заполняет карту текстурных слоёв: везде трава, у воды песок.
    /// </summary>
    public override void Generate()
    {
        TerrainData data = Data;
        int layerCount = data.alphamapLayers;

        // Слои должны существовать: их создают в Paint Texture -> Create Layer
        if (baseLayer == sandLayer || layerCount <= Mathf.Max(baseLayer, sandLayer))
        {
            Debug.LogWarning("SandPainter: нужно минимум два разных текстурных слоя (трава и песок). Добавь их в Paint Texture.");
            return;
        }

        int width = data.alphamapWidth;
        int height = data.alphamapHeight;
        Vector3 size = data.size;
        Vector2 noiseOffset = GetNoiseOffset();

        // Карта слоёв: [строка (ось Z), столбец (ось X), номер слоя] = вес слоя в точке.
        // Сумма весов всех слоёв в точке должна быть равна 1
        float[,,] maps = new float[height, width, layerCount];

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                // Позиция точки на терейне в долях от 0 до 1
                float nx = (float)x / (width - 1);
                float nz = (float)z / (height - 1);

                float sand = GetSandWeight(nx, nz, size, noiseOffset);

                // Остальное в точке закрашивает основной слой, чтобы сумма была равна 1
                maps[z, x, baseLayer] = 1f - sand;
                maps[z, x, sandLayer] = sand;
            }
        }

        data.SetAlphamaps(0, 0, maps);
    }

    /// <summary>
    /// Возвращает карту слоёв в исходное состояние: вся земля основным слоем.
    /// </summary>
    public override void Clear()
    {
        TerrainData data = Data;
        int width = data.alphamapWidth;
        int height = data.alphamapHeight;
        float[,,] maps = new float[height, width, data.alphamapLayers];

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                maps[z, x, baseLayer] = 1f;
            }
        }

        data.SetAlphamaps(0, 0, maps);
    }

    /// <summary>
    /// Считает, сколько песка в точке: 1 у самой воды и под водой, 0 выше полосы песка,
    /// между ними плавный переход.
    /// </summary>
    /// <param name="nx">Позиция по оси X в долях от 0 до 1.</param>
    /// <param name="nz">Позиция по оси Z в долях от 0 до 1.</param>
    /// <param name="size">Размер терейна в метрах.</param>
    /// <param name="noiseOffset">Смещение шума, зависящее от сида.</param>
    /// <returns>Вес песка от 0 до 1.</returns>
    private float GetSandWeight(float nx, float nz, Vector3 size, Vector2 noiseOffset)
    {
        // Высота точки над уровнем воды (под водой значение отрицательное)
        float aboveWater = GetWorldHeight(nx, nz) - WaterLevel;

        // Шум сдвигает границу то вверх, то вниз, поэтому она получается неровной.
        // Шум Перлина даёт значения около 0.5, поэтому вычитаем 0.5 и растягиваем в обе стороны
        float noise = GetNoise(nx * size.x, nz * size.z, noiseScale, noiseOffset);
        float shifted = aboveWater + (noise - 0.5f) * 2f * noiseAmount;

        // Ниже (sandHeight - edgeBlend) песка полно, выше sandHeight нет совсем.
        // InverseLerp сам ограничивает результат от 0 до 1
        float t = Mathf.InverseLerp(sandHeight - edgeBlend, sandHeight, shifted);
        return 1f - Mathf.SmoothStep(0f, 1f, t);
    }
}
