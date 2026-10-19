using UnityEngine;

/// <summary>
/// Шаг генерации: заполняет слой деталей терейна травой. Густота плавно меняется шумом,
/// пустые места разбросаны равномерно, а не островами. Трава не растёт на воде, на крутых
/// склонах и под объектами из списка clearAround (камни, деревья, кусты):
/// размер дырки в траве берётся из коллайдеров объекта.
/// Должен идти в списке шагов после всей расстановки объектов, под которыми надо вырезать траву.
/// </summary>
public class GrassPainter : TerrainStep
{
    [Tooltip("Номер модели травы в списке Paint Details, начиная с нуля.")]
    [SerializeField] private int detailLayer = 0;

    [Tooltip("Разрешение карты деталей. Должно делиться на Resolution Per Patch. Чем больше, тем мельче ячейки.")]
    [SerializeField] private int detailResolution = 1024;

    [Tooltip("Размер одного участка отрисовки в ячейках.")]
    [SerializeField] private int resolutionPerPatch = 16;

    [Tooltip("Размер пятен густоты в метрах.")]
    [SerializeField] private float noiseScale = 25f;

    [Tooltip("Насколько шум меняет густоту. 0 даёт ровный ковёр, 1 даёт сильные перепады, но без пустых островов.")]
    [SerializeField, Range(0f, 1f)] private float noiseInfluence = 0.4f;

    [Tooltip("Среднее число травинок на ячейку. Бывает дробным: 0.5 значит травинка в каждой второй ячейке.")]
    [SerializeField] private float averagePerCell = 1f;

    [Header("Clearing")]
    [Tooltip("Шаги расстановки, под объектами которых нужно убрать траву: камни, деревья, кусты. Размер дырки берётся из коллайдеров объекта, поэтому у деревьев убирается трава только под стволом, а не под всей кроной.")]
    [SerializeField] private ScatterStep[] clearAround;

    [Tooltip("На сколько метров вокруг коллайдера дополнительно убирается трава.")]
    [SerializeField] private float clearPadding = 0.3f;

    /// <summary>
    /// Главный метод шага: считает количество травы в каждой ячейке, вырезает траву
    /// под объектами и записывает результат в слой деталей терейна.
    /// </summary>
    public override void Generate()
    {
        TerrainData data = Data;

        if (data.detailPrototypes.Length <= detailLayer)
        {
            Debug.LogWarning("Сначала добавь модель травы: Paint Details -> кнопка +.");
            return;
        }

        // Смена разрешения сбрасывает слои деталей, поэтому делаем её до записи
        data.SetDetailResolution(detailResolution, resolutionPerPatch);

        int width = data.detailWidth;
        int height = data.detailHeight;
        int[,] cells = new int[height, width];
        Vector2 noiseOffset = GetNoiseOffset();
        System.Random random = new System.Random(Seed);

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float nz = (float)z / (height - 1);
                cells[z, x] = GetAmount(nx, nz, noiseOffset, random);
            }
        }

        ClearAroundObjects(cells, width, height);

        data.SetDetailLayer(0, 0, detailLayer, cells);
    }

    /// <summary>
    /// Стирает траву этого слоя по всему терейну.
    /// </summary>
    public override void Clear()
    {
        TerrainData data = Data;
        int[,] empty = new int[data.detailHeight, data.detailWidth];
        data.SetDetailLayer(0, 0, detailLayer, empty);
    }

    /// <summary>
    /// Считает, сколько травинок должно быть в ячейке.
    /// </summary>
    /// <param name="nx">Позиция ячейки по оси X вдоль терейна, от 0 до 1.</param>
    /// <param name="nz">Позиция ячейки по оси Z вдоль терейна, от 0 до 1.</param>
    /// <param name="noiseOffset">Смещение шума, зависящее от сида.</param>
    /// <param name="random">Генератор случайных чисел для округления дробной густоты.</param>
    /// <returns>Целое число травинок, 0 если здесь трава расти не должна.</returns>
    private int GetAmount(float nx, float nz, Vector2 noiseOffset, System.Random random)
    {
        if (!IsLand(nx, nz))
        {
            return 0;
        }

        Vector3 size = Data.size;
        float noise = GetNoise(nx * size.x, nz * size.z, noiseScale, noiseOffset);

        // Шум Перлина даёт значения около 0.5, поэтому умножаем на 2: среднее остаётся равным averagePerCell
        float factor = Mathf.Lerp(1f, noise * 2f, noiseInfluence);

        return RoundRandomly(factor * averagePerCell, random);
    }

    /// <summary>
    /// Округляет дробное число случайно: 2.4 превращается в 2 или 3,
    /// причём тройка выпадает с вероятностью 40%. Так среднее значение сохраняется,
    /// а пустые ячейки распределяются равномерно.
    /// </summary>
    /// <param name="value">Дробное число.</param>
    /// <param name="random">Генератор случайных чисел.</param>
    /// <returns>Целое число рядом со значением.</returns>
    private int RoundRandomly(float value, System.Random random)
    {
        int whole = Mathf.FloorToInt(value);
        float fraction = value - whole;

        if (random.NextDouble() < fraction)
        {
            whole++;
        }

        return whole;
    }

    /// <summary>
    /// Обходит все объекты из шагов clearAround и убирает траву под каждым.
    /// </summary>
    /// <param name="cells">Карта травы, которую нужно поправить.</param>
    /// <param name="width">Ширина карты в ячейках.</param>
    /// <param name="height">Высота карты в ячейках.</param>
    private void ClearAroundObjects(int[,] cells, int width, int height)
    {
        if (clearAround == null)
        {
            return;
        }

        // Объекты только что созданы или сдвинуты, а границы коллайдеров обновляются
        // вместе с физикой. Без синхронизации они могут оказаться устаревшими
        Physics.SyncTransforms();

        foreach (ScatterStep scatter in clearAround)
        {
            if (scatter == null)
            {
                continue;
            }

            Transform container = scatter.GetContainer();

            // Расстановка ещё не запускалась: убирать нечего
            if (container == null)
            {
                continue;
            }

            foreach (Transform instance in container)
            {
                ClearCellsUnder(instance, cells, width, height);
            }
        }
    }

    /// <summary>
    /// Убирает траву в эллипсе под одним объектом. Размер эллипса берётся из границ
    /// коллайдеров объекта, плюс clearPadding. Если у объекта нет коллайдеров,
    /// убирается только маленький круг радиуса clearPadding вокруг его позиции.
    /// </summary>
    /// <param name="instance">Объект, под которым нужно убрать траву.</param>
    /// <param name="cells">Карта травы, которую нужно поправить.</param>
    /// <param name="width">Ширина карты в ячейках.</param>
    /// <param name="height">Высота карты в ячейках.</param>
    private void ClearCellsUnder(Transform instance, int[,] cells, int width, int height)
    {
        Collider[] colliders = instance.GetComponentsInChildren<Collider>();

        // Запасной вариант: без коллайдеров считаем, что объект занимает одну точку
        Bounds bounds = new Bounds(instance.position, Vector3.zero);

        if (colliders.Length > 0)
        {
            // Объединяем границы всех коллайдеров в одну общую
            bounds = colliders[0].bounds;

            for (int i = 1; i < colliders.Length; i++)
            {
                bounds.Encapsulate(colliders[i].bounds);
            }
        }

        Vector3 size = Data.size;
        Vector3 origin = TargetTerrain.transform.position;

        // Полуоси эллипса в метрах
        float radiusX = bounds.extents.x + clearPadding;
        float radiusZ = bounds.extents.z + clearPadding;

        // Диапазон ячеек, в который вписывается эллипс
        int minX = WorldToCell(bounds.center.x - radiusX, origin.x, size.x, width);
        int maxX = WorldToCell(bounds.center.x + radiusX, origin.x, size.x, width);
        int minZ = WorldToCell(bounds.center.z - radiusZ, origin.z, size.z, height);
        int maxZ = WorldToCell(bounds.center.z + radiusZ, origin.z, size.z, height);

        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                // Мировая позиция центра ячейки
                float worldX = origin.x + (float)x / (width - 1) * size.x;
                float worldZ = origin.z + (float)z / (height - 1) * size.z;

                // Уравнение эллипса: точка внутри, если сумма квадратов не больше 1
                float dx = (worldX - bounds.center.x) / radiusX;
                float dz = (worldZ - bounds.center.z) / radiusZ;

                if (dx * dx + dz * dz <= 1f)
                {
                    cells[z, x] = 0;
                }
            }
        }
    }

    /// <summary>
    /// Переводит мировую координату в номер ячейки вдоль одной оси терейна.
    /// </summary>
    /// <param name="worldCoord">Мировая координата в метрах.</param>
    /// <param name="origin">Мировая координата начала терейна по этой оси.</param>
    /// <param name="size">Размер терейна по этой оси в метрах.</param>
    /// <param name="cellCount">Число ячеек вдоль этой оси.</param>
    /// <returns>Номер ячейки, ограниченный границами карты.</returns>
    private int WorldToCell(float worldCoord, float origin, float size, int cellCount)
    {
        float normalized = Mathf.Clamp01((worldCoord - origin) / size);
        return Mathf.RoundToInt(normalized * (cellCount - 1));
    }
}
