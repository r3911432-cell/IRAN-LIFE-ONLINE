using System;
using System.Threading.Tasks;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Sends the transform of an owned, locally driven car to the game server.
    /// The server relays it to other clients after basic bounds/rate/speed checks.
    /// This is prototype client-reported movement, not authoritative physics.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OwnedVehicleNetworkSync : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float sendInterval = 0.1f;

        private IranLifeOnlineClient client;
        private PrototypeVehicleController vehicle;
        private string vehicleNetworkId;
        private float nextSendAt;
        private bool sendPending;

        public string VehicleNetworkId => vehicleNetworkId;

        public void Initialize(
            IranLifeOnlineClient networkClient,
            PrototypeVehicleController vehicleController,
            string networkId)
        {
            client = networkClient;
            vehicle = vehicleController;
            vehicleNetworkId = networkId;
            nextSendAt = 0f;
            sendPending = false;
        }

        private void Update()
        {
            if (client == null || vehicle == null ||
                !client.IsConnected || !vehicle.HasDriver ||
                string.IsNullOrWhiteSpace(vehicleNetworkId) ||
                sendPending || Time.unscaledTime < nextSendAt)
            {
                return;
            }

            nextSendAt = Time.unscaledTime + Mathf.Max(0.05f, sendInterval);
            _ = SendCurrentTransformAsync();
        }

        private async Task SendCurrentTransformAsync()
        {
            if (sendPending || vehicle == null || client == null)
            {
                return;
            }

            sendPending = true;
            try
            {
                var position = vehicle.transform.position;
                await client.SendVehiclePositionAsync(
                    vehicleNetworkId,
                    position.x,
                    position.y,
                    position.z,
                    vehicle.transform.eulerAngles.y,
                    vehicle.SpeedKph);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Vehicle position update failed: " + exception.Message, this);
            }
            finally
            {
                sendPending = false;
            }
        }
    }
}
