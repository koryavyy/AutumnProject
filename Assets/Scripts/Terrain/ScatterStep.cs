using UnityEngine;
using UnityEngine.Serialization;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Общая логика расстановки объектов по терейну: сетка точек с небольшим случайным
/// смещением, фильтр шумом (рощи и поляны), проверка берега и склона, случайный поворот
/// и размер. Наследники задают только имя контейнера, в который складываются объекты.
/// </summary>
public abstract class ScatterStep : TerrainStep
{
    [Tooltip("Префаб, который ставится в каждую подходящую точку.")]
    [SerializeField, FormerlySerializedAs("treePrefab")] private GameObject prefab;

    [Tooltip("Расстояние между точками сетки в метрах. Меньше значит гуще.")]
    [SerializeField] private float spacing = 6f;

    [Tooltip("Случайное смещение точки от узла сетки в метрах. Не ставь больше половины spacing.")]
    [SerializeField] private float jitter = 2.5f;

    [Tooltip("Размер пятен шума, которые задают рощи и поляны, в метрах.")]
    [SerializeField] private float noiseScale = 40f;

    [Tooltip("Доля карты, где растут объекты: 0 ничего, 1 везде. 0.4-0.6 даёт рощи и просветы.")]
    [SerializeField, Range(0f, 1f)] private float density = 0.5f;

    [Tooltip("Диапазон случайного размера объекта (минимум и максимум множителя).")]
    [SerializeField] private Vector2 scaleRange = new Vector2(0.8f, 1.3f);

    /// <summary>Имя контейнера в Hierarchy, куда складываются созданные объекты.</summary>
    protected abstract string ContainerName { get; }

    /// <summary>
    /// Удаляет старый контейнер, создаёт новый и расставляет объекты по сетке.
    /// </summary>
    public override void Generate()
    {
        Clear();

        Transform container = new GameObject(ContainerName).transform;
        container.SetParent(transform, false);

        System.Random random = new System.Random(Seed);
        Vector2 noiseOffset = GetNoiseOffset();
        Vector3 size = Data.size;

        for (float x = 0f; x < size.x; x += spacing)
        {
            for (float z = 0f; z < size.z; z += spacing)
            {
                float nx = (x + RandomOffset(random)) / size.x;
                float nz = (z + RandomOffset(random)) / size.z;

                if (!IsGoodSpot(nx, nz, size, noiseOffset))
                {
                    continue;
                }

                PlaceInstance(nx, nz, container, random);
            }
        }
    }

    /// <summary>
    /// Удаляет контейнер со всеми созданными объектами этого шага.
    /// </summary>
    public override void Clear()
    {
        Transform old = transform.Find(ContainerName);

        if (old != null)
        {
            DestroyImmediate(old.gameObject);
        }
    }

    /// <summary>
    /// Возвращает контейнер со сгенерированными объектами этого шага.
    /// Нужен другим шагам, которым надо знать, где стоят расставленные объекты
    /// (например, траве, чтобы не расти под камнями).
    /// </summary>
    /// <returns>Объект-контейнер или null, если расстановка ещё не запускалась.</returns>
    public Transform GetContainer()
    {
        return transform.Find(ContainerName);
    }

    /// <summary>
    /// Случайное смещение точки сетки в метрах, от -jitter до +jitter.
    /// </summary>
    /// <param name="random">Генератор случайных чисел шага.</param>
    /// <returns>Смещение в метрах.</returns>
    private float RandomOffset(System.Random random)
    {
        return (float)(random.NextDouble() * 2.0 - 1.0) * jitter;
    }

    /// <summary>
    /// Решает, ставить ли объект в точке: шум рощи, берег и склон.
    /// </summary>
    /// <param name="nx">Позиция по оси X вдоль терейна, от 0 до 1.</param>
    /// <param name="nz">Позиция по оси Z вдоль терейна, от 0 до 1.</param>
    /// <param name="size">Размер терейна в метрах.</param>
    /// <param name="noiseOffset">Смещение шума, зависящее от сида.</param>
    /// <returns>true, если объект здесь подходит.</returns>
    private bool IsGoodSpot(float nx, float nz, Vector3 size, Vector2 noiseOffset)
    {
        if (nx < 0f || nz < 0f || nx > 1f || nz > 1f)
        {
            return false;
        }

        // Шум меньше порога означает поляну: здесь ничего не ставим
        float noise = GetNoise(nx * size.x, nz * size.z, noiseScale, noiseOffset);

        if (noise < 1f - density)
        {
            return false;
        }

        return IsLand(nx, nz);
    }

    /// <summary>
    /// Создаёт объект в точке с случайным поворотом и размером.
    /// </summary>
    /// <param name="nx">Позиция по оси X вдоль терейна, от 0 до 1.</param>
    /// <param name="nz">Позиция по оси Z вдоль терейна, от 0 до 1.</param>
    /// <param name="container">Родитель для созданного объекта.</param>
    /// <param name="random">Генератор случайных чисел шага.</param>
    private void PlaceInstance(float nx, float nz, Transform container, System.Random random)
    {
        Quaternion rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
        float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)random.NextDouble());

        GameObject instance = CreateInstance();

        // Префаб не назначен или это объект со сцены, а не ассет: создавать нечего
        if (instance == null)
        {
            Debug.LogError(name + ": в поле Prefab лежит не префаб из папки Assets.", this);
            return;
        }

        instance.transform.SetPositionAndRotation(GetWorldPoint(nx, nz), rotation);
        instance.transform.localScale = Vector3.one * scale;
        instance.transform.SetParent(container, true);
    }

    /// <summary>
    /// Создаёт экземпляр префаба. В редакторе используется связь с ассетом,
    /// чтобы в сцене оставался префаб, а не обычная копия.
    /// </summary>
    /// <returns>Новый экземпляр или null, если префаб не задан.</returns>
    private GameObject CreateInstance()
    {
        if (prefab == null)
        {
            return null;
        }

#if UNITY_EDITOR
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
#else
        return Instantiate(prefab);
#endif
    }
}
