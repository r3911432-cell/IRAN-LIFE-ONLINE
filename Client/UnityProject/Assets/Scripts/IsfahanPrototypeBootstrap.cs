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
        private const float PoliceStationX = -110f;
        private const float PoliceStationY = 0f;
        private const float PoliceStationZ = 110f;
        private const float DetentionX = 120f;
        private const float DetentionY = 0f;
        private const float DetentionZ = 120f;

        private void Start()
        {
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Application.targetFrameRate = 40;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 2;

            MobileUiFactory.EnsureEventSystem();
            var world = CreateWorld();
            CreateLighting();

            var client = CreateClient();
            var missionManager = CreateMissionManager(client);
            var player = CreateLocalPlayer(client);
            var camera = CreateCamera(player);

            CreateObjectiveMarkers(client, world.transform);
            CreateNetworkRoster(client, player.transform);
            CreateMobilePanels(client, player, camera, missionManager);
        }

        private static GameObject CreateWorld()
        {
            var world = new GameObject("Isfahan Prototype Greybox - replace with licensed world art");
            var builder = world.AddComponent<PrototypeWorldBuilder>();
            builder.Configure(
                requestedBlockCount: 0,
                requestedBlockSpacing: 18f,
                includeVehicle: false);
            return world;
        }

        private static void CreateObjectiveMarkers(IranLifeOnlineClient client, Transform worldRoot)
        {
            // Server-owned job depots, matching JobCatalog in CareerStore.cs.
            CreateDepot(worldRoot, "Courier Depot", new Vector3(5f, 0f, 7f));
            CreateDepot(worldRoot, "Taxi Depot", new Vector3(-5f, 0f, -7f));
            CreateDepot(worldRoot, "Bus Depot", new Vector3(35f, 0f, 35f));
            CreateDepot(worldRoot, "Mechanic Workshop", new Vector3(-35f, 0f, 35f));
            CreateDepot(worldRoot, "Tour Guide Office", new Vector3(0f, 0f, 70f));
            CreateDepot(worldRoot, "City Cleaning Depot", new Vector3(0f, 0f, -70f));
            CreateDepot(worldRoot, "Post Office", new Vector3(70f, 0f, 0f));
            CreateDepot(worldRoot, "Farm Depot", new Vector3(-70f, 0f, 0f));
            CreateDepot(worldRoot, "Warehouse", new Vector3(70f, 0f, 70f));
            CreateDepot(worldRoot, "Airport Ground Crew Office", new Vector3(0f, 0f, -100f));
            CreateDepot(worldRoot, "Driving School", new Vector3(-60f, 0f, 45f));
            CreateDepot(worldRoot, "City Police Service Centre", new Vector3(
                PoliceStationX,
                PoliceStationY,
                PoliceStationZ));
            CreateDepot(worldRoot, "City Detention Centre", new Vector3(
                DetentionX,
                DetentionY,
                DetentionZ));

            // Three ordered checkpoints for each of the ten server-owned jobs.
            CreateJobCheckpoint(client, worldRoot, "courier", "courier_north", new Vector3(0f, 0f, 35f));
            CreateJobCheckpoint(client, worldRoot, "courier", "courier_east", new Vector3(35f, 0f, 0f));
            CreateJobCheckpoint(client, worldRoot, "courier", "courier_south", new Vector3(0f, 0f, -35f));

            CreateJobCheckpoint(client, worldRoot, "taxi", "taxi_market", new Vector3(-35f, 0f, 0f));
            CreateJobCheckpoint(client, worldRoot, "taxi", "taxi_station", new Vector3(0f, 0f, 35f));
            CreateJobCheckpoint(client, worldRoot, "taxi", "taxi_square", new Vector3(0f, 0f, 0f), 10f);

            CreateJobCheckpoint(client, worldRoot, "bus_driver", "bus_stop_one", new Vector3(60f, 0f, 35f));
            CreateJobCheckpoint(client, worldRoot, "bus_driver", "bus_stop_two", new Vector3(75f, 0f, 5f));
            CreateJobCheckpoint(client, worldRoot, "bus_driver", "bus_stop_three", new Vector3(45f, 0f, -20f));

            CreateJobCheckpoint(client, worldRoot, "mechanic", "mechanic_call_one", new Vector3(-60f, 0f, 35f));
            CreateJobCheckpoint(client, worldRoot, "mechanic", "mechanic_call_two", new Vector3(-75f, 0f, 5f));
            CreateJobCheckpoint(client, worldRoot, "mechanic", "mechanic_call_three", new Vector3(-45f, 0f, -20f));

            CreateJobCheckpoint(client, worldRoot, "tour_guide", "guide_point_one", new Vector3(0f, 0f, 90f));
            CreateJobCheckpoint(client, worldRoot, "tour_guide", "guide_point_two", new Vector3(20f, 0f, 105f));
            CreateJobCheckpoint(client, worldRoot, "tour_guide", "guide_point_three", new Vector3(-20f, 0f, 105f));

            CreateJobCheckpoint(client, worldRoot, "city_cleaner", "cleaner_point_one", new Vector3(25f, 0f, -85f));
            CreateJobCheckpoint(client, worldRoot, "city_cleaner", "cleaner_point_two", new Vector3(-25f, 0f, -85f));
            CreateJobCheckpoint(client, worldRoot, "city_cleaner", "cleaner_point_three", new Vector3(0f, 0f, -105f));

            CreateJobCheckpoint(client, worldRoot, "postal_worker", "postal_drop_one", new Vector3(90f, 0f, 0f));
            CreateJobCheckpoint(client, worldRoot, "postal_worker", "postal_drop_two", new Vector3(100f, 0f, -25f));
            CreateJobCheckpoint(client, worldRoot, "postal_worker", "postal_drop_three", new Vector3(80f, 0f, -45f));

            CreateJobCheckpoint(client, worldRoot, "farm_worker", "farm_field_one", new Vector3(-90f, 0f, 0f));
            CreateJobCheckpoint(client, worldRoot, "farm_worker", "farm_field_two", new Vector3(-100f, 0f, 25f));
            CreateJobCheckpoint(client, worldRoot, "farm_worker", "farm_field_three", new Vector3(-80f, 0f, 45f));

            CreateJobCheckpoint(client, worldRoot, "warehouse_worker", "warehouse_bay_one", new Vector3(90f, 0f, 70f));
            CreateJobCheckpoint(client, worldRoot, "warehouse_worker", "warehouse_bay_two", new Vector3(100f, 0f, 90f));
            CreateJobCheckpoint(client, worldRoot, "warehouse_worker", "warehouse_bay_three", new Vector3(70f, 0f, 100f));

            CreateJobCheckpoint(client, worldRoot, "airport_ground_crew", "airport_ground_one", new Vector3(25f, 0f, -115f));
            CreateJobCheckpoint(client, worldRoot, "airport_ground_crew", "airport_ground_two", new Vector3(-25f, 0f, -115f));
            CreateJobCheckpoint(client, worldRoot, "airport_ground_crew", "airport_ground_three", new Vector3(0f, 0f, -90f));

            // Ordered game driving-test markers from DrivingTestCatalog.
            CreateDrivingTestCheckpoint(client, worldRoot, "driving_test_gate", new Vector3(-40f, 0f, 45f), 8f);
            CreateDrivingTestCheckpoint(client, worldRoot, "driving_test_turn", new Vector3(-20f, 0f, 65f), 8f);
            CreateDrivingTestCheckpoint(client, worldRoot, "driving_test_finish", new Vector3(0f, 0f, 85f), 9f);

            // The first persistent story mission is accepted at the central-square board.
            CreateDepot(worldRoot, "Story Mission Board", new Vector3(0f, 0f, 0f));
            CreateMissionObjective(client, worldRoot, "reach_square",
                new Vector3(0f, 0f, 0f), 8f);
            CreateMissionObjective(client, worldRoot, "visit_garage",
                new Vector3(5f, 0f, 7f), 8f);
            CreateMissionObjective(client, worldRoot, "reach_market",
                new Vector3(20f, 0f, 20f), 10f);
        }

        private static void CreateDepot(Transform parent, string title, Vector3 position)
        {
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "Depot Beacon - " + title;
            beacon.transform.SetParent(parent, false);
            beacon.transform.position = position + Vector3.up * 0.65f;
            beacon.transform.localScale = new Vector3(1.6f, 0.65f, 1.6f);
            var collider = beacon.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }
            SetMarkerColor(beacon, new Color(0.18f, 0.54f, 0.82f));
        }

        private static void CreateJobCheckpoint(
            IranLifeOnlineClient client, Transform parent, string jobId,
            string objectiveId, Vector3 position, float radius = 9f)
        {
            var checkpoint = new GameObject("JobCheckpoint_" + jobId + "_" + objectiveId);
            checkpoint.transform.SetParent(parent, false);
            checkpoint.transform.position = position;
            checkpoint.AddComponent<SphereCollider>();
            var trigger = checkpoint.AddComponent<JobCheckpointTrigger>();
            trigger.Configure(client, jobId, objectiveId, radius);

            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Visual Marker";
            visual.transform.SetParent(checkpoint.transform, false);
            visual.transform.localPosition = Vector3.up * 0.45f;
            visual.transform.localScale = Vector3.one * 1.1f;
            var visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null)
            {
                Destroy(visualCollider);
            }
            SetMarkerColor(visual, new Color(0.18f, 0.72f, 0.42f));
        }

        private static void CreateMissionObjective(
            IranLifeOnlineClient client,
            Transform parent,
            string objectiveId,
            Vector3 position,
            float radius)
        {
            var checkpoint = new GameObject("MissionObjective_city_intro_" + objectiveId);
            checkpoint.transform.SetParent(parent, false);
            checkpoint.transform.position = position;
            checkpoint.AddComponent<SphereCollider>();
            var trigger = checkpoint.AddComponent<MissionObjectiveTrigger>();
            trigger.Configure("city_intro", objectiveId, radius);

            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Story Mission Marker";
            visual.transform.SetParent(checkpoint.transform, false);
            visual.transform.localPosition = Vector3.up * 0.55f;
            visual.transform.localScale = Vector3.one * 1.4f;
            var visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null)
            {
                Destroy(visualCollider);
            }
            SetMarkerColor(visual, new Color(0.85f, 0.68f, 0.18f));
        }

        private static void CreateDrivingTestCheckpoint(
            IranLifeOnlineClient client, Transform parent, string objectiveId,
            Vector3 position, float radius)
        {
            var checkpoint = new GameObject("DrivingTestCheckpoint_" + objectiveId);
            checkpoint.transform.SetParent(parent, false);
            checkpoint.transform.position = position;
            checkpoint.AddComponent<SphereCollider>();
            var trigger = checkpoint.AddComponent<DrivingTestCheckpointTrigger>();
            trigger.Configure(client, objectiveId, radius);

            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Driving Test Marker";
            visual.transform.SetParent(checkpoint.transform, false);
            visual.transform.localPosition = Vector3.up * 0.5f;
            visual.transform.localScale = Vector3.one * 1.3f;
            var visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null)
            {
                Destroy(visualCollider);
            }
            SetMarkerColor(visual, new Color(0.9f, 0.72f, 0.16f));
        }

        private static void SetMarkerColor(GameObject target, Color color)
        {
            var renderer = target.GetComponent<Renderer>();
            var shader = Shader.Find("Standard");
            if (renderer == null || shader == null)
            {
                return;
            }

            var material = new Material(shader);
            material.color = color;
            renderer.material = material;
        }

        private static MissionManager CreateMissionManager(IranLifeOnlineClient client)
        {
            var root = new GameObject("Persistent Story Mission Manager");
            var manager = root.AddComponent<MissionManager>();
            manager.Configure(client, new[]
            {
                new MissionDefinition
                {
                    missionId = "city_intro",
                    title = "FIRST DAY IN ISFAHAN",
                    description = "Explore the central square, visit the garage and finish at the district market.",
                    objectives = new[]
                    {
                        new MissionObjectiveDefinition
                        {
                            objectiveId = "reach_square",
                            description = "Reach the central square."
                        },
                        new MissionObjectiveDefinition
                        {
                            objectiveId = "visit_garage",
                            description = "Visit the vehicle garage."
                        },
                        new MissionObjectiveDefinition
                        {
                            objectiveId = "reach_market",
                            description = "Continue to the district market."
                        }
                    }
                }
            });
            return manager;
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
            player.SetActive(false);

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
            player.AddComponent<RemotePlayerView>();
            var sync = player.AddComponent<LocalPlayerNetworkSync>();
            sync.Configure(client, player.transform);
            player.AddComponent<PlayerFlashlightController>();

            // Configure components while inactive so OnEnable can subscribe to the
            // already-assigned network client on the first activation.
            player.SetActive(true);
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
            camera.useOcclusionCulling = true;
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

        private static void CreateNetworkRoster(IranLifeOnlineClient client, Transform localPlayer)
        {
            var rosterRoot = new GameObject("Network Player Roster");
            rosterRoot.SetActive(false);
            var roster = rosterRoot.AddComponent<NetworkPlayerRoster>();
            roster.Configure(client, localPlayer);
            rosterRoot.SetActive(true);
        }

        private static void CreateMobilePanels(
            IranLifeOnlineClient client,
            GameObject player,
            Camera camera,
            MissionManager missionManager)
        {
            var uiRoot = new GameObject("Mobile Game Panels");
            uiRoot.AddComponent<MobileTouchHud>();
            uiRoot.AddComponent<MobileNeedsHud>();

            var vehicleSpawner = uiRoot.AddComponent<OwnedVehicleSpawner>();
            vehicleSpawner.Configure(client);

            var vehicleInteraction = uiRoot.AddComponent<MobileVehicleInteraction>();
            vehicleInteraction.Configure(
                player.transform,
                player.GetComponent<MobileThirdPersonController>(),
                camera.GetComponent<MobileCameraOrbit>());

            uiRoot.AddComponent<MobileProximityVoiceController>();

            var emotes = uiRoot.AddComponent<MobileEmotePanel>();
            emotes.Configure(client, player.GetComponent<RemotePlayerView>());

            var skinPicker = player.GetComponent<MobileSkinSelectionPanel>();
            if (skinPicker == null)
            {
                skinPicker = player.AddComponent<MobileSkinSelectionPanel>();
            }
            skinPicker.Configure(client, player.GetComponentsInChildren<Renderer>(true));

            uiRoot.AddComponent<MobileNearbyChatPanel>();
            uiRoot.AddComponent<MobileJobPanel>();
            var missionPanel = uiRoot.AddComponent<MobileMissionPanel>();
            missionPanel.Configure(missionManager);
            uiRoot.AddComponent<MobileCityServicesPanel>();
            uiRoot.AddComponent<MobileGroupJobPanel>();
            uiRoot.AddComponent<MobileDriverLicensePanel>();
            uiRoot.AddComponent<MobileInventoryPanel>();

            var finstagram = uiRoot.AddComponent<MobileFinstagramPanel>();
            finstagram.Configure(client, camera);

            uiRoot.AddComponent<MobileScooterBerozPanel>();
            uiRoot.AddComponent<MobilePhonePanel>();
            uiRoot.AddComponent<MobileRadioPanel>();

            var legalPanel = uiRoot.AddComponent<MobileCityLawPanel>();
            legalPanel.Configure(client);
        }

        [Serializable]
        private sealed class ServerEndpointConfig
        {
            public string apiBaseUrl;
        }
    }
}
