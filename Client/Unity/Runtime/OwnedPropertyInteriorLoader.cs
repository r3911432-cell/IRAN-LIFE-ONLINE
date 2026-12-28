using System;
using System.Threading.Tasks;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    [Serializable]
    public sealed class PropertyInteriorPrefabEntry
    {
        public string propertyId;
        public GameObject prefab;
    }

    /// <summary>
    /// Loads the assigned full 3D interior prefab after a server-authorized home
    /// entry and teleports the local character to the server-provided interior/
    /// exterior position. Interiors are client-rendered; ownership and transitions
    /// are checked by the dedicated server.
    /// </summary>
    public sealed class OwnedPropertyInteriorLoader : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private Transform playerRoot;
        [SerializeField] private LocalPlayerNetworkSync networkSync;
        [SerializeField] private MobileThirdPersonController playerMovement;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Transform interiorParent;
        [SerializeField] private PropertyInteriorPrefabEntry[] interiorPrefabs =
            Array.Empty<PropertyInteriorPrefabEntry>();

        private GameObject loadedInterior;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            if (networkSync == null)
            {
                networkSync = FindObjectOfType<LocalPlayerNetworkSync>();
            }

            if (playerRoot == null && networkSync != null)
            {
                playerRoot = networkSync.transform;
            }

            if (playerMovement == null && playerRoot != null)
            {
                playerMovement = playerRoot.GetComponent<MobileThirdPersonController>();
            }

            if (characterController == null && playerRoot != null)
            {
                characterController = playerRoot.GetComponent<CharacterController>();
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

            if (loadedInterior != null)
            {
                Destroy(loadedInterior);
                loadedInterior = null;
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null || message.type != "propertyTransition")
            {
                return;
            }

            if (message.action == "enter")
            {
                EnterInterior(message);
            }
            else if (message.action == "exit")
            {
                ExitInterior(message);
            }
        }

        private void EnterInterior(ServerMessageDto message)
        {
            if (playerRoot == null || networkSync == null)
            {
                Debug.LogError(
                    "OwnedPropertyInteriorLoader needs the local player root and LocalPlayerNetworkSync before entering a home.",
                    this);
                if (client != null && client.IsConnected)
                {
                    _ = ExitAfterMissingPrefabAsync();
                }
                return;
            }

            var entry = FindEntry(message.propertyId);
            if (entry == null || entry.prefab == null)
            {
                Debug.LogError(
                    "Assign a complete 3D interior prefab for property ID " +
                    message.propertyId + " in OwnedPropertyInteriorLoader.",
                    this);

                if (client != null && client.IsConnected)
                {
                    _ = ExitAfterMissingPrefabAsync();
                }

                return;
            }

            if (loadedInterior != null)
            {
                Destroy(loadedInterior);
                loadedInterior = null;
            }

            loadedInterior = Instantiate(
                entry.prefab,
                Vector3.zero,
                Quaternion.identity,
                interiorParent);

            TeleportLocalPlayer(message);
        }

        private async Task ExitAfterMissingPrefabAsync()
        {
            // The server rate-limits economy actions. Wait beyond that window
            // before sending the automatic exit request.
            await Task.Delay(800);
            if (client == null || !client.IsConnected)
            {
                return;
            }

            try
            {
                await client.ExitCurrentPropertyAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not leave a home without an assigned interior prefab: " + exception.Message, this);
            }
        }

        private void ExitInterior(ServerMessageDto message)
        {
            if (loadedInterior != null)
            {
                Destroy(loadedInterior);
                loadedInterior = null;
            }

            TeleportLocalPlayer(message);
        }

        private void TeleportLocalPlayer(ServerMessageDto message)
        {
            if (playerRoot == null)
            {
                Debug.LogError(
                    "OwnedPropertyInteriorLoader requires the local player root.",
                    this);
                return;
            }

            var movementWasEnabled = playerMovement != null && playerMovement.enabled;
            var controllerWasEnabled = characterController != null && characterController.enabled;

            if (playerMovement != null)
            {
                playerMovement.enabled = false;
            }

            if (characterController != null)
            {
                characterController.enabled = false;
            }

            playerRoot.SetPositionAndRotation(
                new Vector3(message.x, message.y, message.z),
                Quaternion.Euler(0f, message.heading, 0f));

            if (characterController != null)
            {
                characterController.enabled = controllerWasEnabled;
            }

            if (playerMovement != null)
            {
                playerMovement.enabled = movementWasEnabled;
            }

            if (networkSync != null)
            {
                networkSync.SetArea(message.worldId, message.interiorId);
            }
        }

        private PropertyInteriorPrefabEntry FindEntry(string propertyId)
        {
            if (string.IsNullOrWhiteSpace(propertyId) || interiorPrefabs == null)
            {
                return null;
            }

            foreach (var entry in interiorPrefabs)
            {
                if (entry != null &&
                    string.Equals(entry.propertyId, propertyId, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }

            return null;
        }
    }
}
