using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Lightweight in-game phone UI for the fictional Isfahan SIM service.
    /// Call signalling is online; call audio is a separate pending integration.
    /// </summary>
    public sealed class MobilePhonePanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private RectTransform panel;
        private Text numberText;
        private Text statusText;
        private InputField dialInput;
        private string activeCallId;
        private bool hasSim;
        private MobileFinstagramPanel finstagramPanel;
        private MobileScooterBerozPanel scooterPanel;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            BuildUi();
            finstagramPanel = FindObjectOfType<MobileFinstagramPanel>();
            scooterPanel = FindObjectOfType<MobileScooterBerozPanel>();

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                client.Error += HandleClientError;
                client.Connected += HandleConnected;
                if (client.IsConnected)
                {
                    HandleConnected();
                }
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Error -= HandleClientError;
                client.Connected -= HandleConnected;
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();
            MobileUiFactory.CreateButton(
                canvas.transform,
                "Phone Toggle",
                "PHONE",
                new Vector2(158f, 62f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-30f, -180f),
                TogglePanel,
                20);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "In Game Phone Panel",
                new Vector2(680f, 700f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.045f, 0.07f, 0.98f));

            MobileUiFactory.CreateText(
                panel,
                "Phone Heading",
                "ISFAHAN MOBILE  /  PHONE",
                28,
                TextAnchor.MiddleCenter,
                new Vector2(640f, 50f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                Color.white);

            numberText = MobileUiFactory.CreateText(
                panel,
                "Phone Number",
                "MY SIM: NOT ACTIVATED",
                24,
                TextAnchor.MiddleCenter,
                new Vector2(620f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -82f),
                new Color(0.62f, 0.94f, 0.78f, 1f));

            statusText = MobileUiFactory.CreateText(
                panel,
                "Phone Status",
                "Visit the mobile-network shop on Chaharbagh Avenue to get a SIM.",
                20,
                TextAnchor.MiddleCenter,
                new Vector2(610f, 76f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -140f),
                new Color(0.87f, 0.9f, 0.94f, 1f));

            MobileUiFactory.CreateButton(
                panel,
                "Phone Activate SIM",
                "ACTIVATE SIM AT CHAHARBAGH SHOP",
                new Vector2(600f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -235f),
                ActivateSim,
                19);

            dialInput = MobileUiFactory.CreateInputField(
                panel,
                "Phone Dial Input",
                "Enter ISF-123-4567",
                new Vector2(600f, 62f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -325f),
                InputField.ContentType.Standard,
                12);

            MobileUiFactory.CreateButton(
                panel,
                "Phone Call Button",
                "CALL",
                new Vector2(600f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -400f),
                PlaceCall,
                21);

            MobileUiFactory.CreateButton(
                panel,
                "Phone Accept Button",
                "ACCEPT INCOMING CALL",
                new Vector2(290f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-155f, -480f),
                AcceptCall,
                18);

            MobileUiFactory.CreateButton(
                panel,
                "Phone Decline Button",
                "DECLINE",
                new Vector2(290f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(155f, -480f),
                DeclineCall,
                18);

            MobileUiFactory.CreateButton(
                panel,
                "Phone Hangup Button",
                "HANG UP",
                new Vector2(600f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -560f),
                HangUp,
                20);

            MobileUiFactory.CreateButton(
                panel,
                "Phone Finstagram App",
                "OPEN FINSTAGRAM",
                new Vector2(290f, 50f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(-155f, 145f),
                OpenFinstagram,
                18);

            MobileUiFactory.CreateButton(
                panel,
                "Phone Scooter App",
                "SCOOTER BEROZ",
                new Vector2(290f, 50f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(155f, 145f),
                RequestScooter,
                18);

            MobileUiFactory.CreateText(
                panel,
                "Phone Audio Note",
                "CALL SIGNALS ARE ONLINE; LIVE PHONE AUDIO IS NOT CONNECTED YET.",
                15,
                TextAnchor.MiddleCenter,
                new Vector2(620f, 42f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 16f),
                new Color(0.95f, 0.78f, 0.48f, 1f));

            panel.gameObject.SetActive(false);
        }

        private void OpenFinstagram()
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
            }

            if (finstagramPanel == null)
            {
                finstagramPanel = FindObjectOfType<MobileFinstagramPanel>();
            }

            if (finstagramPanel != null)
            {
                finstagramPanel.OpenFromPhone();
            }
            else
            {
                SetStatus("Finstagram is not installed in this Unity scene.");
            }
        }

        private void RequestScooter()
        {
            if (scooterPanel == null)
            {
                scooterPanel = FindObjectOfType<MobileScooterBerozPanel>();
            }

            if (scooterPanel != null)
            {
                scooterPanel.RequestFromPhone();
            }
            else
            {
                SetStatus("Scooter Beroz is not installed in this Unity scene.");
            }
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = message ?? string.Empty;
            }
        }

        private void TogglePanel()
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            }

            if (client != null && client.IsConnected)
            {
                _ = SendActionAsync("sync");
            }
        }

        private void HandleConnected()
        {
            _ = SendActionAsync("sync");
        }

        private void ActivateSim()
        {
            _ = SendActionAsync("buySim");
        }

        private void PlaceCall()
        {
            if (dialInput == null || string.IsNullOrWhiteSpace(dialInput.text))
            {
                SetStatus("Enter the other player's in-game ISF number.");
                return;
            }

            _ = SendActionAsync("call", dialInput.text.Trim());
        }

        private void AcceptCall()
        {
            _ = SendActionAsync("accept", null, activeCallId);
        }

        private void DeclineCall()
        {
            _ = SendActionAsync("decline", null, activeCallId);
        }

        private void HangUp()
        {
            _ = SendActionAsync("hangup", null, activeCallId);
        }

        private async Task SendActionAsync(
            string action,
            string phoneNumber = null,
            string callId = null)
        {
            if (client == null || !client.IsConnected)
            {
                SetStatus("Log in and connect to the game server first.");
                return;
            }

            try
            {
                await client.SendPhoneActionAsync(action, phoneNumber, callId);
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            switch (message.type)
            {
                case "phoneState":
                    hasSim = message.hasSim;
                    numberText.text = hasSim
                        ? "MY SIM: " + message.phoneNumber
                        : "MY SIM: NOT ACTIVATED";
                    if (!string.IsNullOrEmpty(message.notice))
                    {
                        SetStatus(message.notice);
                    }
                    else if (!hasSim)
                    {
                        SetStatus("Visit the mobile-network shop on Chaharbagh Avenue to get a SIM.");
                    }
                    break;

                case "phoneCallRinging":
                    activeCallId = message.callId;
                    SetStatus("Calling " + (message.displayName ?? message.phoneNumber) + "…");
                    break;

                case "phoneIncomingCall":
                    activeCallId = message.callId;
                    SetStatus("Incoming call from " + (message.callerDisplayName ?? message.phoneNumber) +
                        ". Press ACCEPT or DECLINE.");
                    break;

                case "phoneCallConnected":
                    activeCallId = message.callId;
                    SetStatus("Call connected with " + message.otherPlayerDisplayName +
                        ". The audio channel is not connected yet.");
                    break;

                case "phoneCallEnded":
                    activeCallId = null;
                    SetStatus("Call ended (" + (message.reason ?? "finished") + ").");
                    break;

                case "scooterBerozStatus":
                    if (message.status == "delivered")
                    {
                        SetStatus("Scooter Beroz: your selected vehicle has arrived nearby.");
                    }
                    break;
            }
        }

        private void HandleClientError(string error)
        {
            SetStatus(error);
        }

        private void SetStatus(string value)
        {
            if (statusText != null)
            {
                statusText.text = value ?? string.Empty;
            }
        }
    }
}
