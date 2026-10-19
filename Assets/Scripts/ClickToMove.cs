using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Движение персонажа по клику правой кнопкой мыши, как в Доте: персонаж сам
/// поворачивается к цели и идёт к ней по NavMesh. Пока он не довернулся,
/// скорость снижена: чем больше угол до цели, тем медленнее он идёт.
/// Встроенный поворот NavMeshAgent отключён, поворотом управляет этот скрипт.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class ClickToMove : MonoBehaviour
{
    /// <summary>Номер правой кнопки мыши (0 левая, 1 правая, 2 средняя).</summary>
    private const int RightMouseButton = 1;

    [Tooltip("Слои, по которым можно кликать, чтобы задать цель. Обычно только земля.")]
    [SerializeField] private LayerMask groundMask = ~0;

    [Tooltip("Скорость поворота персонажа в градусах в секунду.")]
    [SerializeField] private float turnSpeed = 360f;

    [Tooltip("Угол до цели в градусах, при котором персонаж стоит на месте и только поворачивается. Чем меньше угол, тем быстрее он идёт.")]
    [SerializeField] private float maxMoveAngle = 90f;

    private NavMeshAgent agent;
    private Camera cam;

    /// <summary>Скорость агента, заданная в инспекторе. К ней возвращаемся после остановки.</summary>
    private float baseSpeed;

    /// <summary>true, пока у персонажа есть цель, к которой он идёт.</summary>
    private bool hasTarget;

    /// <summary>
    /// Запоминает компоненты и отключает встроенный поворот агента.
    /// Вызывается один раз при создании объекта.
    /// </summary>
    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;
        baseSpeed = agent.speed;
        cam = Camera.main;
    }

    /// <summary>
    /// Каждый кадр: принимает клик, проверяет прибытие, поворачивает персонажа
    /// и подстраивает скорость под угол поворота.
    /// </summary>
    private void Update()
    {
        if (Input.GetMouseButtonDown(RightMouseButton) && TryGetGroundPoint(out Vector3 point))
        {
            SetTarget(point);
        }

        // Путь после клика считается не мгновенно: пока он не готов, steeringTarget устарел
        if (!hasTarget || agent.pathPending)
        {
            return;
        }

        if (HasArrived())
        {
            StopMoving();
            return;
        }

        Vector3 direction = GetFlatDirectionToNextPoint();

        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        float remainingAngle = RotateTowards(direction);
        SetSpeedByAngle(remainingAngle);
    }

    /// <summary>
    /// Пускает луч из камеры через позицию курсора и ищет точку на земле.
    /// </summary>
    /// <param name="point">Точка попадания в мировых координатах, если луч попал в землю.</param>
    /// <returns>true, если луч попал в слой из groundMask.</returns>
    private bool TryGetGroundPoint(out Vector3 point)
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        bool hitGround = Physics.Raycast(ray, out RaycastHit hit, 200f, groundMask);
        point = hit.point;
        return hitGround;
    }

    /// <summary>
    /// Задаёт цель движения. Если точка клика лежит вне NavMesh (например, в буфере
    /// за границей игровой области), берётся ближайшая доступная точка,
    /// и персонаж идёт к границе.
    /// </summary>
    /// <param name="point">Точка клика в мировых координатах.</param>
    private void SetTarget(Vector3 point)
    {
        NavMeshHit navHit;

        // Ищем ближайшую точку на NavMesh в радиусе 100 метров
        if (NavMesh.SamplePosition(point, out navHit, 100f, NavMesh.AllAreas))
        {
            point = navHit.position;
        }

        agent.SetDestination(point);

        // Агент пока стоит: сначала персонаж довернётся, потом SetSpeedByAngle отпустит его
        agent.isStopped = true;
        hasTarget = true;
    }

    /// <summary>
    /// Проверяет, дошёл ли персонаж до цели.
    /// </summary>
    /// <returns>true, если оставшееся расстояние не больше остановочной дистанции агента.</returns>
    private bool HasArrived()
    {
        return agent.remainingDistance <= agent.stoppingDistance;
    }

    /// <summary>
    /// Завершает движение: сбрасывает цель и возвращает исходную скорость,
    /// иначе следующий маршрут начался бы с урезанной скоростью.
    /// </summary>
    private void StopMoving()
    {
        hasTarget = false;
        agent.speed = baseSpeed;
    }

    /// <summary>
    /// Возвращает горизонтальное направление к следующей точке маршрута.
    /// Если путь прямой, это сама цель, если есть обход, то первая точка излома.
    /// </summary>
    /// <returns>Вектор направления без вертикальной составляющей.</returns>
    private Vector3 GetFlatDirectionToNextPoint()
    {
        Vector3 direction = agent.steeringTarget - transform.position;

        // Обнуляем высоту, чтобы персонаж поворачивался только вокруг вертикальной оси
        direction.y = 0f;
        return direction;
    }

    /// <summary>
    /// Поворачивает персонажа к направлению, не быстрее turnSpeed градусов в секунду.
    /// Угол считается вокруг вертикальной оси по кратчайшей дуге.
    /// </summary>
    /// <param name="direction">Горизонтальное направление, в которое надо смотреть.</param>
    /// <returns>Сколько градусов осталось довернуть после этого шага.</returns>
    private float RotateTowards(Vector3 direction)
    {
        // В Unity нулевой угол это взгляд вдоль оси Z, поэтому аргументы Atan2 идут в порядке x, z
        float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        // MoveTowardsAngle сам переходит через границу 0/360 и выбирает короткую сторону
        float newYaw = Mathf.MoveTowardsAngle(
            transform.eulerAngles.y,
            targetYaw,
            turnSpeed * Time.deltaTime);

        transform.rotation = Quaternion.Euler(0f, newYaw, 0f);
        return Mathf.Abs(Mathf.DeltaAngle(newYaw, targetYaw));
    }

    /// <summary>
    /// Подстраивает скорость под угол до цели: смотрит на цель, значит идёт на полной скорости,
    /// цель сбоку или сзади, значит стоит и поворачивается.
    /// </summary>
    /// <param name="angle">Оставшийся угол до цели в градусах.</param>
    private void SetSpeedByAngle(float angle)
    {
        float factor = 1f - Mathf.Clamp01(angle / maxMoveAngle);

        agent.isStopped = factor <= 0f;
        agent.speed = baseSpeed * factor;
    }
}