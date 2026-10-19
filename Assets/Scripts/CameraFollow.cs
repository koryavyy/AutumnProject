using UnityEngine;

/// <summary>
/// Камера, которая следует за целью и вращается вокруг неё по горизонтали.
/// Вращение: зажатая средняя кнопка мыши с движением мыши влево-вправо или стрелки.
/// Угол наклона фиксирован. Рассчитана на ортографический режим: в нём расстояние
/// до камеры не меняет размер картинки, поэтому камеру можно уносить далеко от цели,
/// чтобы деревья и холмы не попадали в плоскость отсечения и не резались.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    /// <summary>Номер средней кнопки мыши (0 левая, 1 правая, 2 средняя).</summary>
    private const int MiddleMouseButton = 2;

    [Tooltip("Объект, за которым следует камера. Обычно игрок.")]
    [SerializeField] private Transform target;

    [Tooltip("Расстояние от камеры до цели в метрах. В ортографическом режиме на размер картинки не влияет, поэтому ставь побольше: 60-80, чтобы камера была над деревьями и холмами.")]
    [SerializeField] private float distance = 60f;

    [Tooltip("Угол наклона камеры вниз в градусах. Фиксированный.")]
    [SerializeField] private float pitch = 50f;

    [Tooltip("На сколько метров выше позиции цели камера смотрит. Нужно, чтобы смотреть на корпус, а не в ноги.")]
    [SerializeField] private float lookHeight = 1f;

    [Tooltip("Плавность следования за целью в секундах. 0 даёт жёсткое следование, 0.1-0.2 мягкое.")]
    [SerializeField] private float followSmoothTime = 0.1f;

    [Tooltip("Чувствительность вращения мышью в градусах на единицу смещения мыши.")]
    [SerializeField] private float mouseSensitivity = 3f;

    [Tooltip("Скорость вращения стрелками в градусах в секунду.")]
    [SerializeField] private float arrowRotateSpeed = 120f;

    [Header("Clipping")]
    [Tooltip("Ближняя плоскость отсечения в метрах: всё, что ближе к камере, не рисуется. Держи небольшой, камера и так далеко.")]
    [SerializeField] private float nearClip = 1f;

    [Tooltip("Запас дальней плоскости отсечения в метрах сверх расстояния до цели. Должен покрывать видимую местность за целью.")]
    [SerializeField] private float farClipMargin = 200f;

    private Camera cam;

    /// <summary>Текущий поворот вокруг вертикальной оси в градусах.</summary>
    private float yaw;

    /// <summary>Точка, на которую смотрит камера. Плавно догоняет цель.</summary>
    private Vector3 focusPoint;

    /// <summary>Рабочая переменная для SmoothDamp: текущая скорость точки фокуса.</summary>
    private Vector3 focusVelocity;

    /// <summary>
    /// Запоминает компоненты и начальное положение фокуса.
    /// </summary>
    private void Start()
    {
        cam = GetComponent<Camera>();
        yaw = transform.eulerAngles.y;

        if (target != null)
        {
            focusPoint = GetTargetFocus();
        }
    }

    /// <summary>
    /// Выполняется после всех Update в кадре: персонаж сначала двигается, а потом
    /// камера берёт его новую позицию. В обычном Update камера иногда считала бы
    /// позицию до сдвига, и картинка слегка дёргалась бы.
    /// </summary>
    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        yaw += ReadMouseRotation() + ReadArrowRotation();

        UpdateFocusPoint();
        ApplyClipPlanes();
        ApplyCameraTransform();
    }

    /// <summary>
    /// Возвращает точку, на которую должна смотреть камера: цель плюс lookHeight по высоте.
    /// </summary>
    /// <returns>Точка в мировых координатах.</returns>
    private Vector3 GetTargetFocus()
    {
        return target.position + Vector3.up * lookHeight;
    }

    /// <summary>
    /// Пока зажата средняя кнопка мыши, смещение мыши по X крутит камеру.
    /// Множитель deltaTime не нужен: смещение зависит от скорости руки, а не от времени.
    /// </summary>
    /// <returns>На сколько градусов повернуть камеру в этом кадре.</returns>
    private float ReadMouseRotation()
    {
        if (!Input.GetMouseButton(MiddleMouseButton))
        {
            return 0f;
        }

        return Input.GetAxis("Mouse X") * mouseSensitivity;
    }

    /// <summary>
    /// Стрелки влево и вправо вращают камеру с постоянной скоростью.
    /// </summary>
    /// <returns>На сколько градусов повернуть камеру в этом кадре.</returns>
    private float ReadArrowRotation()
    {
        float direction = 0f;

        if (Input.GetKey(KeyCode.RightArrow))
        {
            direction += 1f;
        }

        if (Input.GetKey(KeyCode.LeftArrow))
        {
            direction -= 1f;
        }

        return direction * arrowRotateSpeed * Time.deltaTime;
    }

    /// <summary>
    /// Плавно подтягивает точку фокуса к цели.
    /// </summary>
    private void UpdateFocusPoint()
    {
        focusPoint = Vector3.SmoothDamp(
            focusPoint,
            GetTargetFocus(),
            ref focusVelocity,
            followSmoothTime);
    }

    /// <summary>
    /// Выставляет плоскости отсечения так, чтобы цель и местность за ней оставались
    /// в зоне видимости при любом расстоянии до камеры.
    /// </summary>
    private void ApplyClipPlanes()
    {
        cam.nearClipPlane = nearClip;
        cam.farClipPlane = distance + farClipMargin;
    }

    /// <summary>
    /// Ставит камеру на сферу вокруг точки фокуса и поворачивает её к этой точке.
    /// Направление «вперёд» после поворота умножается на расстояние и вычитается из фокуса:
    /// камера отодвигается назад от точки, на которую смотрит, поэтому отдельный LookAt не нужен.
    /// </summary>
    private void ApplyCameraTransform()
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        transform.rotation = rotation;
        transform.position = focusPoint - rotation * Vector3.forward * distance;
    }
}