using Unity.Netcode;
using UnityEngine;

public class GameManager : NetworkBehaviour
{
    [SerializeField] GameObject ballPrefab;
    [SerializeField] int ballCount = 10;
    [SerializeField] float spawnRadius = 15f;

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;

        SpawnBalls();
    }

    void SpawnBalls()
    {
        for (int i = 0; i < ballCount; i++)
        {
            Vector2 circle = Random.insideUnitCircle * spawnRadius;
            Vector3 spawnPos = new Vector3(circle.x, 1f, circle.y);

            GameObject ball = Instantiate(ballPrefab, spawnPos, Quaternion.identity);
            ball.GetComponent<NetworkObject>().Spawn();
        }
    }
}
