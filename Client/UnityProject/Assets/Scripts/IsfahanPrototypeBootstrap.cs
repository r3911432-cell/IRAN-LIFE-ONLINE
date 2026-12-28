using System;
using System.IO;
using IranLifeOnline.UnityClient;
using UnityEngine;

namespace IranLifeOnline.Project
{
    /// <summary>
    /// Wires the existing UPM client package into a launchable greybox scene.
    /// The generated primitives are temporary technical placeholders, not final art.
    /// </summary>
    public sealed class IsfahanPrototypeBootstrap : MonoBehaviour
    {
        private void Start()
        {
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Application.targetFrameRate = 40;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 2;

            MobileUiFactory.EnsureEventSystem();
            CreateWorld();
            CreateLighting();

            var client = CreateClient();
            var player = CreateLocalPlayer(client);
            var camera = CreateCamera(player);

            CreateNetworkRoster(client);
            CreateMobilePanels(client, player, camera);
        }

        private static void CreateWorld()
        {
            var world = new GameObject("Isfahan Prototype Greybox - replace with licensed world art");
            world.AddComponent<PrototypeWorldBuilder>();
        }

        private static void CreateLighting()
        {
            var lightObject = new GameObject("Prototype Sun");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static IranLifeOnlineClient CreateClient()
        {
            var root = new GameObject("IRAN-LIFE-ONLINE Network Client");
            var client = root.AddComponent<IranLifeOnlineClient>();

            var config = Resources.Load<TextAsset>("server-config");
            if (config != null)
            {
                try
                {
                    var parsed = JsonUtility.FromJson<ServerEndpointConfig>(config.text);
                    if (parsed != null && !string.IsNullOrWhiteSpace(parsed.apiBaseUrl))
                    {
                        client.ConfigureServerUrl(parsed.apiBaseUrl);
                    }
                    else
                    {
                        Debug.LogWarning(
                            "Game server URL is not configured. Set the repository Actions variable GAME_SERVER_URL before building a connected APK.");
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogError("Could not read server-config.json: " + exception.Message);
                }
            }

            root.AddComponent<MobileAccountPanel>();
            return client;
        }

        private static GameObject CreateLocalPlayer(IranLifeOnlineClient client)
        {
            var player = new GameObject("Local Player - temporary greybox avatar");
            player.transform.position = new Vector3(0f, 0f, 0f);

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Temporary Avatar Mesh - replace with licensed character";
            body.transform.SetParent(player.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.65f, 0.9f, 0.65f);
            var bodyCollider = body.GetComponent<Collider>();
            if (bodyCollider != null)
            {
                Destroy(bodyCollider);
            }

            var movement = player.AddComponent<MobileThirdPersonController>();
            var view = player.AddComponent<RemotePlayerView>();
            var sync = player.AddComponent<LocalPlayerNetworkSync>();
            sync.Configure(client, player.transform);
            player.AddComponent<PlayerFlashlightController>();

            var skinPicker = new GameObject("Character Skin Picker").AddComponent<MobileSkinSelectionPanel>();
            skinPicker.Configure(client, new[] { body.GetComponent<Renderer>() });

            // Keep the view reference on the player so the emote panel can preview gestures
            // when an Animator Controller is supplied in a later art pass.
            player.name = "Local Player - temporary greybox avatar";
            return player;
        }

        private static Camera CreateCamera(GameObject player)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 4f, -6.5f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 450f;
            cameraObject.AddComponent<AudioListener>();

            var orbit = cameraObject.AddComponent<MobileCameraOrbit>();
            orbit.SetTarget(player.transform);

            var movement = player.GetComponent<MobileThirdPersonController>();
            if (movement != null)
            {
                movement.SetCamera(cameraObject.transform);
            }

            return camera;
        }

        private static void CreateNetworkRoster(IranLifeOnlineClient client)
        {
            var rosterRoot = new GameObject("Network Player Roster");
            rosterRoot.SetActive(false);
            var roster = rosterRoot.AddComponent<NetworkPlayerRoster>();
            roster.Configure(client);
            rosterRoot.SetActive(true);
        }

        private static void CreateMobilePanels(
            IranLifeOnlineClient client,
            GameObject player,
            Camera camera)
        {
            var uiRoot = new GameObject("Mobile Game Panels");
            uiRoot.AddComponent<MobileTouchHud>();

            var emotes = uiRoot.AddComponent<MobileEmotePanel>();
            emotes.Configure(client, player.GetComponent<RemotePlayerView>());

            var skinPicker = player.GetComponent<MobileSkinSelectionPanel>();
            if (skinPicker == null)
            {
                skinPicker = player.AddComponent<MobileSkinSelectionPanel>();
                skinPicker.Configure(client, player.GetComponentsInChildren<Renderer>());
            }

            uiRoot.AddComponent<MobileNearbyChatPanel>();
            uiRoot.AddComponent<MobileJobPanel>();
            uiRoot.AddComponent<MobileCityServicesPanel>();
            uiRoot.AddComponent<MobileGroupJobPanel>();
            uiRoot.AddComponent<MobileDriverLicensePanel>();
            uiRoot.AddComponent<MobileInventoryPanel>();

            var finstagram = uiRoot.AddComponent<MobileFinstagramPanel>();
            finstagram.Configure(client, camera);

            uiRoot.AddComponent<MobileScooterBerozPanel>();
            uiRoot.AddComponent<MobilePhonePanel>();
            uiRoot.AddComponent<MobileRadioPanel>();
        }

        [Serializable]
        private sealed class ServerEndpointConfig
        {
            public string apiBaseUrl;
        }
    }
}
