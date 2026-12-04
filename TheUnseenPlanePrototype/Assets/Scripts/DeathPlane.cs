using UnityEngine;

public class DeathPlane : MonoBehaviour
{
    [SerializeField] private Vector3 respawnPos;
    [SerializeField] private GameObject player;

    private void OnTriggerEnter(Collider other)
    {
        // Respawns the player at the given point only if they enter this object
        if(other.gameObject == player)
        {
            Debug.Log(respawnPos);
            other.transform.position = respawnPos;
        }
    }
}
