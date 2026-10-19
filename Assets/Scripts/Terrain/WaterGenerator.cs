using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Шаг генерации: прорубает реку в рельефе, ставит воду и записывает уровень воды
/// в общие настройки, чтобы деревья, кусты и трава держались подальше от берега.
/// Река идёт через весь терейн, включая буфер, и уходит в туман.
/// Должен идти в списке шагов после генератора рельефа и до растительности.
/// </summary>
public class WaterGenerator : TerrainStep
{
    /// <summary>Имя контейнера, в котором лежат все созданные объекты воды.</summary>
    private const string WaterName = "Generated Water";

    [Tooltip("Уровень воды как доля высоты терейна. 0.1 при высоте 40 м даёт воду на высоте 4 м.")]
    [SerializeField, Range(0f, 1f)] private float levelFraction = 0.1f;

    [Tooltip("Материал поверхности воды. Если не задан, плоскость будет с обычным материалом.")]
    [SerializeField] private Material waterMaterial;

    [Header("River")]
    [Tooltip("Половина ширины русла в метрах, то есть расстояние от середины реки до начала берега.")]
    [SerializeField] private float riverHalfWidth = 5f;

    [Tooltip("Глубина реки в метрах: на сколько дно ниже уровня воды.")]
    [SerializeField] private float riverDepth = 2f;

    [Tooltip("Крутизна берега: сколько метров высоты на метр в сторону от русла. 0.2 очень пологий, 0.8 крутой.")]
    [SerializeField] private float bankSlope = 0.4f;

    [Tooltip("Ширина скругления перегиба на верхнем краю берега, в метрах. 0 даёт острое ребро.")]
    [SerializeField] private float bankSmoothing = 3f;

    [Tooltip("Насколько река петляет: доля ширины терейна, на которую русло уходит от центра. 0 даёт прямую реку.")]
    [SerializeField, Range(0f, 0.5f)] private float meander = 0.25f;

    [Tooltip("Размер изгибов реки в метрах. Больше значение даёт длинные плавные петли.")]
    [SerializeField] private float meanderScale = 80f;

    [Header("Ford")]
    [Tooltip("Положение брода вдоль реки: 0 это начало терейна по оси Z, 1 это конец, 0.5 это середина.")]
    [SerializeField, Range(0f, 1f)] private float fordPosition = 0.5f;

    [Tooltip("Длина брода вдоль реки в метрах.")]
    [SerializeField] private float fordLength = 15f;

    [Tooltip("Глубина воды в броде в метрах. Чем меньше, тем мельче.")]
    [SerializeField] private float fordDepth = 0.4f;

    /// <summary>
    /// Главный метод шага: считает уровень воды, прорубает русло и создаёт объекты воды.
    /// Вызывается из EnvironmentGenerator.
    /// </summary>
    public override void Generate()
    {
        // Убираем воду от предыдущей генерации, иначе она накопится
        Clear();

        // Переводим долю высоты в мировую координату Y
        float worldLevel = TargetTerrain.transform.position.y + Data.size.y * levelFraction;

        // Записываем уровень в общие настройки: следующие шаги (деревья, трава)
        // читают его через WaterLevel и не сажают растения в воду
        Settings.waterLevel = worldLevel;

        CarveRiver(worldLevel);
        BuildWaterObjects(worldLevel);
    }

    /// <summary>
    /// Удаляет объекты воды. Вырытое в рельефе русло при этом остаётся,
    /// оно записано в карте высот. Чтобы его стереть, нужно заново построить рельеф.
    /// </summary>
    public override void Clear()
    {
        Transform old = transform.Find(WaterName);

        if (old != null)
        {
            DestroyImmediate(old.gameObject);
        }
    }

    /// <summary>
    /// Прорубает русло в карте высот терейна.
    /// Вокруг реки задаётся «потолок» высоты: у русла он на уровне дна, а в сторону
    /// от реки поднимается с уклоном bankSlope. Земля выше потолка срезается до него,
    /// ниже остаётся как есть. Поэтому берег всегда получается пологим, а не обрывом.
    /// </summary>
    /// <param name="worldLevel">Мировая высота поверхности воды.</param>
    private void CarveRiver(float worldLevel)
    {
        TerrainData data = Data;
        int resolution = data.heightmapResolution;
        Vector3 size = data.size;

        // Забираем текущие высоты (значения от 0 до 1, доля от высоты терейна)
        float[,] heights = data.GetHeights(0, 0, resolution, resolution);
        Vector2 noiseOffset = GetNoiseOffset();

        // Переводим метры в доли высоты терейна, потому что карта высот хранит именно их
        float levelNorm = (worldLevel - TargetTerrain.transform.position.y) / size.y;
        float smoothing = bankSmoothing / size.y;
        float slopeNorm = bankSlope / size.y;

        for (int z = 0; z < resolution; z++)
        {
            float worldZ = (float)z / (resolution - 1) * size.z;

            // Положение середины реки и глубина дна зависят только от Z,
            // поэтому считаем их один раз на строку, а не на каждую точку
            float center = GetRiverCenter(worldZ, size, noiseOffset);
            float depth = Mathf.Lerp(riverDepth, fordDepth, GetFordFactor(worldZ, size.z));
            float bed = levelNorm - depth / size.y;

            for (int x = 0; x < resolution; x++)
            {
                float worldX = (float)x / (resolution - 1) * size.x;

                // Расстояние от края русла (внутри русла оно равно нулю)
                float edge = Mathf.Max(0f, Mathf.Abs(worldX - center) - riverHalfWidth);

                // Потолок: дно плюс подъём берега по уклону
                float ceiling = bed + edge * slopeNorm;

                // Потолок выше всей карты: точка далеко от реки, менять нечего
                if (ceiling >= 1f)
                {
                    continue;
                }

                heights[z, x] = SmoothMin(heights[z, x], ceiling, smoothing);
            }
        }

        data.SetHeights(0, 0, heights);
    }

    /// <summary>
    /// Возвращает минимум двух значений со скруглённым перегибом.
    /// Обычный Mathf.Min даёт острый излом там, где значения пересекаются,
    /// а эта версия сглаживает его, поэтому берег не получает острого ребра.
    /// </summary>
    /// <param name="a">Первое значение (исходная высота земли).</param>
    /// <param name="b">Второе значение (высота потолка берега).</param>
    /// <param name="k">Ширина зоны сглаживания в тех же единицах. 0 отключает сглаживание.</param>
    /// <returns>Сглаженный минимум, всегда не больше обычного минимума.</returns>
    private float SmoothMin(float a, float b, float k)
    {
        // Без сглаживания просто берём обычный минимум
        if (k <= 0f)
        {
            return Mathf.Min(a, b);
        }

        // h показывает, какое из значений ближе: 0 это целиком b, 1 это целиком a
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);

        // Смешиваем значения по h и вычитаем «горб», чтобы результат
        // плавно уходил под оба значения в зоне пересечения
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    /// <summary>
    /// Возвращает положение середины реки по оси X для заданной точки вдоль реки.
    /// Река идёт вдоль оси Z, а шум смещает её влево и вправо, из-за чего она петляет.
    /// </summary>
    /// <param name="worldZ">Расстояние от края терейна вдоль реки, в метрах.</param>
    /// <param name="size">Размер терейна в метрах.</param>
    /// <param name="noiseOffset">Смещение шума, зависящее от сида.</param>
    /// <returns>Координата X середины реки в метрах от края терейна.</returns>
    private float GetRiverCenter(float worldZ, Vector3 size, Vector2 noiseOffset)
    {
        // Шум Перлина даёт значения около 0.5, поэтому вычитаем 0.5 и получаем отклонение в обе стороны
        float noise = GetNoise(0f, worldZ, meanderScale, noiseOffset);
        return size.x * (0.5f + (noise - 0.5f) * 2f * meander);
    }

    /// <summary>
    /// Показывает, насколько точка находится в зоне брода.
    /// </summary>
    /// <param name="worldZ">Расстояние от края терейна вдоль реки, в метрах.</param>
    /// <param name="sizeZ">Длина терейна вдоль реки, в метрах.</param>
    /// <returns>1 в центре брода, плавно спадает до 0 за его пределами.</returns>
    private float GetFordFactor(float worldZ, float sizeZ)
    {
        float distance = Mathf.Abs(worldZ - fordPosition * sizeZ);

        // До половины длины брода значение равно 1, потом плавно падает до 0
        float t = 1f - Mathf.InverseLerp(fordLength * 0.5f, fordLength, distance);
        return Mathf.SmoothStep(0f, 1f, t);
    }

    /// <summary>
    /// Создаёт объекты воды. Плоскость делится на три куска вдоль реки:
    /// до брода, сам брод и после него. Кусок над бродом исключается из NavMesh,
    /// чтобы там можно было ходить по дну, а два остальных остаются непроходимыми.
    /// Для глаза это одна вода: у всех кусков одна высота и один материал.
    /// </summary>
    /// <param name="worldLevel">Мировая высота поверхности воды.</param>
    private void BuildWaterObjects(float worldLevel)
    {
        Transform container = new GameObject(WaterName).transform;
        container.SetParent(transform, false);

        Vector3 size = Data.size;

        // Границы брода вдоль оси Z, обрезанные по размеру терейна
        float fordZ = fordPosition * size.z;
        float fordStart = Mathf.Clamp(fordZ - fordLength * 0.5f, 0f, size.z);
        float fordEnd = Mathf.Clamp(fordZ + fordLength * 0.5f, 0f, size.z);

        CreateSurfacePiece(container, "Water Before Ford", 0f, fordStart, worldLevel, true);
        CreateSurfacePiece(container, "Water Ford", fordStart, fordEnd, worldLevel, false);
        CreateSurfacePiece(container, "Water After Ford", fordEnd, size.z, worldLevel, true);
    }

    /// <summary>
    /// Создаёт один кусок плоскости воды на всю ширину терейна.
    /// </summary>
    /// <param name="container">Родитель для созданного объекта.</param>
    /// <param name="pieceName">Имя объекта на сцене.</param>
    /// <param name="zStart">Начало куска вдоль оси Z, в метрах от края терейна.</param>
    /// <param name="zEnd">Конец куска вдоль оси Z, в метрах от края терейна.</param>
    /// <param name="worldLevel">Мировая высота поверхности воды.</param>
    /// <param name="blocksNavMesh">true: по куску нельзя ходить. false: кусок игнорируется при сборке NavMesh.</param>
    private void CreateSurfacePiece(
        Transform container,
        string pieceName,
        float zStart,
        float zEnd,
        float worldLevel,
        bool blocksNavMesh)
    {
        float length = zEnd - zStart;

        // Пустой кусок (например, брод у самого края терейна) создавать незачем
        if (length < 0.01f)
        {
            return;
        }

        Vector3 size = Data.size;
        Vector3 origin = TargetTerrain.transform.position;

        // Встроенная плоскость Plane имеет размер 10x10 метров при Scale 1,
        // поэтому масштаб считается как нужный размер, делённый на 10
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Plane);
        piece.name = pieceName;
        piece.layer = LayerMask.NameToLayer("Water");
        piece.transform.SetParent(container, false);
        piece.transform.position = new Vector3(
            origin.x + size.x * 0.5f,
            worldLevel,
            origin.z + zStart + length * 0.5f);
        piece.transform.localScale = new Vector3(size.x / 10f, 1f, length / 10f);

        if (waterMaterial != null)
        {
            piece.GetComponent<Renderer>().sharedMaterial = waterMaterial;
        }

        NavMeshModifier modifier = piece.AddComponent<NavMeshModifier>();

        if (blocksNavMesh)
        {
            // Вода глубокая: помечаем кусок как непроходимую зону
            modifier.overrideArea = true;
            modifier.area = NavMesh.GetAreaFromName("Not Walkable");
        }
        else
        {
            // Брод: кусок вообще не участвует в NavMesh, остаётся только дно терейна
            modifier.ignoreFromBuild = true;
        }
    }
}
