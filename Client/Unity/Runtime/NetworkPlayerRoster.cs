using System;
using System.Collections.Generic;
using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Converts server presence/movement/emote messages into remote Unity objects.
    /// Only players in the local player's current world/interior are rendered.
    /// </summary>
    public sealed class NetworkPlayerRoster : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private GameObject remotePlayerPrefab;
        [SerializeField] private Transform remotePlayersRoot;

        [Header("Mobile visibility")]
        [SerializeField, Min(20f)] private float remoteVisibilityDistance = 140f;
        [SerializeField, Range(0.1f, 2f)] private float visibilityRefreshInterval = 0.4f;

        private readonly List<PlayerStateDto> visibilityScratch = new List<PlayerStateDto>(32);
        private Transform localPlayerRoot;
        private float nextVisibilityRefreshTime;

        private readonly Dictionary<string, RemotePlayerView> remotePlayers =
            new Dictionary<string, RemotePlayerView>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, PlayerStateDto> playerStates =
            new Dictionary<string, PlayerStateDto>(StringComparer.OrdinalIgnoreCase);

        public void Configure(IranLifeOnlineClient networkClient, Transform localPlayer = null)
        {
            client = networkClient;
            localPlayerRoot = localPlayer;
        }

        private void Update()
        {
            if (client == null || Time.unscaledTime < nextVisibilityRefreshTime)
            {
                return;
            }

            nextVisibilityRefreshTime = Time.unscaledTime + Mathf.Max(0.1f, visibilityRefreshInterval);
            RefreshRemoteVisibility();
        }

        private void OnEnable()
        {
            if (client == null)
            {
                Debug.LogError(
                    "NetworkPlayerRoster requires an IranLifeOnlineClient reference.",
                    this);
                return;
            }

            client.ServerMessageReceived += HandleServerMessage;
            client.Disconnected += HandleDisconnected;
        }

        private void OnDisable()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleServerMessage;
                client.Disconnected -= HandleDisconnected;
            }

            ClearRemotePlayers();
        }

        private void HandleServerMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            switch (message.type)
            {
                case "worldSnapshot":
                    HandleSnapshot(message.players);
                    break;

                case "playerJoined":
                case "playerMoved":
                case "playerSkinChanged":
                    UpsertRemotePlayer(message.player);
                    break;

                case "playerLeft":
                    RemoveRemotePlayer(message.playerId);
                    break;

                case "playerEmote":
                    ApplyRemoteEmote(message.playerId, message.emoteId);
                    break;

                case "propertyTransition":
                    RefreshRemoteVisibility();
                    break;
            }
        }

        private void HandleSnapshot(PlayerStateDto[] players)
        {
            ClearRemotePlayers();

            if (players == null)
            {
                return;
            }

            foreach (var player in players)
            {
                UpsertRemotePlayer(player);
            }
        }

        private void UpsertRemotePlayer(PlayerStateDto state)
        {
            if (state == null ||
                string.IsNullOrWhiteSpace(state.playerId) ||
                IsLocalPlayer(state.playerId))
            {
                return;
            }

            playerStates[state.playerId] = state;
            if (!IsInLocalArea(state) || !IsWithinRenderDistance(state))
            {
                RemoveRemoteVisual(state.playerId);
                return;
            }

            if (remotePlayers.TryGetValue(state.playerId, out var existing))
            {
                if (existing != null)
                {
                    existing.ApplyMovement(state);
                    return;
                }

                remotePlayers.Remove(state.playerId);
            }

            var parent = remotePlayersRoot != null
                ? remotePlayersRoot
                : transform;

            // The capsule fallback is only for first-boot network validation.
            // Replace it with a complete original or properly licensed avatar prefab.
            var instance = remotePlayerPrefab != null
                ? Instantiate(
                    remotePlayerPrefab,
                    new Vector3(state.x, state.y, state.z),
                    Quaternion.Euler(0f, state.heading, 0f),
                    parent)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);

            instance.name = (state.displayName ?? "Remote Player") + " - temporary greybox";
            if (remotePlayerPrefab == null)
            {
                instance.transform.SetParent(parent, true);
                instance.transform.localScale = new Vector3(0.65f, 0.9f, 0.65f);
                var placeholderCollider = instance.GetComponent<Collider>();
                if (placeholderCollider != null)
                {
                    Destroy(placeholderCollider);
                }
            }

            var view = instance.GetComponent<RemotePlayerView>();
            if (view == null)
            {
                view = instance.AddComponent<RemotePlayerView>();
            }

            view.Initialize(state);
            remotePlayers[state.playerId] = view;
        }

        private void RefreshRemoteVisibility()
        {
            visibilityScratch.Clear();
            foreach (var state in playerStates.Values)
            {
                visibilityScratch.Add(state);
            }

            for (var index = 0; index < visibilityScratch.Count; index++)
            {
                UpsertRemotePlayer(visibilityScratch[index]);
            }
        }

        private bool IsWithinRenderDistance(PlayerStateDto state)
        {
            if (localPlayerRoot == null)
            {
                var localController = FindObjectOfType<MobileThirdPersonController>();
                localPlayerRoot = localController != null ? localController.transform : null;
            }

            if (localPlayerRoot == null)
            {
                return true;
            }

            var dx = state.x - localPlayerRoot.position.x;
            var dy = state.y - localPlayerRoot.position.y;
            var dz = state.z - localPlayerRoot.position.z;
            var maxDistance = Mathf.Max(20f, remoteVisibilityDistance);
            return dx * dx + dy * dy + dz * dz <= maxDistance * maxDistance;
        }

        private bool IsInLocalArea(PlayerStateDto state)
        {
            return state != null &&
                string.Equals(
                    state.worldId ?? "main",
                    client.CurrentWorldId,
                    StringComparison.Ordinal) &&
                string.Equals(
                    state.interiorId ?? "outdoor",
                    client.CurrentInteriorId,
                    StringComparison.Ordinal);
        }

        private void ApplyRemoteEmote(string playerId, string emoteId)
        {
            if (string.IsNullOrWhiteSpace(playerId) ||
                !remotePlayers.TryGetValue(playerId, out var view) ||
                view == null)
            {
                return;
            }

            view.ApplyEmote(emoteId);
        }

        private void RemoveRemotePlayer(string playerId)
        {
            if (string.IsNullOrWhiteSpace(playerId))
            {
                return;
            }

            playerStates.Remove(playerId);
            RemoveRemoteVisual(playerId);
        }

        private void RemoveRemoteVisual(string playerId)
        {
            if (string.IsNullOrWhiteSpace(playerId) ||
                !remotePlayers.TryGetValue(playerId, out var view))
            {
                return;
            }

            remotePlayers.Remove(playerId);
            if (view != null)
            {
                Destroy(view.gameObject);
            }
        }

        private bool IsLocalPlayer(string playerId)
        {
            var profile = client != null ? client.CurrentProfile : null;
            return profile != null &&
                   string.Equals(
                       profile.accountId,
                       playerId,
                       StringComparison.OrdinalIgnoreCase);
        }

        private void HandleDisconnected(string reason)
        {
            ClearRemotePlayers();
        }

        private void ClearRemotePlayers()
        {
            foreach (var entry in remotePlayers)
            {
                if (entry.Value != null)
                {
                    Destroy(entry.Value.gameObject);
                }
            }

            remotePlayers.Clear();
            playerStates.Clear();
        }
    }
}
