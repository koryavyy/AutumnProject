using UnityEngine;

public class PlayerMovement : MonoBehaviour
{

    [SerializeField] private float speed = 5f;

    void Start()
    {
        
    }
    void Update()
    {
        float x = Input.GetAxis("Horizontal");   
        float z = Input.GetAxis("Vertical");

        Vector3 direction = new Vector3(x, 0f, z);

        if (direction.magnitude > 1f)
        {
            direction.Normalize();
        }

        transform.position += direction * speed * Time.deltaTime;
    }
}
