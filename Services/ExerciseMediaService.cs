using System.Text.RegularExpressions;
using FitnessApp.Models;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;

namespace FitnessApp.Services;

public sealed class ExerciseMediaStorageOptions
{
    public const string SectionName = "ExerciseMediaStorage";

    public string RootPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "media");

    public long MaxUploadBytes { get; set; } = 100 * 1024 * 1024;
}

public sealed class ExerciseMediaService(IOptions<ExerciseMediaStorageOptions> options)
{
    private const long MaxUploadBytes = 100 * 1024 * 1024;

    private readonly ExerciseMediaStorageOptions _options = options.Value;
    private readonly FileExtensionContentTypeProvider _contentTypes = new();

    public ExerciseMediaStorageOptions Options => _options;

    public bool TryValidateUpload(IFormFile file, out ExerciseMediaType mediaType, out string error)
    {
        mediaType = default;
        error = string.Empty;

        if (file.Length <= 0)
        {
            error = "Choose a non-empty media file.";
            return false;
        }

        if (file.Length > _options.MaxUploadBytes)
        {
            error = $"Media files cannot exceed {_options.MaxUploadBytes / (1024 * 1024)} MB.";
            return false;
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var photoTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp"
        };
        var videoTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".webm"
        };
        var photoContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/png", "image/webp"
        };
        var videoContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "video/mp4", "video/webm"
        };

        if (photoTypes.Contains(extension) && photoContentTypes.Contains(file.ContentType))
        {
            mediaType = ExerciseMediaType.Photo;
            return true;
        }

        if (videoTypes.Contains(extension) && videoContentTypes.Contains(file.ContentType))
        {
            mediaType = ExerciseMediaType.Video;
            return true;
        }

        error = "Choose a JPEG, PNG, WebP, MP4, or WebM file.";
        return false;
    }

    public bool TryNormalizeYouTubeUrl(string? url, out string videoId, out string error)
    {
        videoId = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(url))
        {
            error = "Enter a YouTube URL.";
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            error = "Enter a valid HTTPS YouTube URL.";
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        if (host is not ("youtube.com" or "www.youtube.com" or "m.youtube.com" or "youtu.be"))
        {
            error = "Enter a YouTube URL.";
            return false;
        }

        if (host == "youtu.be")
        {
            videoId = uri.AbsolutePath.Trim('/').Split('/')[0];
        }
        else
        {
            var query = uri.Query.TrimStart('?').Split('&');
            var watchId = query
                .Select(part => part.Split('=', 2))
                .FirstOrDefault(part => part.Length == 2 &&
                                        part[0].Equals("v", StringComparison.OrdinalIgnoreCase))
                is { } watchParts
                    ? watchParts[1]
                    : null;
            if (!string.IsNullOrWhiteSpace(watchId))
            {
                videoId = watchId;
            }
            else
            {
                var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length >= 2 &&
                    segments[0] is "embed" or "shorts")
                {
                    videoId = segments[1];
                }
            }
        }

        if (!Regex.IsMatch(videoId, @"^[A-Za-z0-9_-]{11}$"))
        {
            error = "Enter a valid YouTube video URL.";
            return false;
        }

        return true;
    }

    public async Task<(string RelativePath, string FileName)> SaveUploadAsync(
        int exerciseId,
        IFormFile file,
        ExerciseMediaType mediaType)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var relativePath = Path.Combine("exercises", exerciseId.ToString(), fileName)
            .Replace('\\', '/');
        var fullPath = GetFullPath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream);

        return (relativePath, file.FileName);
    }

    public void DeleteLocalMedia(Exercise exercise)
    {
        if (exercise.MediaRelativePath is null)
        {
            return;
        }

        var fullPath = GetFullPath(exercise.MediaRelativePath);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    public string GetLocalMediaUrl(Exercise exercise) =>
        exercise.MediaType is ExerciseMediaType.Photo or ExerciseMediaType.Video &&
        exercise.MediaRelativePath is not null
            ? $"/exercise-media/{exercise.Id}"
            : string.Empty;

    public string GetYouTubeEmbedUrl(Exercise exercise) =>
        exercise.MediaType == ExerciseMediaType.Video &&
        exercise.MediaYouTubeVideoId is not null
            ? $"https://www.youtube-nocookie.com/embed/{Uri.EscapeDataString(exercise.MediaYouTubeVideoId)}"
            : string.Empty;

    public string GetContentType(string relativePath) =>
        _contentTypes.TryGetContentType(relativePath, out var contentType)
            ? contentType
            : "application/octet-stream";

    public string GetFullPath(string relativePath)
    {
        var root = Path.GetFullPath(_options.RootPath);
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Media path escapes the configured storage root.");
        }

        return fullPath;
    }
}
