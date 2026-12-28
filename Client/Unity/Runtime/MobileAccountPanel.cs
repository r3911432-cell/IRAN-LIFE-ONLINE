using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Runtime Android login/register screen. Assign an IranLifeOnlineClient whose
    /// API base URL points at the HTTPS cloud endpoint in the Inspector.
    /// </summary>
    public sealed class MobileAccountPanel : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;

        private InputField userNameInput;
        private InputField displayNameInput;
        private InputField passwordInput;
        private Text statusText;
        private Text submitLabel;
        private Button submitButton;
        private RectTransform panel;
        private bool registerMode;
        private bool requestInProgress;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            BuildPanel();

            if (client != null)
            {
                client.Connected += HandleConnected;
                client.Disconnected += HandleDisconnected;
                client.Error += HandleError;
            }
        }

        private void OnDestroy()
        {
            if (client == null)
            {
                return;
            }

            client.Connected -= HandleConnected;
            client.Disconnected -= HandleDisconnected;
            client.Error -= HandleError;
        }

        private void BuildPanel()
        {
            var canvas = MobileUiFactory.EnsureCanvas();

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Account Panel",
                new Vector2(700f, 690f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.035f, 0.055f, 0.075f, 0.96f));

            MobileUiFactory.CreateText(
                panel,
                "Account Heading",
                "IRAN-LIFE-ONLINE",
                39,
                TextAnchor.MiddleCenter,
                new Vector2(640f, 74f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -56f),
                Color.white);

            userNameInput = MobileUiFactory.CreateInputField(
                panel, "Username Input", "Username (3-24 letters, numbers, _)",
                new Vector2(590f, 76f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -170f), InputField.ContentType.Standard, 24);

            displayNameInput = MobileUiFactory.CreateInputField(
                panel, "Display Name Input", "Display name (2-20 characters)",
                new Vector2(590f, 76f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -264f), InputField.ContentType.Standard, 20);

            passwordInput = MobileUiFactory.CreateInputField(
                panel, "Password Input", "Password (12-128 characters)",
                new Vector2(590f, 76f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -358f), InputField.ContentType.Password, 128);

            submitButton = MobileUiFactory.CreateButton(
                panel, "Account Submit", "LOG IN & CONNECT",
                new Vector2(590f, 78f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -468f), () => _ = SubmitAsync(), 25);

            submitLabel = submitButton.GetComponentInChildren<Text>();

            MobileUiFactory.CreateButton(
                panel, "Account Mode Toggle", "CREATE NEW ACCOUNT",
                new Vector2(590f, 66f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -558f), ToggleMode, 23);

            statusText = MobileUiFactory.CreateText(
                panel,
                "Account Status",
                "Enter your account details to connect.",
                20,
                TextAnchor.MiddleCenter,
                new Vector2(630f, 56f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 26f),
                Color.white);

            displayNameInput.gameObject.SetActive(false);
        }

        private void ToggleMode()
        {
            registerMode = !registerMode;
            displayNameInput.gameObject.SetActive(registerMode);

            if (submitLabel != null)
            {
                submitLabel.text = registerMode ? "CREATE ACCOUNT & CONNECT" : "LOG IN & CONNECT";
            }

            SetStatus(registerMode
                ? "Choose a username, display name and password."
                : "Enter your username and password.");
        }

        private async Task SubmitAsync()
        {
            if (requestInProgress)
            {
                return;
            }

            if (client == null)
            {
                SetStatus("Add IranLifeOnlineClient to the scene and assign it here.");
                return;
            }

            var userName = userNameInput != null ? userNameInput.text.Trim() : string.Empty;
            var password = passwordInput != null ? passwordInput.text : string.Empty;
            var displayName = displayNameInput != null ? displayNameInput.text.Trim() : string.Empty;

            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
            {
                SetStatus("Username and password are required.");
                return;
            }

            requestInProgress = true;
            if (submitButton != null)
            {
                submitButton.interactable = false;
            }

            try
            {
                SetStatus(registerMode ? "Creating account..." : "Signing in...");

                if (registerMode)
                {
                    if (string.IsNullOrWhiteSpace(displayName))
                    {
                        SetStatus("Display name is required for a new account.");
                        return;
                    }

                    await client.RegisterAsync(userName, displayName, password);
                }
                else
                {
                    await client.LoginAsync(userName, password);
                }

                SetStatus("Joining the online world...");
                await client.ConnectAsync();
                panel.gameObject.SetActive(false);
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
                if (submitButton != null)
                {
                    submitButton.interactable = true;
                }
            }
        }

        private void HandleConnected()
        {
            SetStatus("Connected.");
        }

        private void HandleDisconnected(string reason)
        {
            SetStatus("Disconnected: " + reason);
            if (panel != null)
            {
                panel.gameObject.SetActive(true);
            }
        }

        private void HandleError(string reason)
        {
            SetStatus(reason);
        }

        private void SetStatus(string value)
        {
            if (statusText != null)
            {
                statusText.text = value;
            }
        }
    }
}