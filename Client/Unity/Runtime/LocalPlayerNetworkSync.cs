using System;
using System.Threading.Tasks;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Sends the local player's Transform to the server at a controlled rate.
    /// Attach this to the local player root after the movement controller.
    /// </summary>
    public sealed class LocalPlayerNetworkSync : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private Transform playerRoot;
        [SerializeField, Range(1f, 15f)] private float updatesPerSecond = 10f;
        [SerializeField] private float positionThreshold = 0.025f;
        [SerializeField] private float headingThresholdDegrees = 0.5f;
        [SerializeField] private string worldId = "main";
        [SerializeField] private string interiorId = "outdoor";

        private Vector3 lastSentPosition;
        private float lastSentHeading;
        private float nextSendTime;
        private bool hasSentInitialState;
        private bool sendInProgress;

        private void OnEnable()
        {
            if (client != null)
            {
                client.Connected += HandleConnected;
            }
        }

        private void OnDisable()
        {
            if (client != null)
            {
                client.Connected -= HandleConnected;
            }
        }

        private void HandleConnected()
        {
            hasSentInitialState = false;
            nextSendTime = 0f;
        }

        public void SetArea(string newWorldId, string newInteriorId)
        {
            worldId = string.IsNullOrWhiteSpace(newWorldId) ? "main" : newWorldId;
            interiorId = string.IsNullOrWhiteSpace(newInteriorId) ? "outdoor" : newInteriorId;
            hasSentInitialState = false;
            nextSendTime = 0f;
        }

        private async void Update()
        {
            if (client == null ||
                !client.IsConnected ||
                sendInProgress ||
                Time.unscaledTime < nextSendTime)
            {
                return;
            }

            var root = playerRoot != null ? playerRoot : transform;
            var position = root.position;
            var heading = root.eulerAngles.y;

            var interval = 1f / Mathf.Clamp(updatesPerSecond, 1f, 15f);
            nextSendTime = Time.unscaledTime + interval;

            if (hasSentInitialState)
            {
                var moved = (position - lastSentPosition).sqrMagnitude >=
                            positionThreshold * positionThreshold;
                var turned = Mathf.Abs(Mathf.DeltaAngle(lastSentHeading, heading)) >=
                             headingThresholdDegrees;

                if (!moved && !turned)
                {
                    return;
                }
            }

            sendInProgress = true;
            try
            {
                await client.SendPositionAsync(
                    position.x,
                    position.y,
                    position.z,
                    heading,
                    worldId,
                    interiorId);

                lastSentPosition = position;
                lastSentHeading = heading;
                hasSentInitialState = true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    "Could not send player movement to IRAN-LIFE-ONLINE: " +
                    exception.Message,
                    this);
            }
            finally
            {
                sendInProgress = false;
            }
        }
    }
}
