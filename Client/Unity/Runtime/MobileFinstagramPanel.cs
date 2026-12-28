using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Finstagram: game-only profile and camera capture/posting.
    /// It never reads the device photo gallery.
    /// </summary>
    public sealed class MobileFinstagramPanel : MonoBehaviour
    {
        private const int MaximumPhotoBytes = 512 * 1024;

        [SerializeField] private IranLifeOnlineClient client;
        [SerializeField] private Camera captureCamera;

        private RectTransform panel;
        private InputField handleInput;
        private InputField bioInput;
        private InputField captionInput;
        private Text statusText;
        private Text profileText;
        private Text feedText;
        private Button likeLatestButton;
        private Button viewCommentsButton;
        private Button followLatestButton;
        private RectTransform commentsPanel;
        private Text commentsTranscript;
        private InputField commentInput;
        private string latestPostId;
        private RawImage previewImage;
        private Texture2D previewTexture;
        private bool requestInProgress;

        public void Configure(IranLifeOnlineClient networkClient, Camera photoCamera)
        {
            client = networkClient;
            captureCamera = photoCamera;
        }

        private void Start()
        {
            if (client == null)
            {
                client = FindObjectOfType<IranLifeOnlineClient>();
            }

            if (captureCamera == null)
            {
                captureCamera = Camera.main;
            }

            BuildUi();
        }

        private void OnDestroy()
        {
            if (previewTexture != null)
            {
                Destroy(previewTexture);
                previewTexture = null;
            }
        }

        private void BuildUi()
        {
            var canvas = MobileUiFactory.EnsureCanvas();
            MobileUiFactory.CreateButton(
                canvas.transform,
                "Finstagram Toggle",
                "FINSTA",
                new Vector2(158f, 62f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-30f, -250f),
                TogglePanel,
                19);

            panel = MobileUiFactory.CreatePanel(
                canvas.transform,
                "Finstagram Panel",
                new Vector2(760f, 900f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.035f, 0.025f, 0.06f, 0.98f));

            MobileUiFactory.CreateText(
                panel,
                "Finstagram Heading",
                "FINSTAGRAM  /  ISFAHAN",
                28,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -14f),
                Color.white);

            profileText = MobileUiFactory.CreateText(
                panel,
                "Finstagram Profile Status",
                "Create your in-game photo profile.",
                18,
                TextAnchor.MiddleCenter,
                new Vector2(700f, 38f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -65f),
                new Color(0.85f, 0.79f, 0.95f, 1f));

            handleInput = MobileUiFactory.CreateInputField(
                panel,
                "Finstagram Handle Input",
                "Handle (3-20 letters, numbers, underscore)",
                new Vector2(680f, 54f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -125f),
                InputField.ContentType.Standard,
                20);

            bioInput = MobileUiFactory.CreateInputField(
                panel,
                "Finstagram Bio Input",
                "Short bio (optional, max 80 characters)",
                new Vector2(680f, 54f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -190f),
                InputField.ContentType.Standard,
                80);

            MobileUiFactory.CreateButton(
                panel,
                "Finstagram Save Profile",
                "CREATE / SAVE PROFILE",
                new Vector2(680f, 54f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -255f),
                SaveProfile,
                18);

            captionInput = MobileUiFactory.CreateInputField(
                panel,
                "Finstagram Caption Input",
                "Write a caption (max 160 characters)",
                new Vector2(680f, 54f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -325f),
                InputField.ContentType.Standard,
                160);

            MobileUiFactory.CreateButton(
                panel,
                "Finstagram Capture And Publish",
                "TAKE IN-GAME PHOTO  +  PUBLISH",
                new Vector2(680f, 58f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -390f),
                CaptureAndPublish,
                19);

            CreatePreviewInstance(panel);

            MobileUiFactory.CreateButton(
                panel,
                "Finstagram Refresh Feed",
                "REFRESH FEED",
                new Vector2(160f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-270f, -745f),
                RefreshFeed,
                16);

            likeLatestButton = MobileUiFactory.CreateButton(
                panel,
                "Finstagram Like Latest Post",
                "LIKE LATEST POST",
                new Vector2(160f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-90f, -745f),
                ToggleLikeLatestPost,
                16);
            likeLatestButton.interactable = false;

            viewCommentsButton = MobileUiFactory.CreateButton(
                panel,
                "Finstagram View Comments",
                "VIEW COMMENTS",
                new Vector2(160f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(90f, -745f),
                OpenCommentsPanel,
                16);
            viewCommentsButton.interactable = false;

            followLatestButton = MobileUiFactory.CreateButton(
                panel,
                "Finstagram Follow Latest Author",
                "FOLLOW AUTHOR",
                new Vector2(160f, 48f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(270f, -745f),
                ToggleFollowLatestAuthor,
                15);
            followLatestButton.interactable = false;

            feedText = MobileUiFactory.CreateText(
                panel,
                "Finstagram Feed",
                "Your latest posts will appear here.",
                17,
                TextAnchor.UpperCenter,
                new Vector2(680f, 72f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 78f),
                new Color(0.9f, 0.9f, 0.94f, 1f));

            statusText = MobileUiFactory.CreateText(
                panel,
                "Finstagram Status",
                "Photos are captured from the game camera only.",
                16,
                TextAnchor.MiddleCenter,
                new Vector2(680f, 38f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 22f),
                new Color(0.95f, 0.78f, 0.56f, 1f));

            BuildCommentsPanel();
            panel.gameObject.SetActive(false);
        }

        private void BuildCommentsPanel()
        {
            commentsPanel = MobileUiFactory.CreatePanel(
                panel,
                "Finstagram Comments Panel",
                new Vector2(650f, 500f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Color(0.025f, 0.035f, 0.055f, 0.99f));

            MobileUiFactory.CreateText(
                commentsPanel,
                "Finstagram Comments Heading",
                "COMMENTS",
                25,
                TextAnchor.MiddleLeft,
                new Vector2(500f, 46f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -16f),
                Color.white);

            MobileUiFactory.CreateButton(
                commentsPanel,
                "Finstagram Comments Close",
                "CLOSE",
                new Vector2(110f, 42f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-18f, -16f),
                () => commentsPanel.gameObject.SetActive(false),
                16);

            commentsTranscript = MobileUiFactory.CreateText(
                commentsPanel,
                "Finstagram Comments Transcript",
                "Comments will appear here.",
                18,
                TextAnchor.UpperLeft,
                new Vector2(590f, 340f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -72f),
                new Color(0.9f, 0.92f, 0.96f));
            commentsTranscript.supportRichText = false;
            commentsTranscript.verticalOverflow = VerticalWrapMode.Truncate;

            commentInput = MobileUiFactory.CreateInputField(
                commentsPanel,
                "Finstagram Comment Input",
                "Write a comment (max 200 characters)",
                new Vector2(420f, 58f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(20f, 20f),
                InputField.ContentType.Standard,
                200);
            if (commentInput.textComponent != null)
            {
                commentInput.textComponent.supportRichText = false;
            }
            if (commentInput.placeholder is Text placeholder)
            {
                placeholder.supportRichText = false;
            }

            MobileUiFactory.CreateButton(
                commentsPanel,
                "Finstagram Comment Submit",
                "POST COMMENT",
                new Vector2(170f, 58f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-20f, 20f),
                SubmitComment,
                17);

            commentsPanel.gameObject.SetActive(false);
        }

        private void ToggleFollowLatestAuthor()
        {
            _ = ToggleFollowLatestAuthorAsync();
        }

        private async Task ToggleFollowLatestAuthorAsync()
        {
            if (!TryBeginRequest())
            {
                return;
            }

            try
            {
                var latest = await client.FetchFinstagramFeedAsync();
                if (latest.posts == null || latest.posts.Length == 0)
                {
                    SetStatus("There is no author to follow yet.");
                    return;
                }

                if (latest.profile != null &&
                    string.Equals(
                        latest.profile.handle,
                        latest.posts[0].handle,
                        StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("You cannot follow your own Finstagram profile.");
                    return;
                }

                var result = await client.ToggleFinstagramFollowAsync(latest.posts[0].handle);
                SetStatus(result.isFollowing
                    ? "You are now following @" + latest.posts[0].handle + "."
                    : "You unfollowed @" + latest.posts[0].handle + ".");
                await RefreshFeedCoreAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private void OpenCommentsPanel()
        {
            if (string.IsNullOrWhiteSpace(latestPostId) || commentsPanel == null)
            {
                SetStatus("There is no post to comment on yet.");
                return;
            }

            commentsPanel.gameObject.SetActive(true);
            _ = RefreshCommentsAsync();
        }

        private void SubmitComment()
        {
            _ = SubmitCommentAsync();
        }

        private async Task SubmitCommentAsync()
        {
            if (!TryBeginRequest())
            {
                return;
            }

            try
            {
                var text = commentInput != null ? commentInput.text.Trim() : string.Empty;
                if (string.IsNullOrWhiteSpace(latestPostId) ||
                    text.Length == 0 ||
                    text.Length > 200)
                {
                    SetStatus("Choose a post and enter a comment of 1–200 characters.");
                    return;
                }

                await client.AddFinstagramCommentAsync(latestPostId, text);
                commentInput.text = string.Empty;
                SetStatus("Your comment was posted.");
                await RefreshCommentsCoreAsync();
                await RefreshFeedCoreAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private async Task RefreshCommentsAsync()
        {
            if (!TryBeginRequest())
            {
                return;
            }

            try
            {
                await RefreshCommentsCoreAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private async Task RefreshCommentsCoreAsync()
        {
            var response = await client.FetchFinstagramCommentsAsync(latestPostId);
            var builder = new StringBuilder();
            if (response.comments == null || response.comments.Length == 0)
            {
                builder.Append("No comments yet. Start the conversation respectfully.");
            }
            else
            {
                foreach (var comment in response.comments)
                {
                    builder.Append('@').Append(comment.handle)
                        .Append(": ").Append(comment.text)
                        .AppendLine();
                }
            }

            if (commentsTranscript != null)
            {
                commentsTranscript.text = builder.ToString();
            }
        }

        private void CreatePreviewInstance(Transform parent)
        {
            var root = new GameObject("Finstagram Latest Photo Preview",
                typeof(RectTransform), typeof(RawImage));
            root.transform.SetParent(parent, false);

            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -465f);
            rect.sizeDelta = new Vector2(500f, 270f);

            previewImage = root.GetComponent<RawImage>();
            previewImage.color = new Color(0.16f, 0.13f, 0.2f, 1f);
            previewImage.raycastTarget = false;
        }

        public void OpenFromPhone()
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(true);
                RefreshFeed();
            }
        }

        private void TogglePanel()
        {
            if (panel == null)
            {
                return;
            }

            var opening = !panel.gameObject.activeSelf;
            panel.gameObject.SetActive(opening);
            if (opening)
            {
                RefreshFeed();
            }
        }

        private void SaveProfile()
        {
            _ = SaveProfileAsync();
        }

        private async Task SaveProfileAsync()
        {
            if (!TryBeginRequest())
            {
                return;
            }

            try
            {
                var profile = await client.SaveFinstagramProfileAsync(
                    handleInput.text, bioInput.text);
                profileText.text = "@" + profile.handle + "  ·  " + profile.bio;
                SetStatus("Your Finstagram profile is saved.");
                await RefreshFeedCoreAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private void CaptureAndPublish()
        {
            _ = CaptureAndPublishAsync();
        }

        private async Task CaptureAndPublishAsync()
        {
            if (!TryBeginRequest())
            {
                return;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(handleInput.text))
                {
                    SetStatus("Create your Finstagram profile first.");
                    return;
                }

                var jpeg = CaptureGameCameraJpeg();
                if (jpeg == null || jpeg.Length < 4 || jpeg.Length > MaximumPhotoBytes)
                {
                    SetStatus("The photo is too large. Try again with the game camera at a lower quality preset.");
                    return;
                }

                SetStatus("Publishing your game-camera photo…");
                var post = await client.UploadFinstagramPhotoAsync(
                    jpeg, captionInput.text);
                SetStatus("Photo published as @" + post.handle + ".");
                await RefreshFeedCoreAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private byte[] CaptureGameCameraJpeg()
        {
            var sourceCamera = captureCamera != null ? captureCamera : Camera.main;
            if (sourceCamera == null)
            {
                throw new InvalidOperationException("Assign the game camera in the Inspector or tag it MainCamera.");
            }

            var originalTarget = sourceCamera.targetTexture;
            var originalActive = RenderTexture.active;
            Texture2D captured = null;
            RenderTexture renderTexture = null;

            try
            {
                renderTexture = RenderTexture.GetTemporary(
                    640, 360, 16, RenderTextureFormat.ARGB32);
                renderTexture.filterMode = FilterMode.Bilinear;
                sourceCamera.targetTexture = renderTexture;
                sourceCamera.Render();

                RenderTexture.active = renderTexture;
                captured = new Texture2D(640, 360, TextureFormat.RGB24, false);
                captured.ReadPixels(new Rect(0f, 0f, 640f, 360f), 0, 0, false);
                captured.Apply(false, false);

                var jpeg = captured.EncodeToJPG(62);
                if (jpeg.Length > MaximumPhotoBytes)
                {
                    var smaller = ResizeForUpload(captured, 480, 270);
                    jpeg = smaller.EncodeToJPG(58);
                    Destroy(smaller);
                }

                return jpeg;
            }
            finally
            {
                sourceCamera.targetTexture = originalTarget;
                RenderTexture.active = originalActive;

                if (renderTexture != null)
                {
                    RenderTexture.ReleaseTemporary(renderTexture);
                }

                if (captured != null)
                {
                    Destroy(captured);
                }
            }
        }

        private static Texture2D ResizeForUpload(Texture2D source, int width, int height)
        {
            var renderTexture = RenderTexture.GetTemporary(
                width, height, 0, RenderTextureFormat.ARGB32);
            var originalActive = RenderTexture.active;
            Texture2D resized = null;

            try
            {
                Graphics.Blit(source, renderTexture);
                RenderTexture.active = renderTexture;
                resized = new Texture2D(width, height, TextureFormat.RGB24, false);
                resized.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                resized.Apply(false, false);
                return resized;
            }
            catch
            {
                if (resized != null)
                {
                    Destroy(resized);
                }

                throw;
            }
            finally
            {
                RenderTexture.active = originalActive;
                RenderTexture.ReleaseTemporary(renderTexture);
            }
        }

        private void RefreshFeed()
        {
            _ = RefreshFeedAsync();
        }

        private async Task RefreshFeedAsync()
        {
            if (!TryBeginRequest())
            {
                return;
            }

            try
            {
                await RefreshFeedCoreAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private void ToggleLikeLatestPost()
        {
            _ = ToggleLikeLatestPostAsync();
        }

        private async Task ToggleLikeLatestPostAsync()
        {
            if (!TryBeginRequest())
            {
                return;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(latestPostId))
                {
                    SetStatus("There is no post to like yet.");
                    return;
                }

                var post = await client.ToggleFinstagramLikeAsync(latestPostId);
                SetStatus(post.likedByCurrentUser
                    ? "You liked @" + post.handle + "'s photo."
                    : "Your like was removed.");
                await RefreshFeedCoreAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message);
            }
            finally
            {
                requestInProgress = false;
            }
        }

        private async Task RefreshFeedCoreAsync()
        {
            var feed = await client.FetchFinstagramFeedAsync();
            if (feed.profile != null)
            {
                profileText.text = "@" + feed.profile.handle + "  ·  " + feed.profile.bio;
                handleInput.text = feed.profile.handle;
                bioInput.text = feed.profile.bio;
            }
            else
            {
                profileText.text = "No Finstagram profile yet.";
            }

            if (feed.posts == null || feed.posts.Length == 0)
            {
                latestPostId = null;
                if (likeLatestButton != null)
                {
                    likeLatestButton.interactable = false;
                    if (viewCommentsButton != null) viewCommentsButton.interactable = false;
                    if (followLatestButton != null) followLatestButton.interactable = false;
                    var likeLabel = likeLatestButton.GetComponentInChildren<Text>();
                    if (likeLabel != null) likeLabel.text = "LIKE LATEST POST";
                }
                feedText.text = "No posts yet. Take a photo of Isfahan from the game camera.";
                ReplacePreview(null);
                return;
            }

            var builder = new StringBuilder();
            var count = Math.Min(feed.posts.Length, 3);
            for (var index = 0; index < count; index++)
            {
                var post = feed.posts[index];
                builder.Append('@').Append(post.handle)
                    .Append(": ").Append(post.caption)
                    .Append("  ·  ♥ ").Append(post.likeCount)
                    .Append("  ·  comments ").Append(post.commentCount)
                    .Append(post.isFollowingAuthor ? "  ·  FOLLOWING" : string.Empty)
                    .Append(post.likedByCurrentUser ? "  ·  YOU LIKED" : string.Empty)
                    .AppendLine();
            }
            feedText.text = builder.ToString();

            var latest = feed.posts[0];
            latestPostId = latest.postId;
            if (viewCommentsButton != null)
            {
                viewCommentsButton.interactable = true;
            }
            if (followLatestButton != null)
            {
                var isOwnPost = feed.profile != null &&
                    string.Equals(
                        feed.profile.handle,
                        latest.handle,
                        StringComparison.OrdinalIgnoreCase);
                followLatestButton.interactable = !isOwnPost;
                var followLabel = followLatestButton.GetComponentInChildren<Text>();
                if (followLabel != null)
                {
                    followLabel.text = isOwnPost
                        ? "YOUR POST"
                        : latest.isFollowingAuthor ? "UNFOLLOW AUTHOR" : "FOLLOW AUTHOR";
                }
            }
            if (likeLatestButton != null)
            {
                likeLatestButton.interactable = true;
                var likeLabel = likeLatestButton.GetComponentInChildren<Text>();
                if (likeLabel != null)
                {
                    likeLabel.text = latest.likedByCurrentUser ? "UNLIKE LATEST POST" : "LIKE LATEST POST";
                }
            }

            var image = await client.FetchFinstagramImageAsync(latest.postId);
            ReplacePreview(image);
        }

        private void ReplacePreview(Texture2D texture)
        {
            if (previewTexture != null)
            {
                Destroy(previewTexture);
            }

            previewTexture = texture;
            if (previewImage != null)
            {
                previewImage.texture = texture;
                previewImage.color = texture != null
                    ? Color.white
                    : new Color(0.16f, 0.13f, 0.2f, 1f);
            }
        }

        private bool TryBeginRequest()
        {
            if (requestInProgress)
            {
                return false;
            }

            if (client == null || !client.IsConnected)
            {
                SetStatus("Log in and connect to the game first.");
                return false;
            }

            requestInProgress = true;
            return true;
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
