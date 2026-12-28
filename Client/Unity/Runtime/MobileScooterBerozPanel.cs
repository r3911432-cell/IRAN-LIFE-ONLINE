using System;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Small Scooter Beroz shortcut for requesting the selected owned vehicle
    /// near the player's current outdoor location.
    /// </summary>
    public sealed class MobileScooterBerozPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        private Text statusText;
        private float nextClearTime;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            var canvas = MobileUiFactory.EnsureCanvas();
            MobileUiFactory.CreateButton(
                canvas.transform,
                "Scooter Beroz Toggle",
                "SCOOTER",
                new Vector2(188f, 62f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-30f, 28f),
                RequestDelivery,
                18);

            statusText = MobileUiFactory.CreateText(
                canvas.transform,
                "Scooter Beroz Status",
                string.Empty,
                16,
                TextAnchor.MiddleRight,
                new Vector2(420f, 36f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-30f, 96f),
                Color.white);

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                client.Error += HandleError;
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Error -= HandleError;
            }
        }

        public void RequestFromPhone()
        {
            RequestDelivery();
        }

        private async void RequestDelivery()
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game first.");
                return;
            }

            if (client.CurrentDriverLicense == null ||
                !client.CurrentDriverLicense.hasDriverLicense)
            {
                SetStatus("Pass the driving test at the Isfahan driving school first.");
                return;
            }

            try
            {
                SetStatus("Requesting your selected car…");
                await client.RequestScooterBerozAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message != null && message.type == "scooterBerozStatus")
            {
                SetStatus(message.notice);
            }
        }

        private void HandleError(string error)
        {
            SetStatus(error);
        }

        private void SetStatus(string value)
        {
            if (statusText != null)
            {
                statusText.text = value ?? string.Empty;
                nextClearTime = Time.unscaledTime + 6f;
            }
        }

        private void Update()
        {
            if (statusText != null &&
                !string.IsNullOrEmpty(statusText.text) &&
                Time.unscaledTime >= nextClearTime)
            {
                statusText.text = string.Empty;
            }
        }
    }
}
