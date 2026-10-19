using UnityEngine;

/// <summary>
/// Запускает все шаги генерации окружения одной кнопкой.
/// Создаёт общие настройки (сид, уровень воды), передаёт их каждому шагу по порядку
/// и вызывает Generate. Порядок в массиве Steps важен: рельеф первым, вода сразу за ним,
/// растительность и трава в конце.
/// </summary>
public class EnvironmentGenerator : MonoBehaviour
{
    [Tooltip("Общий сид генерации. Тот же сид и те же настройки дают ту же карту.")]
    [SerializeField] private int seed = 1;

    [Tooltip("Запасной уровень воды, пока водный шаг не записал свой. Обычно не нужен: вода сама задаёт уровень.")]
    [SerializeField] private float waterLevel = 5f;

    [Tooltip("Шаги генерации в порядке запуска: рельеф, вода, песок, деревья, кусты, камни, трава.")]
    [SerializeField] private EnvironmentStep[] steps;

    /// <summary>
    /// Запускает все шаги по порядку. Вызывается из меню компонента (Generate All).
    /// </summary>
    [ContextMenu("Generate All")]
    public void GenerateAll()
    {
        EnvironmentSettings settings = new EnvironmentSettings
        {
            seed = seed,
            waterLevel = waterLevel
        };

        foreach (EnvironmentStep step in steps)
        {
            if (step == null)
            {
                continue;
            }

            step.Configure(settings);
            step.Generate();
        }
    }

    /// <summary>
    /// Убирает результаты всех шагов. Рельеф при этом не очищается: у него нет Clear.
    /// </summary>
    [ContextMenu("Clear All")]
    public void ClearAll()
    {
        foreach (EnvironmentStep step in steps)
        {
            if (step == null)
            {
                continue;
            }

            step.Clear();
        }
    }
}
