using UnityEngine;

public class EndlessRollingObject : MonoBehaviour
{
    [SerializeField] private float speed = 5f;
    [SerializeField] private float resetZ = -20f;
    [SerializeField] private float spawnZ = 20f;

    private void Update()
    {
        // Move toward the player
        transform.position += Vector3.back * speed * Time.deltaTime;

        // Once behind the camera/player, teleport back
        if (transform.position.z <= resetZ)
        {
            Vector3 position = transform.position;
            position.z = spawnZ;
            transform.position = position;
        }
    }
}