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
            // Disables the player to set their spawn then re-enables them
            // Something disrupts them if they aren't disabled, which prevents them from respawning
            other.gameObject.SetActive(false);
            other.transform.position = respawnPos;
            other.gameObject.SetActive(true);
        }
    }
}
