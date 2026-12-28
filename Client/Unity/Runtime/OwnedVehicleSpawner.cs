using System;
using System.Collections.Generic;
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
    /// Loads locally owned cars with a drivable controller and remote players' cars
    /// as visual-only objects. Assign a complete original/properly licensed 3D
    /// vehicle prefab for every catalog entry.
    /// </summary>
    public sealed class OwnedVehicleSpawner : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private OwnedVehiclePrefabEntry[] vehiclePrefabs =
            Array.Empty<OwnedVehiclePrefabEntry>();

        private readonly Dictionary<string, SpawnedVehicleEntry> spawnedVehicles =
            new Dictionary<string, SpawnedVehicleEntry>(StringComparer.Ordinal);

        public PrototypeVehicleController SpawnedVehicle
        {
            get
            {
                foreach (var entry in spawnedVehicles.Values)
                {
                    if (entry != null && entry.IsLocalOwner && entry.Controller != null)
                    {
                        return entry.Controller;
                    }
                }

                return null;
            }
        }

        public bool CanStoreVehicle =>
            client != null &&
            string.Equals(client.CurrentInteriorId, "outdoor", StringComparison.Ordinal) &&
            SpawnedVehicle != null &&
            !SpawnedVehicle.HasDriver;

        public void Configure(IranLifeOnlineClient networkClient)
        {
            client = networkClient;
        }

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            if (client != null)
            {
                client.ServerMessageReceived += HandleServerMessage;
                client.Disconnected += HandleDisconnected;
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Disconnected -= HandleDisconnected;
            }

            ClearSpawnedVehicles();
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            switch (message.type)
            {
                case "vehicleSnapshot":
                    if (message.vehicles != null)
                    {
                        foreach (var vehicle in message.vehicles)
                        {
                            SpawnOrUpdateVehicle(vehicle);
                        }
                    }
                    break;

                case "vehicleSpawned":
                case "vehicleMoved":
                    SpawnOrUpdateVehicle(message.vehicle);
                    break;

                case "vehicleDespawned":
                    RemoveVehicle(message.vehicleNetworkId);
                    break;

                case "propertyTransition":
                    RefreshVehicleVisibility();
                    break;
            }
        }

        private void SpawnOrUpdateVehicle(VehicleStateDto state)
        {
            if (state == null ||
                string.IsNullOrWhiteSpace(state.vehicleNetworkId) ||
                string.IsNullOrWhiteSpace(state.vehicleId))
            {
                return;
            }

            var isLocalOwner = IsLocalOwner(state.ownerPlayerId);
            if (spawnedVehicles.TryGetValue(state.vehicleNetworkId, out var existing))
            {
                if (existing == null || existing.Root == null)
                {
                    spawnedVehicles.Remove(state.vehicleNetworkId);
                }
                else
                {
                    existing.LastState = state;
                    if (!existing.IsLocalOwner && existing.RemoteView != null)
                    {
                        existing.RemoteView.ApplyState(state);
                    }

                    RefreshVehicleVisibility();
                    return;
                }
            }

            var prefabEntry = FindPrefab(state.vehicleId);
            var position = new Vector3(state.x, state.y, state.z);
            var rotation = Quaternion.Euler(0f, state.heading, 0f);
            var controller = prefabEntry != null && prefabEntry.prefab != null
                ? Instantiate(prefabEntry.prefab, position, rotation)
                : CreateTemporaryGreyboxVehicle(state.vehicleId, position, rotation);
            controller.gameObject.name = (isLocalOwner ? "Local Owned Vehicle - " : "Remote Owned Vehicle - ") +
                                         state.vehicleId;

            var entry = new SpawnedVehicleEntry
            {
                Root = controller.gameObject,
                IsLocalOwner = isLocalOwner,
                Controller = isLocalOwner ? controller : null
            };

            if (isLocalOwner)
            {
                controller.SetNetworkIdentity(state.vehicleNetworkId);
                var networkSync = controller.GetComponent<OwnedVehicleNetworkSync>();
                if (networkSync == null)
                {
                    networkSync = controller.gameObject.AddComponent<OwnedVehicleNetworkSync>();
                }

                networkSync.Initialize(client, controller, state.vehicleNetworkId);
            }
            else
            {
                MakeRemoteVehicleVisualOnly(controller);

                var remoteView = controller.GetComponent<RemoteOwnedVehicleView>();
                if (remoteView == null)
                {
                    remoteView = controller.gameObject.AddComponent<RemoteOwnedVehicleView>();
                }

                remoteView.Initialize(state);
                entry.RemoteView = remoteView;
            }

            spawnedVehicles[state.vehicleNetworkId] = entry;
            RefreshVehicleVisibility();
        }

        private void RefreshVehicleVisibility()
        {
            foreach (var entry in spawnedVehicles.Values)
            {
                if (entry == null || entry.Root == null || entry.LastState == null)
                {
                    continue;
                }

                var sameArea =
                    string.Equals(entry.LastState.worldId ?? "main", client.CurrentWorldId, StringComparison.Ordinal) &&
                    string.Equals(entry.LastState.interiorId ?? "outdoor", client.CurrentInteriorId, StringComparison.Ordinal);

                if (entry.Root.activeSelf != sameArea)
                {
                    entry.Root.SetActive(sameArea);
                }
            }
        }

        private static void MakeRemoteVehicleVisualOnly(PrototypeVehicleController controller)
        {
            if (controller != null)
            {
                controller.ReleaseDriver();
                controller.enabled = false;
            }

            var bodies = controller.GetComponentsInChildren<Rigidbody>(true);
            foreach (var body in bodies)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }

            var colliders = controller.GetComponentsInChildren<Collider>(true);
            foreach (var collider in colliders)
            {
                collider.enabled = false;
            }
        }

        private void RemoveVehicle(string vehicleNetworkId)
        {
            if (string.IsNullOrWhiteSpace(vehicleNetworkId) ||
                !spawnedVehicles.TryGetValue(vehicleNetworkId, out var entry))
            {
                return;
            }

            spawnedVehicles.Remove(vehicleNetworkId);
            if (entry != null && entry.Root != null)
            {
                Destroy(entry.Root);
            }
        }

        private static PrototypeVehicleController CreateTemporaryGreyboxVehicle(
            string vehicleId,
            Vector3 position,
            Quaternion rotation)
        {
            var root = new GameObject("TEMPORARY GREYBOX CAR - replace with licensed 3D model");
            root.transform.SetPositionAndRotation(position, rotation);

            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.mass = 1100f;
            rigidbody.interpolation = RigidbodyInterpolation.Interpolate;

            var bodyCollider = root.AddComponent<BoxCollider>();
            bodyCollider.center = new Vector3(0f, 0.72f, 0f);
            bodyCollider.size = new Vector3(1.95f, 0.9f, 4.1f);

            CreateVehicleVisual(root.transform, "Temporary Body", new Vector3(0f, 0.82f, 0f),
                new Vector3(1.9f, 0.62f, 4.0f), new Color(0.16f, 0.34f, 0.58f));
            CreateVehicleVisual(root.transform, "Temporary Cabin", new Vector3(0f, 1.34f, -0.15f),
                new Vector3(1.42f, 0.62f, 1.95f), new Color(0.18f, 0.22f, 0.28f));

            for (var side = -1; side <= 1; side += 2)
            {
                for (var axle = -1; axle <= 1; axle += 2)
                {
                    var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name = "Temporary Wheel";
                    wheel.transform.SetParent(root.transform, false);
                    wheel.transform.localPosition = new Vector3(side * 0.96f, 0.38f, axle * 1.28f);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheel.transform.localScale = new Vector3(0.52f, 0.22f, 0.52f);
                    var wheelCollider = wheel.GetComponent<Collider>();
                    if (wheelCollider != null)
                    {
                        Destroy(wheelCollider);
                    }
                    SetTemporaryColor(wheel, new Color(0.08f, 0.09f, 0.1f));
                }
            }

            var entry = new GameObject("Driver Entry Point").transform;
            entry.SetParent(root.transform, false);
            entry.localPosition = new Vector3(1.35f, 0f, 0.1f);

            var seat = new GameObject("Driver Seat Anchor").transform;
            seat.SetParent(root.transform, false);
            seat.localPosition = new Vector3(0f, 0.72f, 0.25f);

            var exit = new GameObject("Driver Exit Point").transform;
            exit.SetParent(root.transform, false);
            exit.localPosition = new Vector3(2.2f, 0.1f, 0f);

            var controller = root.AddComponent<PrototypeVehicleController>();
            controller.SetNetworkIdentity("temp_" + vehicleId);
            controller.ConfigureAnchors(entry, seat, exit);
            return controller;
        }

        private static void CreateVehicleVisual(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPosition;
            visual.transform.localScale = localScale;
            var collider = visual.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }
            SetTemporaryColor(visual, color);
        }

        private static void SetTemporaryColor(GameObject target, Color color)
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

        private bool IsLocalOwner(string ownerPlayerId)
        {
            var profile = client != null ? client.CurrentProfile : null;
            return profile != null &&
                   !string.IsNullOrWhiteSpace(ownerPlayerId) &&
                   string.Equals(
                       profile.accountId,
                       ownerPlayerId,
                       StringComparison.OrdinalIgnoreCase);
        }

        private void HandleDisconnected(string reason)
        {
            ClearSpawnedVehicles();
        }

        private void ClearSpawnedVehicles()
        {
            foreach (var entry in spawnedVehicles.Values)
            {
                if (entry != null && entry.Root != null)
                {
                    Destroy(entry.Root);
                }
            }

            spawnedVehicles.Clear();
        }

        private sealed class SpawnedVehicleEntry
        {
            public GameObject Root;
            public bool IsLocalOwner;
            public PrototypeVehicleController Controller;
            public RemoteOwnedVehicleView RemoteView;
            public VehicleStateDto LastState;
        }
    }
}
