using System.Security.Cryptography;
using System.Text.Json;

namespace IranLifeOnline.Server;

public sealed record FinstagramProfileSnapshot(
    string Handle,
    string Bio,
    DateTimeOffset CreatedAtUtc);

public sealed record FinstagramPostSnapshot(
    string PostId,
    string Handle,
    string Caption,
    DateTimeOffset CreatedAtUtc,
    int LikeCount,
    bool LikedByCurrentUser,
    int CommentCount,
    bool IsFollowingAuthor);

public sealed record FinstagramFeedSnapshot(
    FinstagramProfileSnapshot? Profile,
    FinstagramPostSnapshot[] Posts);

public sealed record FinstagramCommentSnapshot(
    string CommentId,
    string PostId,
    string Handle,
    string Text,
    DateTimeOffset CreatedAtUtc);

public sealed record FinstagramCommentOperationResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    FinstagramCommentSnapshot? Comment = null);

public sealed record FinstagramCommentRequest(string? Text);

public sealed record FinstagramFollowResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    bool IsFollowing);

public sealed record FinstagramOperationResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    FinstagramProfileSnapshot? Profile = null);

public sealed record FinstagramPostOperationResult(
    bool Succeeded,
    string? ErrorCode,
    string? Error,
    FinstagramPostSnapshot? Post = null);

/// <summary>
/// Stores fictional Finstagram profiles, post metadata and game-camera JPEGs.
/// Uploaded images are size-limited and are never taken from the device gallery.
/// </summary>
public sealed class FinstagramStore
{
    public const int MaximumPhotoBytes = 512 * 1024;
    public const int MaximumCaptionLength = 160;
    private const int MaximumPostsPerDay = 10;
    private const int MaximumCommentLength = 200;
    private const int MaximumCommentsPerPost = 100;
    private const int MaximumStoredComments = 5_000;
    private static readonly TimeSpan CommentCooldown = TimeSpan.FromSeconds(2);

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly string _mediaDirectory;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, StoredProfile> _profilesByAccount = new();
    private readonly Dictionary<string, Guid> _accountsByHandle =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly List<StoredPost> _posts = new();
    private readonly List<StoredComment> _comments = new();

    private FinstagramStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, "finstagram.json");
        _mediaDirectory = Path.Combine(dataDirectory, "finstagram-media");
    }

    public static async Task<FinstagramStore> CreateAsync(
        string dataDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            throw new ArgumentException("A data directory is required.", nameof(dataDirectory));
        }

        Directory.CreateDirectory(dataDirectory);
        var store = new FinstagramStore(dataDirectory);
        Directory.CreateDirectory(store._mediaDirectory);

        if (!File.Exists(store._filePath))
        {
            return store;
        }

        await using var stream = new FileStream(
            store._filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 8 * 1024,
            useAsync: true);

        var stored = await JsonSerializer.DeserializeAsync<StoredDocument>(
            stream, JsonOptions, cancellationToken) ?? new StoredDocument();

        foreach (var profile in stored.Profiles ?? new List<StoredProfile>())
        {
            var handle = NormalizeHandle(profile.Handle);
            if (profile.AccountId == Guid.Empty ||
                !IsValidHandle(handle) ||
                profile.Bio is null ||
                profile.Bio.Length > 80 ||
                !store._profilesByAccount.TryAdd(profile.AccountId, profile with
                {
                    Handle = handle,
                    FollowingAccountIds = profile.FollowingAccountIds ?? Array.Empty<Guid>()
                }) ||
                !store._accountsByHandle.TryAdd(handle, profile.AccountId))
            {
                throw new InvalidDataException(
                    "The Finstagram profile store contains an invalid or duplicate profile. Refusing to overwrite it.");
            }
        }

        foreach (var entry in store._profilesByAccount.ToArray())
        {
            var following = entry.Value.FollowingAccountIds ?? Array.Empty<Guid>();
            if (following.Any(id =>
                    id == Guid.Empty ||
                    id == entry.Key ||
                    !store._profilesByAccount.ContainsKey(id)) ||
                following.Distinct().Count() != following.Length)
            {
                throw new InvalidDataException(
                    "The Finstagram follow store contains an invalid relationship. Refusing to overwrite it.");
            }
        }

        foreach (var post in stored.Posts ?? new List<StoredPost>())
        {
            if (post.AccountId == Guid.Empty ||
                !Guid.TryParseExact(post.PostId, "N", out _) ||
                !IsValidHandle(NormalizeHandle(post.Handle)) ||
                post.Caption is null ||
                post.Caption.Length > MaximumCaptionLength ||
                post.MediaFileName != post.PostId + ".jpg" ||
                !store._profilesByAccount.ContainsKey(post.AccountId))
            {
                throw new InvalidDataException(
                    "The Finstagram post store contains an invalid record. Refusing to overwrite it.");
            }

            store._posts.Add(post with
            {
                LikedByAccountIds = post.LikedByAccountIds ?? Array.Empty<Guid>()
            });
        }

        foreach (var comment in stored.Comments ?? new List<StoredComment>())
        {
            if (comment.AccountId == Guid.Empty ||
                !Guid.TryParseExact(comment.CommentId, "N", out _) ||
                !Guid.TryParseExact(comment.PostId, "N", out _) ||
                comment.Text is null ||
                comment.Text.Length is < 1 or > MaximumCommentLength ||
                comment.Text.Any(char.IsControl) ||
                !store._profilesByAccount.ContainsKey(comment.AccountId) ||
                !IsValidHandle(NormalizeHandle(comment.Handle)))
            {
                throw new InvalidDataException(
                    "The Finstagram comment store contains an invalid record. Refusing to overwrite it.");
            }

            if (store._posts.Any(post => post.PostId == comment.PostId))
            {
                store._comments.Add(comment);
            }
        }

        store._comments.Sort((first, second) =>
            first.CreatedAtUtc.CompareTo(second.CreatedAtUtc));
        if (store._comments.Count > MaximumStoredComments)
        {
            store._comments.RemoveRange(0, store._comments.Count - MaximumStoredComments);
        }

        return store;
    }

    public async Task<FinstagramOperationResult> CreateOrUpdateProfileAsync(
        Guid accountId,
        string? handle,
        string? bio,
        CancellationToken cancellationToken = default)
    {
        var normalizedHandle = NormalizeHandle(handle);
        var cleanBio = (bio ?? string.Empty).Trim();

        if (accountId == Guid.Empty || !IsValidHandle(normalizedHandle))
        {
            return new FinstagramOperationResult(
                false, "invalid_finstagram_handle",
                "The Finstagram handle must be 3–20 letters, numbers or underscores.");
        }

        if (cleanBio.Length > 80 || cleanBio.Any(char.IsControl))
        {
            return new FinstagramOperationResult(
                false, "invalid_finstagram_bio",
                "The Finstagram bio must be 80 characters or fewer and cannot contain control characters.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_accountsByHandle.TryGetValue(normalizedHandle, out var ownerId) &&
                ownerId != accountId)
            {
                return new FinstagramOperationResult(
                    false, "finstagram_handle_taken",
                    "That Finstagram handle is already in use.");
            }

            var existed = _profilesByAccount.TryGetValue(accountId, out var oldProfile);
            var profile = new StoredProfile(
                accountId,
                normalizedHandle,
                cleanBio,
                oldProfile?.CreatedAtUtc ?? DateTimeOffset.UtcNow,
                oldProfile?.FollowingAccountIds ?? Array.Empty<Guid>());

            if (existed && oldProfile is not null)
            {
                _accountsByHandle.Remove(oldProfile.Handle);
            }

            _profilesByAccount[accountId] = profile;
            _accountsByHandle[normalizedHandle] = accountId;

            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _profilesByAccount.Remove(accountId);
                _accountsByHandle.Remove(normalizedHandle);
                if (existed && oldProfile is not null)
                {
                    _profilesByAccount[accountId] = oldProfile;
                    _accountsByHandle[oldProfile.Handle] = accountId;
                }

                throw;
            }

            return new FinstagramOperationResult(
                true, null, null, ToSnapshot(profile));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FinstagramPostOperationResult> AddPostAsync(
        Guid accountId,
        string? caption,
        byte[]? jpegBytes,
        CancellationToken cancellationToken = default)
    {
        var cleanCaption = (caption ?? string.Empty).Trim();
        if (cleanCaption.Length > MaximumCaptionLength ||
            cleanCaption.Any(char.IsControl))
        {
            return new FinstagramPostOperationResult(
                false, "invalid_finstagram_caption",
                "A Finstagram caption must be 160 characters or fewer.");
        }

        if (!LooksLikeJpeg(jpegBytes))
        {
            return new FinstagramPostOperationResult(
                false, "invalid_finstagram_photo",
                "Send a valid JPEG captured from the in-game camera.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profilesByAccount.TryGetValue(accountId, out var profile))
            {
                return new FinstagramPostOperationResult(
                    false, "finstagram_profile_required",
                    "Create your Finstagram profile before publishing a photo.");
            }

            var since = DateTimeOffset.UtcNow.AddDays(-1);
            if (_posts.Count(post =>
                    post.AccountId == accountId && post.CreatedAtUtc >= since) >= MaximumPostsPerDay)
            {
                return new FinstagramPostOperationResult(
                    false, "finstagram_daily_limit",
                    "You have reached the daily photo-post limit.");
            }

            var postId = Guid.NewGuid().ToString("N");
            var mediaFileName = postId + ".jpg";
            var finalPath = Path.Combine(_mediaDirectory, mediaFileName);
            var temporaryPath = finalPath + ".tmp";
            var post = new StoredPost(
                postId,
                accountId,
                profile.Handle,
                cleanCaption,
                mediaFileName,
                DateTimeOffset.UtcNow);

            try
            {
                await File.WriteAllBytesAsync(temporaryPath, jpegBytes!, cancellationToken);
                File.Move(temporaryPath, finalPath, overwrite: false);
                _posts.Add(post);
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _posts.Remove(post);
                TryDeleteFile(finalPath);
                TryDeleteFile(temporaryPath);
                throw;
            }

            return new FinstagramPostOperationResult(
                true, null, null, ToSnapshot(post, accountId));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FinstagramPostOperationResult> ToggleLikeAsync(
        Guid accountId,
        string? postId,
        CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty || !Guid.TryParseExact(postId, "N", out _))
        {
            return new FinstagramPostOperationResult(
                false, "invalid_finstagram_post", "Choose a valid Finstagram post.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var index = _posts.FindIndex(post =>
                string.Equals(post.PostId, postId, StringComparison.Ordinal));
            if (index < 0)
            {
                return new FinstagramPostOperationResult(
                    false, "finstagram_post_not_found", "That Finstagram post no longer exists.");
            }

            var oldPost = _posts[index];
            var likes = (oldPost.LikedByAccountIds ?? Array.Empty<Guid>()).ToList();
            if (likes.Contains(accountId))
            {
                likes.Remove(accountId);
            }
            else
            {
                likes.Add(accountId);
            }

            var updatedPost = oldPost with { LikedByAccountIds = likes.ToArray() };
            _posts[index] = updatedPost;
            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _posts[index] = oldPost;
                throw;
            }

            return new FinstagramPostOperationResult(
                true, null, null, ToSnapshot(updatedPost, accountId));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FinstagramFollowResult> ToggleFollowAsync(
        Guid followerAccountId,
        string? targetHandle,
        CancellationToken cancellationToken = default)
    {
        var normalizedHandle = NormalizeHandle(targetHandle);
        if (followerAccountId == Guid.Empty || !IsValidHandle(normalizedHandle))
        {
            return new FinstagramFollowResult(
                false, "invalid_finstagram_follow", "Choose a valid Finstagram handle.", false);
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profilesByAccount.TryGetValue(followerAccountId, out var follower))
            {
                return new FinstagramFollowResult(
                    false, "finstagram_profile_required", "Create your Finstagram profile first.", false);
            }

            if (!_accountsByHandle.TryGetValue(normalizedHandle, out var targetAccountId))
            {
                return new FinstagramFollowResult(
                    false, "finstagram_profile_not_found", "That Finstagram profile does not exist.", false);
            }

            if (targetAccountId == followerAccountId)
            {
                return new FinstagramFollowResult(
                    false, "finstagram_cannot_follow_self", "You cannot follow your own profile.", false);
            }

            var following = (follower.FollowingAccountIds ?? Array.Empty<Guid>()).ToList();
            var isFollowing = following.Contains(targetAccountId);
            if (isFollowing)
            {
                following.Remove(targetAccountId);
            }
            else
            {
                following.Add(targetAccountId);
            }

            var updated = follower with { FollowingAccountIds = following.ToArray() };
            _profilesByAccount[followerAccountId] = updated;
            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _profilesByAccount[followerAccountId] = follower;
                throw;
            }

            return new FinstagramFollowResult(true, null, null, !isFollowing);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FinstagramCommentOperationResult> AddCommentAsync(
        Guid accountId,
        string? postId,
        string? text,
        CancellationToken cancellationToken = default)
    {
        var cleanText = (text ?? string.Empty).Trim();
        if (accountId == Guid.Empty ||
            !Guid.TryParseExact(postId, "N", out _) ||
            cleanText.Length is < 1 or > MaximumCommentLength ||
            cleanText.Any(char.IsControl))
        {
            return new FinstagramCommentOperationResult(
                false, "invalid_finstagram_comment",
                "Comments must contain 1–200 visible characters and a valid post ID.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_profilesByAccount.TryGetValue(accountId, out var profile))
            {
                return new FinstagramCommentOperationResult(
                    false, "finstagram_profile_required",
                    "Create your Finstagram profile before commenting.");
            }

            if (!_posts.Any(post => post.PostId == postId))
            {
                return new FinstagramCommentOperationResult(
                    false, "finstagram_post_not_found", "That Finstagram post no longer exists.");
            }

            var now = DateTimeOffset.UtcNow;
            var latestComment = _comments
                .Where(comment => comment.AccountId == accountId)
                .OrderByDescending(comment => comment.CreatedAtUtc)
                .FirstOrDefault();
            if (latestComment is not null &&
                now - latestComment.CreatedAtUtc < CommentCooldown)
            {
                return new FinstagramCommentOperationResult(
                    false, "finstagram_comment_rate_limited",
                    "Wait a moment before posting another comment.");
            }

            var postComments = _comments.Count(comment => comment.PostId == postId);
            if (postComments >= MaximumCommentsPerPost)
            {
                return new FinstagramCommentOperationResult(
                    false, "finstagram_comment_limit",
                    "This post has reached its comment limit.");
            }

            var comment = new StoredComment(
                Guid.NewGuid().ToString("N"),
                postId!,
                accountId,
                profile.Handle,
                cleanText,
                now);

            var previousComments = _comments.ToArray();
            _comments.Add(comment);
            if (_comments.Count > MaximumStoredComments)
            {
                _comments.RemoveRange(0, _comments.Count - MaximumStoredComments);
            }

            try
            {
                await SaveLockedAsync(cancellationToken);
            }
            catch
            {
                _comments.Clear();
                _comments.AddRange(previousComments);
                throw;
            }

            return new FinstagramCommentOperationResult(
                true, null, null, ToSnapshot(comment));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FinstagramCommentSnapshot[]> GetCommentsAsync(
        string? postId,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParseExact(postId, "N", out _))
        {
            return Array.Empty<FinstagramCommentSnapshot>();
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            return _comments
                .Where(comment => comment.PostId == postId)
                .OrderByDescending(comment => comment.CreatedAtUtc)
                .Take(20)
                .OrderBy(comment => comment.CreatedAtUtc)
                .Select(ToSnapshot)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FinstagramFeedSnapshot> GetFeedAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _profilesByAccount.TryGetValue(accountId, out var profile);
            var followingIds = profile?.FollowingAccountIds ?? Array.Empty<Guid>();
            var posts = _posts
                .OrderByDescending(post => post.CreatedAtUtc)
                .Take(30)
                .Select(post => ToSnapshot(
                    post,
                    accountId,
                    _comments.Count(comment => comment.PostId == post.PostId),
                    followingIds.Contains(post.AccountId)))
                .ToArray();

            return new FinstagramFeedSnapshot(
                profile is null ? null : ToSnapshot(profile),
                posts);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string?> GetMediaPathAsync(
        string? postId,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParseExact(postId, "N", out _))
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var post = _posts.FirstOrDefault(item =>
                string.Equals(item.PostId, postId, StringComparison.Ordinal));
            if (post is null)
            {
                return null;
            }

            var path = Path.Combine(_mediaDirectory, post.MediaFileName);
            return File.Exists(path) ? path : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveLockedAsync(CancellationToken cancellationToken)
    {
        var document = new StoredDocument
        {
            Profiles = _profilesByAccount.Values.ToList(),
            Posts = _posts.ToList(),
            Comments = _comments.ToList()
        };

        var temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 8 * 1024,
                useAsync: true))
            {
                await JsonSerializer.SerializeAsync(
                    stream, document, JsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            TryDeleteFile(temporaryPath);
        }
    }

    private static bool LooksLikeJpeg(byte[]? bytes)
    {
        return bytes is { Length: >= 4 and <= MaximumPhotoBytes } &&
               bytes[0] == 0xFF && bytes[1] == 0xD8 &&
               bytes[^2] == 0xFF && bytes[^1] == 0xD9;
    }

    private static string NormalizeHandle(string? handle)
    {
        return (handle ?? string.Empty).Trim().TrimStart('@').ToLowerInvariant();
    }

    private static bool IsValidHandle(string handle)
    {
        if (handle.Length is < 3 or > 20)
        {
            return false;
        }

        return handle.All(character =>
            character is >= 'a' and <= 'z' ||
            character is >= '0' and <= '9' ||
            character == '_');
    }

    private static FinstagramProfileSnapshot ToSnapshot(StoredProfile profile)
    {
        return new FinstagramProfileSnapshot(
            profile.Handle, profile.Bio, profile.CreatedAtUtc);
    }

    private static FinstagramCommentSnapshot ToSnapshot(StoredComment comment)
    {
        return new FinstagramCommentSnapshot(
            comment.CommentId,
            comment.PostId,
            comment.Handle,
            comment.Text,
            comment.CreatedAtUtc);
    }

    private static FinstagramPostSnapshot ToSnapshot(
        StoredPost post,
        Guid viewerAccountId = default,
        int commentCount = 0,
        bool isFollowingAuthor = false)
    {
        var likedBy = post.LikedByAccountIds ?? Array.Empty<Guid>();
        return new FinstagramPostSnapshot(
            post.PostId,
            post.Handle,
            post.Caption,
            post.CreatedAtUtc,
            likedBy.Length,
            viewerAccountId != Guid.Empty && likedBy.Contains(viewerAccountId),
            commentCount,
            isFollowingAuthor);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // The committed JSON metadata remains authoritative.
        }
        catch (UnauthorizedAccessException)
        {
            // A stale temporary or orphaned media file is harmless.
        }
    }

    private sealed class StoredDocument
    {
        public List<StoredProfile> Profiles { get; set; } = new();
        public List<StoredPost> Posts { get; set; } = new();
        public List<StoredComment> Comments { get; set; } = new();
    }

    private sealed record StoredProfile(
        Guid AccountId,
        string Handle,
        string Bio,
        DateTimeOffset CreatedAtUtc,
        Guid[]? FollowingAccountIds = null);

    private sealed record StoredPost(
        string PostId,
        Guid AccountId,
        string Handle,
        string Caption,
        string MediaFileName,
        DateTimeOffset CreatedAtUtc,
        Guid[]? LikedByAccountIds = null);

    private sealed record StoredComment(
        string CommentId,
        string PostId,
        Guid AccountId,
        string Handle,
        string Text,
        DateTimeOffset CreatedAtUtc);
}
