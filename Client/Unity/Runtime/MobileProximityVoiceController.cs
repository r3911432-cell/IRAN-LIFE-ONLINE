using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using LiveKit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Optional proximity voice controller. The microphone is requested and opened
    /// only while the player holds the push-to-talk control.
    /// </summary>
    public sealed class MobileProximityVoiceController : MonoBehaviour
    {
        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private float speakerMinDistance = 2f;
        [SerializeField] private float speakerMaxDistance = 35f;

        private readonly Dictionary<Guid, PlayerStateDto> playerStates =
            new Dictionary<Guid, PlayerStateDto>();
        private readonly Dictionary<string, RemoteVoiceTrack> remoteTracks =
            new Dictionary<string, RemoteVoiceTrack>(StringComparer.Ordinal);
        private readonly HashSet<Guid> mutedPlayers = new HashSet<Guid>();

        private Room voiceRoom;
        private VoiceSessionDto voiceSession;
        private MicrophoneSource microphoneSource;
        private LocalAudioTrack localAudioTrack;
        private GameObject microphoneObject;

        private RectTransform panel;
        private Text statusLabel;
        private Text talkStateLabel;
        private Button joinButton;
        private Button leaveButton;
        private Button muteButton;
        private Button reportButton;
        private RectTransform reportPanel;

        private Guid lastSpeakerId;
        private bool voiceConnecting;
        private bool voiceConnected;
        private bool permissionRequestInProgress;
        private bool microphonePublishing;
        private bool microphoneCapturing;
        private bool microphoneUnpublishing;
        private bool pushToTalkHeld;
        private bool reportInProgress;

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            BuildVoiceUi();

            if (client == null)
            {
                SetStatus("Game connection is not available.");
                SetVoiceButtons(false);
                return;
            }

            client.ServerMessageReceived += HandleGameMessage;
            client.Disconnected += HandleGameDisconnected;
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.ServerMessageReceived -= HandleGameMessage;
                client.Disconnected -= HandleGameDisconnected;
            }

            StopMicrophoneCapture();
            DisposeRemoteTracks();

            if (voiceRoom != null)
            {
                voiceRoom.TrackSubscribed -= HandleTrackSubscribed;
                voiceRoom.TrackUnsubscribed -= HandleTrackUnsubscribed;
                voiceRoom.ActiveSpeakersChanged -= HandleActiveSpeakersChanged;
                voiceRoom.Disconnect();
                voiceRoom.Dispose();
                voiceRoom = null;
            }

            if (microphoneSource != null)
            {
                microphoneSource.Dispose();
                microphoneSource = null;
            }

            if (microphoneObject != null)
            {
                Destroy(microphoneObject);
                microphoneObject = null;
            }
        }

        private void BuildVoiceUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();

            MobileUiFactory.CreateButton(
                canvas.transform,
                "Voice Panel Toggle",
                "VOICE",
                new Vector2(160f, 64f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-30f, -28f),
                TogglePanel,
                23);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Proximity Voice Panel",
                new Vector2(540f, 390f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-30f, -108f),
                new Color(0.025f, 0.045f, 0.062f, 0.96f));

            MobileUiFactory.CreateText(
                panel,
                "Voice Heading",
                "PROXIMITY VOICE",
                27,
                TextAnchor.MiddleLeft,
                new Vector2(490f, 48f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(22f, -18f),
                Color.white);

            statusLabel = MobileUiFactory.CreateText(
                panel,
                "Voice Status",
                "Voice is optional. Join only when you are ready.",
                18,
                TextAnchor.MiddleLeft,
                new Vector2(490f, 56f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(22f, -70f),
                new Color(0.72f, 0.82f, 0.88f));

            joinButton = MobileUiFactory.CreateButton(
                panel,
                "Voice Join",
                "JOIN VOICE",
                new Vector2(225f, 64f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(22f, -145f),
                () => _ = JoinVoiceAsync(),
                22);

            leaveButton = MobileUiFactory.CreateButton(
                panel,
                "Voice Leave",
                "LEAVE VOICE",
                new Vector2(225f, 64f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-22f, -145f),
                LeaveVoice,
                22);

            muteButton = MobileUiFactory.CreateButton(
                panel,
                "Voice Mute Last Speaker",
                "MUTE LAST",
                new Vector2(225f, 64f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(22f, -220f),
                ToggleMuteLastSpeaker,
                22);

            reportButton = MobileUiFactory.CreateButton(
                panel,
                "Voice Report Last Speaker",
                "REPORT LAST",
                new Vector2(225f, 64f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-22f, -220f),
                ToggleReportMenu,
                22);

            talkStateLabel = MobileUiFactory.CreateText(
                panel,
                "Voice Privacy Note",
                "Microphone is off until you hold the talk button.",
                15,
                TextAnchor.MiddleLeft,
                new Vector2(490f, 38f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(22f, 20f),
                new Color(0.62f, 0.72f, 0.80f));

            reportPanel = MobileUiFactory.CreatePanel(
                panel,
                "Voice Report Categories",
                new Vector2(490f, 170f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -14f),
                new Color(0.045f, 0.065f, 0.085f, 0.99f));

            MobileUiFactory.CreateText(
                reportPanel,
                "Voice Report Heading",
                "REPORT LAST SPEAKER",
                20,
                TextAnchor.MiddleCenter,
                new Vector2(450f, 38f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -12f),
                Color.white);

            CreateReportCategoryButton("Harassment", "harassment", -112f, -72f);
            CreateReportCategoryButton("Privacy", "privacy", 112f, -72f);
            CreateReportCategoryButton("Spam", "spam", -112f, -122f);
            CreateReportCategoryButton("Other", "other", 112f, -122f);
            reportPanel.gameObject.SetActive(false);

            var talkButton = MobileUiFactory.CreateButton(
                canvas.transform,
                "Push To Talk Button",
                "HOLD TO TALK",
                new Vector2(260f, 92f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-250f, 34f),
                () => { },
                24);

            var pointerSurface = talkButton.gameObject.AddComponent<VoiceTalkPointerSurface>();
            pointerSurface.Initialize(this);

            panel.gameObject.SetActive(false);
            SetVoiceButtons(false);
        }

        private void CreateReportCategoryButton(
            string label,
            string category,
            float x,
            float y)
        {
            MobileUiFactory.CreateButton(
                reportPanel,
                "Voice Report " + category,
                label,
                new Vector2(205f, 42f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(x, y),
                () => _ = ReportLastSpeakerAsync(category),
                18);
        }

        private void TogglePanel()
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            }
        }

        public void BeginPushToTalk()
        {
            if (pushToTalkHeld)
            {
                return;
            }

            pushToTalkHeld = true;
            if (!voiceConnected)
            {
                SetStatus("Join voice first. Your microphone is still off.");
                pushToTalkHeld = false;
                return;
            }

            talkStateLabel.text = "Microphone request: waiting for permission...";
            if (!microphonePublishing && !permissionRequestInProgress)
            {
                StartCoroutine(PrepareAndPublishMicrophone());
            }
            else if (microphonePublishing && !microphoneCapturing && !microphoneUnpublishing)
            {
                StartMicrophoneCapture();
            }
        }

        public void EndPushToTalk()
        {
            pushToTalkHeld = false;
            StopMicrophoneCapture();
            if (microphonePublishing && !microphoneUnpublishing)
            {
                StartCoroutine(StopAndUnpublishMicrophone());
            }

            if (talkStateLabel != null)
            {
                talkStateLabel.text = "Microphone is off. Hold the button to speak.";
            }
        }

        private async Task JoinVoiceAsync()
        {
            if (voiceConnecting || voiceConnected)
            {
                return;
            }

            if (client == null || !client.IsConnected)
            {
                SetStatus("Connect to the game world before joining voice.");
                return;
            }

            voiceConnecting = true;
            joinButton.interactable = false;
            SetStatus("Requesting a short-lived voice connection...");

            try
            {
                voiceSession = await client.FetchVoiceSessionAsync();
                if (voiceSession == null ||
                    string.IsNullOrWhiteSpace(voiceSession.serverUrl) ||
                    string.IsNullOrWhiteSpace(voiceSession.participantToken))
                {
                    throw new InvalidOperationException("The voice server returned an invalid session.");
                }

                voiceRoom = new Room();
                voiceRoom.TrackSubscribed += HandleTrackSubscribed;
                voiceRoom.TrackUnsubscribed += HandleTrackUnsubscribed;
                voiceRoom.ActiveSpeakersChanged += HandleActiveSpeakersChanged;

                var options = new RoomOptions
                {
                    AutoSubscribe = voiceSession.autoSubscribe
                };

                var connect = voiceRoom.Connect(
                    voiceSession.serverUrl,
                    voiceSession.participantToken,
                    options);

                while (!connect.IsDone)
                {
                    await Task.Yield();
                }

                if (connect.IsError)
                {
                    throw new InvalidOperationException("Could not connect to the voice server.");
                }

                voiceConnected = true;
                SetStatus(
                    "Voice connected. Nearby voice range: " +
                    Mathf.RoundToInt(voiceSession.proximityRadius) + " units.");
                SetVoiceButtons(true);
            }
            catch (Exception exception)
            {
                SetStatus("Voice unavailable: " + exception.Message);
                CleanupVoiceRoom();
            }
            finally
            {
                voiceConnecting = false;
                if (joinButton != null)
                {
                    joinButton.interactable = true;
                }
            }
        }

        private IEnumerator PrepareAndPublishMicrophone()
        {
            if (permissionRequestInProgress)
            {
                yield break;
            }

            permissionRequestInProgress = true;

            var permission = Application.RequestUserAuthorization(
                UserAuthorization.Microphone);
            yield return permission;

            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                permissionRequestInProgress = false;
                pushToTalkHeld = false;
                talkStateLabel.text = "Microphone permission was not granted.";
                yield break;
            }

            if (!voiceConnected || voiceRoom == null || !pushToTalkHeld)
            {
                permissionRequestInProgress = false;
                yield break;
            }

            var devices = Microphone.devices;
            if (devices == null || devices.Length == 0)
            {
                permissionRequestInProgress = false;
                pushToTalkHeld = false;
                talkStateLabel.text = "No microphone was found.";
                yield break;
            }

            PublishTrackInstruction publish = null;
            try
            {
                microphoneObject = new GameObject("IRAN-LIFE-ONLINE Voice Microphone");
                var processing = new AudioProcessingOptions
                {
                    EchoCancellation = true,
                    NoiseSuppression = true,
                    AutoGainControl = true
                };
                microphoneSource = new MicrophoneSource(
                    devices[0],
                    microphoneObject,
                    processing);

                localAudioTrack = LocalAudioTrack.CreateAudioTrack(
                    "ilo-microphone",
                    microphoneSource,
                    voiceRoom);

                var publishOptions = new TrackPublishOptions
                {
                    AudioEncoding = new AudioEncoding { MaxBitrate = 64000 },
                    Source = TrackSource.SourceMicrophone
                };

                publish = voiceRoom.LocalParticipant.PublishTrack(
                    localAudioTrack,
                    publishOptions);
            }
            catch (Exception exception)
            {
                permissionRequestInProgress = false;
                HandleMicrophoneSetupFailure(exception);
                yield break;
            }

            // Do not wrap Unity yield instructions in try/catch: C# iterators do not
            // permit yielding from a try block that has catch clauses.
            yield return publish;
            permissionRequestInProgress = false;

            if (publish.IsError)
            {
                HandleMicrophoneSetupFailure(
                    new InvalidOperationException("The voice server rejected the microphone track."));
                yield break;
            }

            if (!voiceConnected || voiceRoom == null)
            {
                pushToTalkHeld = false;
                HandleMicrophoneSetupFailure(
                    new InvalidOperationException("The voice room closed during microphone setup."));
                yield break;
            }

            microphonePublishing = true;
            if (pushToTalkHeld)
            {
                StartMicrophoneCapture();
            }
            else
            {
                StartCoroutine(StopAndUnpublishMicrophone());
            }
        }

        private void HandleMicrophoneSetupFailure(Exception exception)
        {
            pushToTalkHeld = false;
            microphonePublishing = false;
            microphoneCapturing = false;
            talkStateLabel.text = "Could not start microphone: " + exception.Message;
            Debug.LogWarning("LiveKit microphone setup failed: " + exception.Message, this);

            if (microphoneSource != null)
            {
                microphoneSource.Dispose();
                microphoneSource = null;
            }

            if (microphoneObject != null)
            {
                Destroy(microphoneObject);
                microphoneObject = null;
            }

            localAudioTrack = null;
        }

        private IEnumerator StopAndUnpublishMicrophone()
        {
            if (microphoneUnpublishing)
            {
                yield break;
            }

            microphoneUnpublishing = true;
            StopMicrophoneCapture();

            UnpublishTrackInstruction unpublish = null;
            try
            {
                if (voiceRoom != null &&
                    localAudioTrack != null &&
                    voiceRoom.LocalParticipant != null)
                {
                    unpublish = voiceRoom.LocalParticipant.UnpublishTrack(
                        localAudioTrack,
                        stopOnUnpublish: false);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    "LiveKit microphone unpublish warning: " + exception.Message,
                    this);
            }

            if (unpublish != null)
            {
                yield return unpublish;
            }

            if (microphoneSource != null)
            {
                microphoneSource.Dispose();
                microphoneSource = null;
            }

            if (microphoneObject != null)
            {
                Destroy(microphoneObject);
                microphoneObject = null;
            }

            localAudioTrack = null;
            microphonePublishing = false;
            microphoneUnpublishing = false;

            if (pushToTalkHeld && voiceConnected)
            {
                StartCoroutine(PrepareAndPublishMicrophone());
            }
        }

        private void StartMicrophoneCapture()
        {
            if (!voiceConnected ||
                !microphonePublishing ||
                microphoneSource == null ||
                microphoneCapturing ||
                !pushToTalkHeld)
            {
                return;
            }

            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                talkStateLabel.text = "Grant microphone permission to speak.";
                pushToTalkHeld = false;
                return;
            }

            try
            {
                microphoneSource.Start();
                microphoneCapturing = true;
                talkStateLabel.text = "MICROPHONE ON · RELEASE TO MUTE";
            }
            catch (Exception exception)
            {
                pushToTalkHeld = false;
                talkStateLabel.text = "Microphone could not start.";
                Debug.LogWarning("LiveKit microphone start failed: " + exception.Message, this);
            }
        }

        private void StopMicrophoneCapture()
        {
            if (!microphoneCapturing || microphoneSource == null)
            {
                return;
            }

            try
            {
                microphoneSource.Stop();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("LiveKit microphone stop warning: " + exception.Message, this);
            }

            microphoneCapturing = false;
        }

        private void LeaveVoice()
        {
            pushToTalkHeld = false;
            StopMicrophoneCapture();
            CleanupVoiceRoom();
            SetStatus("You left proximity voice.");
        }

        private void CleanupVoiceRoom()
        {
            voiceConnected = false;
            microphonePublishing = false;
            microphoneUnpublishing = false;
            voiceConnecting = false;

            if (voiceRoom != null)
            {
                voiceRoom.TrackSubscribed -= HandleTrackSubscribed;
                voiceRoom.TrackUnsubscribed -= HandleTrackUnsubscribed;
                voiceRoom.ActiveSpeakersChanged -= HandleActiveSpeakersChanged;
                voiceRoom.Disconnect();
                voiceRoom.Dispose();
                voiceRoom = null;
            }

            DisposeRemoteTracks();

            if (microphoneSource != null)
            {
                microphoneSource.Dispose();
                microphoneSource = null;
            }

            if (microphoneObject != null)
            {
                Destroy(microphoneObject);
                microphoneObject = null;
            }

            localAudioTrack = null;
            SetVoiceButtons(false);
        }

        private void HandleActiveSpeakersChanged(List<Participant> speakers)
        {
            if (speakers == null)
            {
                return;
            }

            foreach (var speaker in speakers)
            {
                if (speaker != null &&
                    Guid.TryParse(speaker.Identity, out var speakerId) &&
                    HasActiveTrackFor(speakerId))
                {
                    lastSpeakerId = speakerId;
                    UpdateSpeakerControls();
                    return;
                }
            }
        }

        private void HandleTrackSubscribed(
            IRemoteTrack track,
            RemoteTrackPublication publication,
            RemoteParticipant participant)
        {
            if (track is not RemoteAudioTrack remoteAudioTrack ||
                participant == null ||
                !Guid.TryParse(participant.Identity, out var playerId))
            {
                return;
            }

            if (remoteTracks.ContainsKey(track.Sid))
            {
                return;
            }

            var anchor = new GameObject("Voice Speaker " + playerId.ToString("N"));
            var position = GetPlayerPosition(playerId);
            anchor.transform.position = position;

            var audioSource = anchor.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = Mathf.Max(0.1f, speakerMinDistance);
            audioSource.maxDistance = Mathf.Max(audioSource.minDistance + 1f, speakerMaxDistance);
            audioSource.dopplerLevel = 0f;
            audioSource.mute = mutedPlayers.Contains(playerId);

            var stream = new AudioStream(remoteAudioTrack, audioSource);
            remoteTracks[track.Sid] = new RemoteVoiceTrack(
                playerId,
                anchor.transform,
                audioSource,
                stream);

            lastSpeakerId = playerId;
            SetStatus("Hearing a nearby player.");
            UpdateSpeakerControls();
        }

        private void HandleTrackUnsubscribed(
            IRemoteTrack track,
            RemoteTrackPublication publication,
            RemoteParticipant participant)
        {
            RemoveRemoteTrack(track.Sid);
        }

        private void RemoveRemoteTrack(string sid)
        {
            if (string.IsNullOrWhiteSpace(sid) ||
                !remoteTracks.TryGetValue(sid, out var remote))
            {
                return;
            }

            remoteTracks.Remove(sid);
            remote.Stream.Dispose();

            if (remote.Anchor != null)
            {
                Destroy(remote.Anchor.gameObject);
            }

            if (!HasActiveTrackFor(remote.PlayerId))
            {
                mutedPlayers.Remove(remote.PlayerId);
            }

            UpdateSpeakerControls();
        }

        private void DisposeRemoteTracks()
        {
            foreach (var remote in remoteTracks.Values)
            {
                remote.Stream.Dispose();
                if (remote.Anchor != null)
                {
                    Destroy(remote.Anchor.gameObject);
                }
            }

            remoteTracks.Clear();
        }

        private bool HasActiveTrackFor(Guid playerId)
        {
            foreach (var remote in remoteTracks.Values)
            {
                if (remote.PlayerId == playerId)
                {
                    return true;
                }
            }

            return false;
        }

        private void ToggleMuteLastSpeaker()
        {
            if (lastSpeakerId == Guid.Empty || !HasActiveTrackFor(lastSpeakerId))
            {
                SetStatus("No nearby speaker is available to mute.");
                return;
            }

            var isMuted = !mutedPlayers.Contains(lastSpeakerId);
            if (isMuted)
            {
                mutedPlayers.Add(lastSpeakerId);
            }
            else
            {
                mutedPlayers.Remove(lastSpeakerId);
            }

            foreach (var remote in remoteTracks.Values)
            {
                if (remote.PlayerId == lastSpeakerId)
                {
                    remote.Source.mute = isMuted;
                }
            }

            SetStatus(isMuted ? "Last speaker muted on this device." : "Last speaker unmuted.");
            UpdateSpeakerControls();
        }

        private void ToggleReportMenu()
        {
            if (lastSpeakerId == Guid.Empty || !HasActiveTrackFor(lastSpeakerId))
            {
                SetStatus("No nearby speaker is available to report.");
                return;
            }

            if (reportPanel != null)
            {
                reportPanel.gameObject.SetActive(!reportPanel.gameObject.activeSelf);
            }
        }

        private async Task ReportLastSpeakerAsync(string category)
        {
            if (reportInProgress ||
                lastSpeakerId == Guid.Empty ||
                !HasActiveTrackFor(lastSpeakerId))
            {
                return;
            }

            if (client == null || !client.IsConnected)
            {
                SetStatus("Reconnect to the game before reporting.");
                return;
            }

            reportInProgress = true;
            try
            {
                await client.ReportPlayerAsync(lastSpeakerId.ToString("D"), category);
                if (reportPanel != null)
                {
                    reportPanel.gameObject.SetActive(false);
                }
                SetStatus("Report saved for review. No audio was recorded.");
            }
            catch (Exception exception)
            {
                SetStatus("Report could not be sent: " + exception.Message);
            }
            finally
            {
                reportInProgress = false;
            }
        }

        private void HandleGameMessage(ServerMessageDto message)
        {
            if (message == null)
            {
                return;
            }

            switch (message.type)
            {
                case "worldSnapshot":
                    playerStates.Clear();
                    if (message.players != null)
                    {
                        foreach (var player in message.players)
                        {
                            SavePlayerState(player);
                        }
                    }
                    break;

                case "playerJoined":
                case "playerMoved":
                case "playerSkinChanged":
                    SavePlayerState(message.player);
                    break;

                case "playerLeft":
                    if (Guid.TryParse(message.playerId, out var leftPlayerId))
                    {
                        playerStates.Remove(leftPlayerId);
                        mutedPlayers.Remove(leftPlayerId);
                    }
                    break;
            }
        }

        private void SavePlayerState(PlayerStateDto state)
        {
            if (state == null ||
                !Guid.TryParse(state.playerId, out var playerId))
            {
                return;
            }

            playerStates[playerId] = state;
        }

        private Vector3 GetPlayerPosition(Guid playerId)
        {
            if (playerStates.TryGetValue(playerId, out var state))
            {
                return new Vector3(state.x, state.y, state.z);
            }

            return transform.position;
        }

        private void HandleGameDisconnected(string reason)
        {
            LeaveVoice();
            SetStatus("Game disconnected. Voice has been left.");
            playerStates.Clear();
        }

        private void Update()
        {
            foreach (var remote in remoteTracks.Values)
            {
                if (remote.Anchor != null)
                {
                    remote.Anchor.position = GetPlayerPosition(remote.PlayerId);
                }
            }
        }

        private void SetVoiceButtons(bool connected)
        {
            if (joinButton != null)
            {
                joinButton.interactable = !connected;
            }

            if (leaveButton != null)
            {
                leaveButton.interactable = connected;
            }

            if (muteButton != null)
            {
                muteButton.interactable = connected && lastSpeakerId != Guid.Empty;
            }

            if (reportButton != null)
            {
                reportButton.interactable = connected && lastSpeakerId != Guid.Empty;
            }
        }

        private void UpdateSpeakerControls()
        {
            var hasSpeaker = lastSpeakerId != Guid.Empty &&
                             HasActiveTrackFor(lastSpeakerId);

            if (muteButton != null)
            {
                muteButton.interactable = voiceConnected && hasSpeaker;
                muteButton.GetComponentInChildren<Text>().text =
                    hasSpeaker && mutedPlayers.Contains(lastSpeakerId)
                        ? "UNMUTE LAST"
                        : "MUTE LAST";
            }

            if (reportButton != null)
            {
                reportButton.interactable = voiceConnected && hasSpeaker;
            }
        }

        private void SetStatus(string value)
        {
            if (statusLabel != null)
            {
                statusLabel.text = value;
            }
        }

        private sealed class RemoteVoiceTrack
        {
            public Guid PlayerId { get; }
            public Transform Anchor { get; }
            public AudioSource Source { get; }
            public AudioStream Stream { get; }

            public RemoteVoiceTrack(
                Guid playerId,
                Transform anchor,
                AudioSource source,
                AudioStream stream)
            {
                PlayerId = playerId;
                Anchor = anchor;
                Source = source;
                Stream = stream;
            }
        }
    }

    /// <summary>
    /// Converts pointer-down/up into a true hold-to-talk interaction.
    /// Leaving the button also releases push-to-talk.
    /// </summary>
    public sealed class VoiceTalkPointerSurface : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler
    {
        private MobileProximityVoiceController controller;

        public void Initialize(MobileProximityVoiceController owner)
        {
            controller = owner;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            controller?.BeginPushToTalk();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            controller?.EndPushToTalk();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            controller?.EndPushToTalk();
        }

        private void OnDisable()
        {
            controller?.EndPushToTalk();
        }
    }
}
