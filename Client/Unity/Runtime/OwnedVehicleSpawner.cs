using System;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    [Serializable]
    public sealed class OwnedVehiclePrefabEntry
    {
        public string vehicleId;
        public PrototypeVehicleController prefab;
    }

    /// <summary>
    /// Instantiates the player's selected owned vehicle after server authorization.
    /// Assign complete original or properly licensed 3D vehicle prefabs in the Inspector.
    /// The spawned vehicle remains local-only until vehicle replication is implemented.
    /// </summary>
    public sealed class OwnedVehicleSpawner : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private OwnedVehiclePrefabEntry[] vehiclePrefabs =
            Array.Empty<OwnedVehiclePrefabEntry>();
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private bool replacePreviousVehicle = true;

        private PrototypeVehicleController spawnedVehicle;

        public PrototypeVehicleController SpawnedVehicle => spawnedVehicle;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null || message.type != "vehicleSpawnAuthorized")
            {
                return;
            }

            var entry = FindPrefab(message.vehicleId);
            if (entry == null || entry.prefab == null)
            {
                Debug.LogWarning(
                    "No full 3D vehicle prefab is assigned for owned vehicle ID: " +
                    message.vehicleId);
                return;
            }

            if (spawnedVehicle != null && spawnedVehicle.HasDriver)
            {
                Debug.LogWarning("Exit your current vehicle before collecting another owned car.");
                return;
            }

            if (replacePreviousVehicle && spawnedVehicle != null)
            {
                Destroy(spawnedVehicle.gameObject);
                spawnedVehicle = null;
            }

            var position = spawnPoint != null
                ? spawnPoint.position
                : new Vector3(message.spawnX, message.spawnY, message.spawnZ);
            var rotation = spawnPoint != null
                ? spawnPoint.rotation
                : Quaternion.Euler(0f, message.heading, 0f);

            spawnedVehicle = Instantiate(entry.prefab, position, rotation);
            spawnedVehicle.gameObject.name = "Owned Vehicle - " + message.vehicleId;
        }

        private OwnedVehiclePrefabEntry FindPrefab(string vehicleId)
        {
            if (string.IsNullOrWhiteSpace(vehicleId) || vehiclePrefabs == null)
            {
                return null;
            }

            foreach (var entry in vehiclePrefabs)
            {
                if (entry != null &&
                    string.Equals(entry.vehicleId, vehicleId, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }

            return null;
        }
    }
}
