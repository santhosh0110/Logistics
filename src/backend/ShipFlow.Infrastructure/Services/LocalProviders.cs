using Microsoft.Extensions.Logging;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Domain.Exceptions;

namespace ShipFlow.Infrastructure.Services;

public sealed class LocalFileStorage : IFileStorage
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly string _rootPath;

    public LocalFileStorage(string? rootPath = null)
    {
        _rootPath = Path.GetFullPath(rootPath ?? Path.Combine(AppContext.BaseDirectory, "storage"));
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveAsync(
        string relativeFolder,
        string fileName,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            throw new ValidationDomainException($"Unsupported file extension '{ext}'. Allowed: .jpg, .jpeg, .png, .webp.");
        }

        var safeFolder = relativeFolder.Replace("..", string.Empty).Trim('/', '\\');
        var targetDir = Path.GetFullPath(Path.Combine(_rootPath, safeFolder));
        if (!targetDir.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationDomainException("Invalid storage path.");
        }

        Directory.CreateDirectory(targetDir);
        var storedName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(targetDir, storedName);

        await using var fileStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fileStream, cancellationToken);

        return Path.Combine(safeFolder, storedName).Replace('\\', '/');
    }

    public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, storagePath));
        if (!fullPath.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, storagePath));
        if (fullPath.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}

public sealed class LoggingSmsSender : ISmsSender
{
    private readonly ILogger<LoggingSmsSender> _logger;

    public LoggingSmsSender(ILogger<LoggingSmsSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("SMS -> {Phone}: {Message}", phoneNumber, message);
        return Task.CompletedTask;
    }
}

public sealed class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Email -> {Email}: {Subject}", toEmail, subject);
        return Task.CompletedTask;
    }
}
