using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Ten-slot Iranian radio playlist UI. Audio files are intentionally not bundled:
    /// assign original compositions or tracks the project is licensed to use.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class MobileRadioPanel : MonoBehaviour
    {
        private const int TrackCount = 10;

        [SerializeField] private AudioClip[] iranianTracks = new AudioClip[TrackCount];
        [SerializeField] private string[] trackTitles =
        {
            "Persian Radio 01", "Persian Radio 02", "Persian Radio 03",
            "Persian Radio 04", "Persian Radio 05", "Persian Radio 06",
            "Persian Radio 07", "Persian Radio 08", "Persian Radio 09",
            "Persian Radio 10"
        };

        private AudioSource audioSource;
        private RectTransform panel;
        private Text trackText;
        private Text statusText;
        private int currentTrackIndex;
        private bool isOpen;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.dopplerLevel = 0f;
            if (iranianTracks == null || iranianTracks.Length != TrackCount)
            {
                var replacement = new AudioClip[TrackCount];
                if (iranianTracks != null)
                {
                    for (var index = 0; index < Mathf.Min(TrackCount, iranianTracks.Length); index++)
                    {
                        replacement[index] = iranianTracks[index];
                    }
                }

                iranianTracks = replacement;
            }
        }

        private void Start()
        {
            BuildUi();
            RefreshTrackLabel();
        }

        private void OnDestroy()
        {
            if (audioSource != null)
            {
                audioSource.Stop();
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();
            MobileUiFactory.CreateButton(
                canvas.transform,
                "Iranian Radio Toggle",
                "RADIO",
                new Vector2(150f, 60f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(30f, 28f),
                TogglePanel,
                20);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Iranian Radio Panel",
                new Vector2(620f, 390f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.035f, 0.045f, 0.055f, 0.98f));

            MobileUiFactory.CreateText(
                panel,
                "Iranian Radio Heading",
                "ISFAHAN RADIO  /  PERSIAN PLAYLIST",
                25,
                TextAnchor.MiddleCenter,
                new Vector2(580f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                Color.white);

            trackText = MobileUiFactory.CreateText(
                panel,
                "Iranian Radio Track",
                string.Empty,
                23,
                TextAnchor.MiddleCenter,
                new Vector2(570f, 100f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 25f),
                new Color(0.8f, 0.92f, 0.83f, 1f));

            MobileUiFactory.CreateButton(
                panel,
                "Iranian Radio Previous",
                "PREVIOUS",
                new Vector2(160f, 62f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(-190f, 76f),
                PreviousTrack,
                17);

            MobileUiFactory.CreateButton(
                panel,
                "Iranian Radio Play",
                "PLAY / PAUSE",
                new Vector2(190f, 62f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 76f),
                TogglePlayback,
                17);

            MobileUiFactory.CreateButton(
                panel,
                "Iranian Radio Next",
                "NEXT",
                new Vector2(160f, 62f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(190f, 76f),
                NextTrack,
                17);

            statusText = MobileUiFactory.CreateText(
                panel,
                "Iranian Radio Status",
                string.Empty,
                16,
                TextAnchor.MiddleCenter,
                new Vector2(580f, 38f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 20f),
                new Color(0.9f, 0.78f, 0.58f, 1f));

            panel.gameObject.SetActive(false);
        }

        private void TogglePanel()
        {
            isOpen = !isOpen;
            if (panel != null)
            {
                panel.gameObject.SetActive(isOpen);
            }

            RefreshTrackLabel();
        }

        private void TogglePlayback()
        {
            var clip = GetCurrentClip();
            if (clip == null)
            {
                SetStatus("Assign an original or properly licensed audio clip to this playlist slot.");
                return;
            }

            if (audioSource.isPlaying)
            {
                audioSource.Pause();
                SetStatus("Radio paused.");
                return;
            }

            if (audioSource.clip != clip)
            {
                audioSource.clip = clip;
                audioSource.time = 0f;
            }

            audioSource.UnPause();
            if (!audioSource.isPlaying)
            {
                audioSource.Play();
            }

            SetStatus("Now playing: " + GetCurrentTitle());
        }

        private void PreviousTrack()
        {
            currentTrackIndex = (currentTrackIndex + TrackCount - 1) % TrackCount;
            LoadSelectedTrack();
        }

        private void NextTrack()
        {
            currentTrackIndex = (currentTrackIndex + 1) % TrackCount;
            LoadSelectedTrack();
        }

        private void LoadSelectedTrack()
        {
            audioSource.Stop();
            audioSource.clip = GetCurrentClip();
            RefreshTrackLabel();
            SetStatus(audioSource.clip == null
                ? "This playlist slot has no audio assigned yet."
                : "Selected: " + GetCurrentTitle() + ". Press PLAY / PAUSE.");
        }

        private AudioClip GetCurrentClip()
        {
            return iranianTracks != null &&
                   currentTrackIndex >= 0 &&
                   currentTrackIndex < iranianTracks.Length
                ? iranianTracks[currentTrackIndex]
                : null;
        }

        private string GetCurrentTitle()
        {
            return trackTitles != null &&
                   currentTrackIndex >= 0 &&
                   currentTrackIndex < trackTitles.Length &&
                   !string.IsNullOrWhiteSpace(trackTitles[currentTrackIndex])
                ? trackTitles[currentTrackIndex]
                : "Persian Radio " + (currentTrackIndex + 1).ToString("D2");
        }

        private void RefreshTrackLabel()
        {
            if (trackText == null)
            {
                return;
            }

            trackText.text = GetCurrentTitle() + "  ·  " +
                (currentTrackIndex + 1) + " / " + TrackCount +
                (GetCurrentClip() == null ? "\nNo licensed audio assigned to this slot." : "\nReady to play.");
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = message ?? string.Empty;
            }
        }

        private void OnValidate()
        {
            if (iranianTracks == null || iranianTracks.Length != TrackCount)
            {
                var replacement = new AudioClip[TrackCount];
                if (iranianTracks != null)
                {
                    for (var index = 0; index < Mathf.Min(TrackCount, iranianTracks.Length); index++)
                    {
                        replacement[index] = iranianTracks[index];
                    }
                }

                iranianTracks = replacement;
            }
        }
    }
}
