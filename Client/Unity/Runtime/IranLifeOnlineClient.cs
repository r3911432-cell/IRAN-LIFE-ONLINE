using System;
using System.Text;
using System.Threading.Tasks;
using NativeWebSocket;
using UnityEngine;
using UnityEngine.Networking;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Small Unity-facing adapter for the IRAN-LIFE-ONLINE prototype server.
    /// Attach this component to a persistent networking GameObject.
    /// </summary>
    public sealed class IranLifeOnlineClient : MonoBehaviour
    {
        [SerializeField] private string apiBaseUrl = "https://your-server-address";
        private WebSocket socket;
        private string sessionToken;
        private TaskCompletionSource<bool> joinCompletion;

        public AccountProfileDto CurrentProfile { get; private set; }
        public CareerStateDto CurrentCareer { get; private set; }
        public EconomyStateDto CurrentEconomy { get; private set; }
        public InventoryStateDto CurrentInventory { get; private set; }
        public MissionStateDto CurrentMission { get; private set; }
        public DriverLicenseDto CurrentDriverLicense { get; private set; }
        public CityLawStateDto CurrentCityLaw { get; private set; }
        public string CurrentWorldId { get; private set; } = "main";
        public string CurrentInteriorId { get; private set; } = "outdoor";
        public bool IsConnected => socket != null && socket.State == WebSocketState.Open;

        /// <summary>
        /// Sets the HTTPS server origin from the generated build configuration.
        /// Plain HTTP is permitted only for local development endpoints.
        /// </summary>
        public void ConfigureServerUrl(string value)
        {
            if (IsConnected)
            {
                throw new InvalidOperationException(
                    "The server URL cannot change while the game socket is connected.");
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps &&
                 !(uri.Scheme == Uri.UriSchemeHttp && (uri.IsLoopback || uri.Host == "localhost"))) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                throw new ArgumentException(
                    "Use an HTTPS server URL. HTTP is allowed only for localhost development.",
                    nameof(value));
            }

            apiBaseUrl = uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        }

        public event Action Connected;
        public event Action<string> Disconnected;
        public event Action<string> Error;
        public event Action<ServerMessageDto> ServerMessageReceived;

        public async Task<AuthSessionDto> RegisterAsync(
            string userName,
            string displayName,
            string password)
        {
            var payload = new RegisterPayload
            {
                userName = userName,
                displayName = displayName,
                password = password
            };

            var session = await PostJsonAsync<AuthSessionDto>(
                "api/auth/register",
                payload);

            SaveSessionInMemory(session);
            return session;
        }

        public async Task<AuthSessionDto> LoginAsync(
            string userName,
            string password)
        {
            var payload = new LoginPayload
            {
                userName = userName,
                password = password
            };

            var session = await PostJsonAsync<AuthSessionDto>(
                "api/auth/login",
                payload);

            SaveSessionInMemory(session);
            return session;
        }

        public async Task ConnectAsync()
        {
            if (string.IsNullOrEmpty(sessionToken))
            {
                throw new InvalidOperationException(
                    "Register or log in before connecting to the game server.");
            }

            if (IsConnected)
            {
                return;
            }

            if (socket != null)
            {
                await DisconnectAsync();
            }

            socket = new WebSocket(BuildWebSocketUrl());
            socket.OnOpen += HandleSocketOpen;
            socket.OnError += HandleSocketError;
            socket.OnClose += HandleSocketClose;
            socket.OnMessage += HandleSocketMessage;

            joinCompletion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            try
            {
                // NativeWebSocket.Connect() keeps receiving until the socket closes.
                // Start it in the background and wait until the server confirms "welcome".
                var current = socket;
                _ = RunSocketConnectionAsync(current);

                var completed = await Task.WhenAny(
                    joinCompletion.Task,
                    Task.Delay(TimeSpan.FromSeconds(15)));

                if (completed != joinCompletion.Task)
                {
                    throw new TimeoutException(
                        "The game server did not confirm the join request within 15 seconds.");
                }

                await joinCompletion.Task;
            }
            catch
            {
                await DisconnectAsync();
                throw;
            }
        }

        /// <summary>
        /// Call at a controlled rate (about 10 times per second for the prototype),
        /// not on every rendered frame.
        /// </summary>
        public Task SendPositionAsync(
            float x,
            float y,
            float z,
            float heading,
            string worldId = "main",
            string interiorId = "outdoor",
            string vehicleNetworkId = null)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z) || !IsFinite(heading))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(x),
                    "Position and heading values must be finite numbers.");
            }

            return SendJsonAsync(new MovePayload
            {
                type = "move",
                x = x,
                y = y,
                z = z,
                heading = heading,
                worldId = string.IsNullOrEmpty(worldId) ? "main" : worldId,
                interiorId = string.IsNullOrEmpty(interiorId) ? "outdoor" : interiorId,
                vehicleNetworkId = vehicleNetworkId
            });
        }

        public Task SendVehiclePositionAsync(
            string vehicleNetworkId,
            float x,
            float y,
            float z,
            float heading,
            float speedKph)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (string.IsNullOrWhiteSpace(vehicleNetworkId) ||
                !IsFinite(x) || !IsFinite(y) || !IsFinite(z) ||
                !IsFinite(heading) || !IsFinite(speedKph))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(vehicleNetworkId),
                    "Vehicle identity and transform values must be valid.");
            }

            return SendJsonAsync(new VehicleMovePayload
            {
                type = "vehiclemove",
                vehicleNetworkId = vehicleNetworkId,
                x = x,
                y = y,
                z = z,
                heading = heading,
                speedKph = Mathf.Clamp(speedKph, 0f, 180f)
            });
        }

        public Task SendEmoteAsync(string emoteId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (emoteId != "sit" &&
                emoteId != "stand" &&
                emoteId != "wave" &&
                emoteId != "greet" &&
                emoteId != "clap" &&
                emoteId != "cheer" &&
                emoteId != "dance" &&
                emoteId != "point")
            {
                throw new ArgumentException("Unsupported prototype emote.", nameof(emoteId));
            }

            return SendJsonAsync(new EmotePayload
            {
                type = "emote",
                emoteId = emoteId
            });
        }

        public Task SendChatAsync(string text)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            var cleanText = (text ?? string.Empty).Trim();
            if (cleanText.Length == 0 || cleanText.Length > 180)
            {
                throw new ArgumentException("Chat messages must contain 1–180 characters.", nameof(text));
            }

            return SendJsonAsync(new ChatPayload
            {
                type = "chat",
                text = cleanText
            });
        }

        public Task<FinstagramProfileDto> SaveFinstagramProfileAsync(string handle, string bio)
        {
            if (string.IsNullOrWhiteSpace(handle))
            {
                throw new ArgumentException("A Finstagram handle is required.", nameof(handle));
            }

            return PostAuthorizedJsonAsync<FinstagramProfileDto>(
                "api/finstagram/profile",
                new FinstagramProfilePayload
                {
                    handle = handle.Trim(),
                    bio = bio ?? string.Empty
                });
        }

        public Task<FinstagramFeedDto> FetchFinstagramFeedAsync()
        {
            return GetAuthorizedJsonAsync<FinstagramFeedDto>("api/finstagram/feed");
        }

        public Task<FinstagramPostDto> ToggleFinstagramLikeAsync(string postId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Log in and connect to Finstagram first.");
            }

            if (string.IsNullOrWhiteSpace(postId) || !Guid.TryParseExact(postId, "N", out _))
            {
                throw new ArgumentException("A valid Finstagram post ID is required.", nameof(postId));
            }

            return PostAuthorizedJsonAsync<FinstagramPostDto>(
                "api/finstagram/posts/" + UnityWebRequest.EscapeURL(postId) + "/like",
                new FinstagramLikePayload());
        }

        public Task<FinstagramFollowDto> ToggleFinstagramFollowAsync(string handle)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Log in and connect to Finstagram first.");
            }

            if (string.IsNullOrWhiteSpace(handle))
            {
                throw new ArgumentException("A Finstagram handle is required.", nameof(handle));
            }

            return PostAuthorizedJsonAsync<FinstagramFollowDto>(
                "api/finstagram/follow/" + UnityWebRequest.EscapeURL(handle.Trim().TrimStart('@')),
                new FinstagramFollowPayload());
        }

        public Task<FinstagramCommentDto> AddFinstagramCommentAsync(
            string postId,
            string text)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Log in and connect to Finstagram first.");
            }

            if (string.IsNullOrWhiteSpace(postId) || !Guid.TryParseExact(postId, "N", out _) ||
                string.IsNullOrWhiteSpace(text) || text.Trim().Length > 200)
            {
                throw new ArgumentException("A valid post and a 1–200 character comment are required.");
            }

            return PostAuthorizedJsonAsync<FinstagramCommentDto>(
                "api/finstagram/posts/" + UnityWebRequest.EscapeURL(postId) + "/comments",
                new FinstagramCommentPayload { text = text.Trim() });
        }

        public Task<FinstagramCommentsDto> FetchFinstagramCommentsAsync(string postId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Log in and connect to Finstagram first.");
            }

            if (string.IsNullOrWhiteSpace(postId) || !Guid.TryParseExact(postId, "N", out _))
            {
                throw new ArgumentException("A valid Finstagram post ID is required.", nameof(postId));
            }

            return GetAuthorizedJsonAsync<FinstagramCommentsDto>(
                "api/finstagram/posts/" + UnityWebRequest.EscapeURL(postId) + "/comments");
        }

        public async Task<FinstagramPostDto> UploadFinstagramPhotoAsync(
            byte[] jpegBytes,
            string caption)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Log in and connect to the game before posting.");
            }

            if (jpegBytes == null || jpegBytes.Length < 4 ||
                jpegBytes.Length > 512 * 1024 ||
                jpegBytes[0] != 0xFF || jpegBytes[1] != 0xD8 ||
                jpegBytes[jpegBytes.Length - 2] != 0xFF ||
                jpegBytes[jpegBytes.Length - 1] != 0xD9)
            {
                throw new ArgumentException("Capture a valid JPEG of 512 KiB or less.", nameof(jpegBytes));
            }

            var path = "api/finstagram/posts?caption=" +
                UnityWebRequest.EscapeURL(caption ?? string.Empty);

            using (var request = new UnityWebRequest(BuildApiUrl(path), UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(jpegBytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "image/jpeg");
                request.SetRequestHeader("Authorization", "Bearer " + sessionToken);

                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                EnsureRequestSucceeded(request);
                var post = JsonUtility.FromJson<FinstagramPostDto>(
                    request.downloadHandler.text);
                if (post == null || string.IsNullOrEmpty(post.postId))
                {
                    throw new InvalidOperationException("The Finstagram server returned an invalid post.");
                }

                return post;
            }
        }

        public async Task<Texture2D> FetchFinstagramImageAsync(string postId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Log in and connect to the game before opening Finstagram.");
            }

            if (string.IsNullOrWhiteSpace(postId))
            {
                throw new ArgumentException("A post ID is required.", nameof(postId));
            }

            using (var request = UnityWebRequestTexture.GetTexture(
                BuildApiUrl("api/finstagram/media/" + UnityWebRequest.EscapeURL(postId))))
            {
                request.SetRequestHeader("Authorization", "Bearer " + sessionToken);
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                EnsureRequestSucceeded(request);
                return DownloadHandlerTexture.GetContent(request);
            }
        }

        public Task SendLicenseActionAsync(string action, string objectiveId = null)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (action != "sync" && action != "start" && action != "complete")
            {
                throw new ArgumentException("Unsupported driving-license action.", nameof(action));
            }

            if (action == "complete" && string.IsNullOrWhiteSpace(objectiveId))
            {
                throw new ArgumentException("A driving-test checkpoint ID is required.", nameof(objectiveId));
            }

            return SendJsonAsync(new DriverLicenseActionPayload
            {
                type = "license",
                action = action,
                objectiveId = objectiveId
            });
        }

        public Task SendCityLawActionAsync(string action)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (action != "sync" && action != "surrender" && action != "lawyer")
            {
                throw new ArgumentException("Unsupported city-law action.", nameof(action));
            }

            return SendJsonAsync(new CityLawActionPayload
            {
                type = "law",
                action = action
            });
        }

        public Task SendPhoneActionAsync(string action, string phoneNumber = null, string callId = null)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (action != "sync" && action != "buySim" && action != "call" &&
                action != "accept" && action != "decline" && action != "hangup")
            {
                throw new ArgumentException("Unsupported phone action.", nameof(action));
            }

            if (action == "call" && string.IsNullOrWhiteSpace(phoneNumber))
            {
                throw new ArgumentException("Enter an in-game phone number.", nameof(phoneNumber));
            }

            if ((action == "accept" || action == "decline" || action == "hangup") &&
                string.IsNullOrWhiteSpace(callId))
            {
                throw new ArgumentException("An active call ID is required.", nameof(callId));
            }

            return SendJsonAsync(new PhoneActionPayload
            {
                type = "phone",
                action = action,
                phoneNumber = phoneNumber,
                callId = callId
            });
        }

        public Task RequestScooterBerozAsync()
        {
            return SendEconomyActionAsync("scooterBeroz", null, null, null, 0);
        }

        public Task SendSkinAsync(string skinId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (skinId != "urban_blue" &&
                skinId != "urban_red" &&
                skinId != "forest" &&
                skinId != "sand" &&
                skinId != "graphite" &&
                skinId != "violet")
            {
                throw new ArgumentException("Unsupported prototype player skin.", nameof(skinId));
            }

            return SendJsonAsync(new SkinPayload
            {
                type = "skin",
                skinId = skinId
            });
        }

        public Task StartJobAsync(string jobId)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                throw new ArgumentException("A job ID is required.", nameof(jobId));
            }

            return SendJobActionAsync("start", jobId, null);
        }

        public Task CompleteJobObjectiveAsync(string objectiveId)
        {
            if (string.IsNullOrWhiteSpace(objectiveId))
            {
                throw new ArgumentException("An objective ID is required.", nameof(objectiveId));
            }

            return SendJobActionAsync("complete", null, objectiveId);
        }

        public Task CancelActiveJobAsync()
        {
            return SendJobActionAsync("cancel", null, null);
        }

        private Task SendJobActionAsync(string action, string jobId, string objectiveId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (action != "start" && action != "complete" && action != "cancel")
            {
                throw new ArgumentException("Unsupported job action.", nameof(action));
            }

            return SendJsonAsync(new JobActionPayload
            {
                type = "job",
                action = action,
                jobId = jobId,
                objectiveId = objectiveId
            });
        }

        public Task SendInventoryActionAsync(
            string action,
            string itemId = null,
            int quantity = 0)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (action != "sync" && action != "buy" && action != "use" &&
                action != "deposit" && action != "withdraw")
            {
                throw new ArgumentException("Unsupported inventory action.", nameof(action));
            }

            if (action != "sync" &&
                (string.IsNullOrWhiteSpace(itemId) || quantity < 1))
            {
                throw new ArgumentException("Choose a valid item and quantity.");
            }

            return SendJsonAsync(new InventoryActionPayload
            {
                type = "inventory",
                action = action,
                itemId = itemId,
                quantity = quantity
            });
        }

        public Task SyncMissionStateAsync()
        {
            return SendMissionActionAsync("sync", null, null);
        }

        public Task StartMissionAsync(string missionId)
        {
            if (string.IsNullOrWhiteSpace(missionId))
            {
                throw new ArgumentException("A mission ID is required.", nameof(missionId));
            }

            return SendMissionActionAsync("start", missionId, null);
        }

        public Task CompleteMissionObjectiveAsync(string objectiveId)
        {
            if (string.IsNullOrWhiteSpace(objectiveId))
            {
                throw new ArgumentException("An objective ID is required.", nameof(objectiveId));
            }

            return SendMissionActionAsync("complete", null, objectiveId);
        }

        public Task CancelActiveMissionAsync()
        {
            return SendMissionActionAsync("cancel", null, null);
        }

        private Task SendMissionActionAsync(string action, string missionId, string objectiveId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            if (action != "sync" && action != "start" && action != "complete" && action != "cancel")
            {
                throw new ArgumentException("Unsupported mission action.", nameof(action));
            }

            return SendJsonAsync(new MissionActionPayload
            {
                type = "mission",
                action = action,
                missionId = missionId,
                objectiveId = objectiveId
            });
        }

        public Task BuyVehicleAsync(string vehicleId)
        {
            return SendEconomyActionAsync("buyVehicle", vehicleId, null, null, 0);
        }

        public Task SelectVehicleAsync(string vehicleId)
        {
            return SendEconomyActionAsync("selectVehicle", vehicleId, null, null, 0);
        }

        public Task BuyPropertyAsync(string propertyId)
        {
            return SendEconomyActionAsync("buyProperty", null, propertyId, null, 0);
        }

        public Task SelectPropertyAsync(string propertyId)
        {
            return SendEconomyActionAsync("selectProperty", null, propertyId, null, 0);
        }

        public Task SpawnActiveVehicleAsync()
        {
            return SendEconomyActionAsync("spawnVehicle", null, null, null, 0);
        }

        public Task StoreOwnedVehicleAsync()
        {
            return SendEconomyActionAsync("storeVehicle", null, null, null, 0);
        }

        public Task EnterActivePropertyAsync()
        {
            return SendEconomyActionAsync("enterProperty", null, null, null, 0);
        }

        public Task ExitCurrentPropertyAsync()
        {
            return SendEconomyActionAsync("exitProperty", null, null, null, 0);
        }

        public Task TransferCreditsAsync(string recipientDisplayName, int amount)
        {
            if (string.IsNullOrWhiteSpace(recipientDisplayName))
            {
                throw new ArgumentException("A recipient display name is required.", nameof(recipientDisplayName));
            }

            return SendEconomyActionAsync("transfer", null, null, recipientDisplayName.Trim(), amount);
        }

        private Task SendEconomyActionAsync(
            string action,
            string vehicleId,
            string propertyId,
            string recipientDisplayName,
            int amount)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            return SendJsonAsync(new EconomyActionPayload
            {
                type = "economy",
                action = action,
                vehicleId = vehicleId,
                propertyId = propertyId,
                recipientDisplayName = recipientDisplayName,
                amount = amount
            });
        }

        public Task CreateGroupJobAsync(string jobId)
        {
            return SendGroupJobActionAsync("create", jobId, null, null, null);
        }

        public Task InviteGroupMemberAsync(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("A nearby player's display name is required.", nameof(displayName));
            }

            return SendGroupJobActionAsync("invite", null, null, displayName.Trim(), null);
        }

        public Task AcceptGroupInviteAsync(string groupId)
        {
            return SendGroupJobActionAsync("accept", null, groupId, null, null);
        }

        public Task DeclineGroupInviteAsync()
        {
            return SendGroupJobActionAsync("decline", null, null, null, null);
        }

        public Task StartGroupJobAsync()
        {
            return SendGroupJobActionAsync("start", null, null, null, null);
        }

        public Task CompleteGroupJobObjectiveAsync(string objectiveId)
        {
            if (string.IsNullOrWhiteSpace(objectiveId))
            {
                throw new ArgumentException("A group objective ID is required.", nameof(objectiveId));
            }

            return SendGroupJobActionAsync("complete", null, null, null, objectiveId);
        }

        public Task LeaveGroupJobAsync()
        {
            return SendGroupJobActionAsync("leave", null, null, null, null);
        }

        public Task CancelGroupJobAsync()
        {
            return SendGroupJobActionAsync("cancel", null, null, null, null);
        }

        private Task SendGroupJobActionAsync(
            string action,
            string jobId,
            string groupId,
            string targetDisplayName,
            string objectiveId)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            return SendJsonAsync(new GroupJobActionPayload
            {
                type = "groupjob",
                action = action,
                jobId = jobId,
                groupId = groupId,
                targetDisplayName = targetDisplayName,
                objectiveId = objectiveId
            });
        }

        public Task<VoiceSessionDto> FetchVoiceSessionAsync()
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException(
                    "Join the game world before requesting voice access.");
            }

            return GetAuthorizedJsonAsync<VoiceSessionDto>("api/voice/session");
        }

        public Task ReportPlayerAsync(string targetPlayerId, string category)
        {
            return ReportPlayerAsync(targetPlayerId, category, "voice");
        }

        public async Task ReportPlayerAsync(
            string targetPlayerId,
            string category,
            string source)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException(
                    "Join the game world before reporting another player.");
            }

            if (string.IsNullOrWhiteSpace(targetPlayerId) ||
                !Guid.TryParse(targetPlayerId, out _) ||
                (category != "harassment" &&
                 category != "privacy" &&
                 category != "spam" &&
                 category != "other") ||
                (source != "voice" && source != "chat"))
            {
                throw new ArgumentException("The player report is invalid.");
            }

            await PostAuthorizedJsonAsync<ApiAcknowledgementDto>(
                "api/moderation/report",
                new ReportPayload
                {
                    targetPlayerId = targetPlayerId,
                    category = category,
                    source = source
                });
        }

        public async Task DisconnectAsync()
        {
            var current = socket;
            socket = null;

            joinCompletion?.TrySetCanceled();
            joinCompletion = null;

            if (current == null)
            {
                return;
            }

            current.OnOpen -= HandleSocketOpen;
            current.OnError -= HandleSocketError;
            current.OnClose -= HandleSocketClose;
            current.OnMessage -= HandleSocketMessage;

            try
            {
                await current.Close();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("WebSocket close warning: " + exception.Message);
            }
            finally
            {
                Disconnected?.Invoke("Local disconnect");
            }
        }

        public async Task LogoutAsync()
        {
            await DisconnectAsync();

            if (string.IsNullOrEmpty(sessionToken))
            {
                ClearSignedInState();
                return;
            }

            await PostAuthorizedEmptyAsync("api/auth/logout");
            sessionToken = null;
            ClearSignedInState();
        }

        private void SaveSessionInMemory(AuthSessionDto session)
        {
            if (session == null || string.IsNullOrEmpty(session.sessionToken))
            {
                throw new InvalidOperationException(
                    "The authentication server returned an invalid session.");
            }

            sessionToken = session.sessionToken;
            ClearSignedInState();
            CurrentProfile = session.profile;
        }

        private void ClearSignedInState()
        {
            CurrentProfile = null;
            CurrentCareer = null;
            CurrentEconomy = null;
            CurrentInventory = null;
            CurrentMission = null;
            CurrentDriverLicense = null;
            CurrentCityLaw = null;
            CurrentWorldId = "main";
            CurrentInteriorId = "outdoor";
        }

        private async Task<T> PostJsonAsync<T>(string path, object payload)
            where T : class
        {
            using (var request = new UnityWebRequest(
                BuildApiUrl(path),
                UnityWebRequest.kHttpVerbPOST))
            {
                var json = JsonUtility.ToJson(payload);
                request.uploadHandler = new UploadHandlerRaw(
                    Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");

                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                EnsureRequestSucceeded(request);

                var response = JsonUtility.FromJson<T>(
                    request.downloadHandler.text);

                if (response == null)
                {
                    throw new InvalidOperationException(
                        "The authentication server returned an empty response.");
                }

                return response;
            }
        }

        private async Task PostAuthorizedEmptyAsync(string path)
        {
            using (var request = new UnityWebRequest(
                BuildApiUrl(path),
                UnityWebRequest.kHttpVerbPOST))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader(
                    "Authorization",
                    "Bearer " + sessionToken);

                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                EnsureRequestSucceeded(request);
            }
        }

        private async Task<T> GetAuthorizedJsonAsync<T>(string path)
            where T : class
        {
            using (var request = new UnityWebRequest(
                BuildApiUrl(path),
                UnityWebRequest.kHttpVerbGET))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader(
                    "Authorization",
                    "Bearer " + sessionToken);

                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                EnsureRequestSucceeded(request);
                var response = JsonUtility.FromJson<T>(request.downloadHandler.text);
                if (response == null)
                {
                    throw new InvalidOperationException(
                        "The server returned an empty response.");
                }

                return response;
            }
        }

        private async Task<T> PostAuthorizedJsonAsync<T>(string path, object payload)
            where T : class
        {
            using (var request = new UnityWebRequest(
                BuildApiUrl(path),
                UnityWebRequest.kHttpVerbPOST))
            {
                var json = JsonUtility.ToJson(payload);
                request.uploadHandler = new UploadHandlerRaw(
                    Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader(
                    "Authorization",
                    "Bearer " + sessionToken);

                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                EnsureRequestSucceeded(request);
                var response = JsonUtility.FromJson<T>(request.downloadHandler.text);
                if (response == null)
                {
                    throw new InvalidOperationException(
                        "The server returned an empty response.");
                }

                return response;
            }
        }

        private static void EnsureRequestSucceeded(UnityWebRequest request)
        {
            if (request.result == UnityWebRequest.Result.Success)
            {
                return;
            }

            var detail = request.error;
            var body = request.downloadHandler != null
                ? request.downloadHandler.text
                : string.Empty;

            if (!string.IsNullOrEmpty(body))
            {
                try
                {
                    var problem = JsonUtility.FromJson<ApiProblemDto>(body);
                    if (problem != null && !string.IsNullOrEmpty(problem.detail))
                    {
                        detail = problem.detail;
                    }
                }
                catch
                {
                    // Keep the transport error if the response is not Problem Details JSON.
                }
            }

            throw new InvalidOperationException(
                "Server request failed (" + request.responseCode + "): " + detail);
        }

        private string BuildApiUrl(string path)
        {
            var baseUri = GetBaseUri();
            return new Uri(baseUri, path).AbsoluteUri;
        }

        private string BuildWebSocketUrl()
        {
            var baseUri = GetBaseUri();
            var builder = new UriBuilder(baseUri)
            {
                Scheme = baseUri.Scheme == "https" ? "wss" : "ws",
                Path = "/ws",
                Query = string.Empty,
                Fragment = string.Empty
            };

            return builder.Uri.AbsoluteUri;
        }

        public void SetApiBaseUrl(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("A server URL is required.", nameof(value));
            }

            apiBaseUrl = value.Trim();
            // Validate immediately so a typo is shown before the user presses Connect.
            GetBaseUri();
        }

        private Uri GetBaseUri()
        {
            if (string.IsNullOrWhiteSpace(apiBaseUrl))
            {
                throw new InvalidOperationException(
                    "Set the API base URL in the Unity Inspector.");
            }

            var normalized = apiBaseUrl.EndsWith("/")
                ? apiBaseUrl
                : apiBaseUrl + "/";

            var uri = new Uri(normalized, UriKind.Absolute);
            if (uri.Scheme != "https" &&
                !(uri.Scheme == "http" && uri.IsLoopback))
            {
                throw new InvalidOperationException(
                    "Remote game connections must use HTTPS/WSS. Plain HTTP is allowed only for localhost tests.");
            }

            return uri;
        }

        private async Task SendJsonAsync(object payload)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("The game server is not connected.");
            }

            await socket.SendText(JsonUtility.ToJson(payload));
        }

        private async Task RunSocketConnectionAsync(WebSocket current)
        {
            try
            {
                await current.Connect();
            }
            catch (Exception exception)
            {
                joinCompletion?.TrySetException(exception);
                Error?.Invoke(exception.Message);
            }
        }

        private async void HandleSocketOpen()
        {
            try
            {
                await SendJsonAsync(new JoinPayload
                {
                    type = "join",
                    sessionToken = sessionToken
                });
            }
            catch (Exception exception)
            {
                joinCompletion?.TrySetException(exception);
                Error?.Invoke(exception.Message);
            }
        }

        private void HandleSocketError(string error)
        {
            joinCompletion?.TrySetException(
                new InvalidOperationException(error));
            Error?.Invoke(error);
        }

        private void HandleSocketClose(WebSocketCloseCode closeCode)
        {
            if (joinCompletion != null && !joinCompletion.Task.IsCompleted)
            {
                joinCompletion.TrySetException(
                    new InvalidOperationException(
                        "The server closed the connection before confirming the join: " +
                        closeCode));
            }

            Disconnected?.Invoke(closeCode.ToString());
        }

        private void HandleSocketMessage(byte[] bytes)
        {
            try
            {
                var json = Encoding.UTF8.GetString(bytes);
                var message = JsonUtility.FromJson<ServerMessageDto>(json);

                if (message == null)
                {
                    Error?.Invoke("The server sent an unreadable message.");
                    return;
                }

                if (message.type == "error")
                {
                    var detail = string.IsNullOrEmpty(message.message)
                        ? message.code
                        : message.message;

                    joinCompletion?.TrySetException(
                        new InvalidOperationException(detail));
                    Error?.Invoke(detail);
                }
                else if (message.type == "welcome")
                {
                    if (message.player != null)
                    {
                        CurrentWorldId = message.player.worldId ?? "main";
                        CurrentInteriorId = message.player.interiorId ?? "outdoor";
                    }
                    joinCompletion?.TrySetResult(true);
                    Connected?.Invoke();
                }

                if (message.type == "propertyTransition")
                {
                    CurrentWorldId = message.worldId ?? "main";
                    CurrentInteriorId = message.interiorId ?? "outdoor";
                }

                if (message.type == "careerState" && message.career != null)
                {
                    CurrentCareer = message.career;
                }
                else if (message.type == "economyState" && message.economy != null)
                {
                    CurrentEconomy = message.economy;
                }
                else if (message.type == "inventoryState" && message.inventory != null)
                {
                    CurrentInventory = message.inventory;
                }
                else if (message.type == "missionState" && message.mission != null)
                {
                    CurrentMission = message.mission;
                }

                else if (message.type == "licenseState" && message.driverLicense != null)
                {
                    CurrentDriverLicense = message.driverLicense;
                }
                else if (message.type == "lawState" && message.law != null)
                {
                    CurrentCityLaw = message.law;
                }

                ServerMessageReceived?.Invoke(message);
            }
            catch (Exception exception)
            {
                Error?.Invoke("Could not parse a server message: " + exception.Message);
            }
        }

        private async void OnDestroy()
        {
            await DisconnectAsync();
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        [Serializable]
        private sealed class RegisterPayload
        {
            public string userName;
            public string displayName;
            public string password;
        }

        [Serializable]
        private sealed class LoginPayload
        {
            public string userName;
            public string password;
        }

        [Serializable]
        private sealed class JoinPayload
        {
            public string type;
            public string sessionToken;
        }

        [Serializable]
        private sealed class MovePayload
        {
            public string type;
            public float x;
            public float y;
            public float z;
            public float heading;
            public string worldId;
            public string interiorId;
            public string vehicleNetworkId;
        }

        [Serializable]
        private sealed class VehicleMovePayload
        {
            public string type;
            public string vehicleNetworkId;
            public float x;
            public float y;
            public float z;
            public float heading;
            public float speedKph;
        }

        [Serializable]
        private sealed class EmotePayload
        {
            public string type;
            public string emoteId;
        }

        [Serializable]
        private sealed class DriverLicenseActionPayload
        {
            public string type;
            public string action;
            public string objectiveId;
        }

        [Serializable]
        private sealed class CityLawActionPayload
        {
            public string type;
            public string action;
        }

        [Serializable]
        private sealed class FinstagramProfilePayload
        {
            public string handle;
            public string bio;
        }

        [Serializable]
        private sealed class PhoneActionPayload
        {
            public string type;
            public string action;
            public string phoneNumber;
            public string callId;
        }

        [Serializable]
        private sealed class SkinPayload
        {
            public string type;
            public string skinId;
        }

        [Serializable]
        private sealed class JobActionPayload
        {
            public string type;
            public string action;
            public string jobId;
            public string objectiveId;
        }

        [Serializable]
        private sealed class ChatPayload
        {
            public string type;
            public string text;
        }

        [Serializable]
        private sealed class InventoryActionPayload
        {
            public string type;
            public string action;
            public string itemId;
            public int quantity;
        }

        [Serializable]
        private sealed class MissionActionPayload
        {
            public string type;
            public string action;
            public string missionId;
            public string objectiveId;
        }

        [Serializable]
        private sealed class EconomyActionPayload
        {
            public string type;
            public string action;
            public string vehicleId;
            public string propertyId;
            public string recipientDisplayName;
            public int amount;
        }

        [Serializable]
        private sealed class GroupJobActionPayload
        {
            public string type;
            public string action;
            public string jobId;
            public string groupId;
            public string targetDisplayName;
            public string objectiveId;
        }

        [Serializable]
        private sealed class ReportPayload
        {
            public string targetPlayerId;
            public string category;
            public string source;
        }
    }

    [Serializable]
    public sealed class DriverLicenseDto
    {
        public bool hasDriverLicense;
        public string licenseIssuedAtUtc;
        public bool testInProgress;
        public int nextObjectiveIndex;
        public int objectiveCount;
        public string nextObjectiveId;
        public string nextObjectiveDescription;
        public float nextObjectiveX;
        public float nextObjectiveY;
        public float nextObjectiveZ;
        public float nextObjectiveRadius;
        public string nextObjectiveAvailableAtUtc;
    }

    [Serializable]
    public sealed class FinstagramLikePayload
    {
    }

    [Serializable]
    public sealed class FinstagramFollowPayload
    {
    }

    [Serializable]
    public sealed class FinstagramFollowDto
    {
        public bool isFollowing;
    }

    [Serializable]
    public sealed class FinstagramCommentPayload
    {
        public string text;
    }

    [Serializable]
    public sealed class FinstagramCommentsDto
    {
        public FinstagramCommentDto[] comments;
    }

    [Serializable]
    public sealed class FinstagramCommentDto
    {
        public string commentId;
        public string postId;
        public string handle;
        public string text;
        public string createdAtUtc;
    }

    [Serializable]
    public sealed class FinstagramProfileDto
    {
        public string handle;
        public string bio;
        public string createdAtUtc;
    }

    [Serializable]
    public sealed class FinstagramPostDto
    {
        public string postId;
        public string handle;
        public string caption;
        public string createdAtUtc;
        public int likeCount;
        public bool likedByCurrentUser;
        public int commentCount;
        public bool isFollowingAuthor;
    }

    [Serializable]
    public sealed class FinstagramFeedDto
    {
        public FinstagramProfileDto profile;
        public FinstagramPostDto[] posts;
    }

    [Serializable]
    public sealed class CareerStateDto
    {
        public int walletBalance;
        public string activeJobId;
        public string activeJobTitle;
        public int nextObjectiveIndex;
        public int objectiveCount;
        public string nextObjectiveId;
        public string nextObjectiveDescription;
        public float nextObjectiveX;
        public float nextObjectiveY;
        public float nextObjectiveZ;
        public float nextObjectiveRadius;
        public string nextObjectiveAvailableAtUtc;
        public int completedJobs;
    }

    [Serializable]
    public sealed class EconomyStateDto
    {
        public int walletBalance;
        public string[] ownedVehicleIds;
        public string activeVehicleId;
        public string[] ownedPropertyIds;
        public string activePropertyId;
    }

    [Serializable]
    public sealed class InventoryItemDto
    {
        public string itemId;
        public string displayName;
        public int quantity;
    }

    [Serializable]
    public sealed class InventoryStateDto
    {
        public int walletBalance;
        public string storagePropertyId;
        public InventoryItemDto[] inventoryItems;
        public InventoryItemDto[] storageItems;
        public int storageCapacity;
        public int storageUsed;
        public int health;
        public int hunger;
        public int hydration;
        public int energy;
        public bool flashlightEnabled;
    }

    [Serializable]
    public sealed class MissionStateDto
    {
        public int walletBalance;
        public string activeMissionId;
        public string activeMissionTitle;
        public string activeMissionDescription;
        public int nextObjectiveIndex;
        public int objectiveCount;
        public string nextObjectiveId;
        public string nextObjectiveDescription;
        public float nextObjectiveX;
        public float nextObjectiveY;
        public float nextObjectiveZ;
        public float nextObjectiveRadius;
        public string nextObjectiveAvailableAtUtc;
        public string[] completedMissionIds;
        public string lastCompletedMissionId;
    }

    [Serializable]
    public sealed class VehicleStateDto
    {
        public string vehicleNetworkId;
        public string ownerPlayerId;
        public string ownerDisplayName;
        public string vehicleId;
        public float x;
        public float y;
        public float z;
        public float heading;
        public float speedKph;
        public string worldId;
        public string interiorId;
    }

    [Serializable]
    public sealed class GroupMemberDto
    {
        public string playerId;
        public string displayName;
    }

    [Serializable]
    public sealed class VoiceSessionDto
    {
        public string serverUrl;
        public string participantToken;
        public string roomName;
        public string expiresAtUtc;
        public float proximityRadius;
        public bool autoSubscribe;
    }

    [Serializable]
    internal sealed class ApiAcknowledgementDto
    {
        public bool accepted;
    }

    [Serializable]
    public sealed class AuthSessionDto
    {
        public string sessionToken;
        public string expiresAtUtc;
        public AccountProfileDto profile;
    }

    [Serializable]
    public sealed class AccountProfileDto
    {
        public string accountId;
        public string userName;
        public string displayName;
        public string createdAtUtc;
    }

    [Serializable]
    public sealed class PlayerStateDto
    {
        public string playerId;
        public string displayName;
        public float x;
        public float y;
        public float z;
        public float heading;
        public string worldId;
        public string interiorId;
        public string activeEmote;
        public string skinId;
    }

    [Serializable]
    public sealed class CityLawStateDto
    {
        public int activeCitations;
        public int totalCitations;
        public int wantedLevel;
        public bool isDetained;
        public string detentionUntilUtc;
        public int sentenceSeconds;
        public int remainingSeconds;
        public bool lawyerAppealAvailable;
    }

    [Serializable]
    public sealed class ServerMessageDto
    {
        public string type;
        public string code;
        public string message;
        public string action;
        public string propertyId;
        public string worldId;
        public string interiorId;
        public float x;
        public float y;
        public float z;
        public string playerId;
        public string emoteId;
        public string displayName;
        public string chatText;
        public string sentAtUtc;
        public PlayerStateDto player;
        public PlayerStateDto[] players;
        public string startedAtUtc;
        public int maxPlayers;
        public int protocolVersion;
        public CareerStateDto career;
        public EconomyStateDto economy;
        public InventoryStateDto inventory;
        public MissionStateDto mission;
        public DriverLicenseDto driverLicense;
        public CityLawStateDto law;
        public bool missionCompleted;
        public string vehicleId;
        public string vehicleNetworkId;
        public string ownerPlayerId;
        public string ownerDisplayName;
        public float speedKph;
        public VehicleStateDto vehicle;
        public VehicleStateDto[] vehicles;
        public float spawnX;
        public float spawnY;
        public float spawnZ;
        public float heading;
        public string groupId;
        public string jobId;
        public string jobTitle;
        public string leaderPlayerId;
        public string leaderDisplayName;
        public string objectiveId;
        public string objectiveDescription;
        public float objectiveX;
        public float objectiveY;
        public float objectiveZ;
        public float objectiveRadius;
        public int nextObjectiveIndex;
        public int objectiveCount;
        public bool started;
        public bool completed;
        public int amount;
        public string fromPlayerId;
        public string fromDisplayName;
        public string expiresAtUtc;
        public GroupMemberDto[] members;
        public int rewardPaid;
        public bool jobCompleted;
        public string notice;
        public bool hasSim;
        public string phoneNumber;
        public string callId;
        public string callerDisplayName;
        public string recipientDisplayName;
        public string otherPlayerDisplayName;
        public string status;
        public string reason;
    }

    [Serializable]
    internal sealed class ApiProblemDto
    {
        public string title;
        public string detail;
        public int status;
    }
}
