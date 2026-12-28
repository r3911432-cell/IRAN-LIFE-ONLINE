using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Creates a modest local spotlight and follows the server-persisted flashlight
    /// toggle from the player's bag. The light is visual-only and is not a weapon.
    /// Attach to the local player root.
    /// </summary>
    public sealed class PlayerFlashlightController : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private Light flashlight;
        [SerializeField] private Transform lightAnchor;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            if (lightAnchor == null)
            {
                lightAnchor = transform;
            }

            if (flashlight == null)
            {
                var lightObject = new GameObject("Player_Flashlight_Spot");
                lightObject.transform.SetParent(lightAnchor, false);
                lightObject.transform.localPosition = new Vector3(0f, 1.35f, 0.2f);
                lightObject.transform.localRotation = Quaternion.identity;

                flashlight = lightObject.AddComponent<Light>();
                flashlight.type = LightType.Spot;
                flashlight.range = 18f;
                flashlight.spotAngle = 55f;
                flashlight.intensity = 1.4f;
                flashlight.shadows = LightShadows.None;
            }

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                ApplyState(client.CurrentInventory);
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
            if (message != null &&
                message.type == "inventoryState" &&
                message.inventory != null)
            {
                ApplyState(message.inventory);
            }
        }

        private void ApplyState(InventoryStateDto state)
        {
            if (flashlight != null)
            {
                flashlight.enabled = state != null && state.flashlightEnabled;
            }
        }
    }
}
