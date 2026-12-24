using System.Globalization;

namespace AlTajerPro.Services;

/// <summary>Creates timestamped database backups and retains only the newest 30 files.</summary>
public sealed class BackupService
{
    private const int MaximumBackupFiles = 30;
    private readonly StoreRepository _repository;

    public BackupService(StoreRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
    }

    /// <summary>
    /// Creates a backup in <paramref name="backupFolder"/>, or in a Backups directory
    /// beside the active database when no folder is supplied. Returns the full path.
    /// Errors are propagated as exceptions with backup context.
    /// </summary>
    public async Task<string> CreateBackupAsync(
        string? backupFolder = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string folder;
        string destinationPath;
        string stagingPath;
        try
        {
            var defaultFolder = Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(_repository.DatabasePath)) ?? AppContext.BaseDirectory,
                "Backups");
            folder = Path.GetFullPath(backupFolder ?? defaultFolder);
            Directory.CreateDirectory(folder);

            var fileName = $"Backup_{DateTime.Now.ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture)}.db";
            destinationPath = Path.Combine(folder, fileName);
            stagingPath = Path.Combine(folder, $".{fileName}.{Guid.NewGuid():N}.tmp");
        }
        catch (Exception ex)
        {
            throw new IOException("Could not prepare the database backup folder.", ex);
        }

        try
        {
            // Back up to a unique staging file so a failed backup cannot damage an existing
            // same-minute backup. The final filename follows the requested timestamp format.
            await _repository.BackupDatabaseAsync(stagingPath, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(stagingPath, destinationPath, overwrite: true);

            RetainNewestBackups(folder, cancellationToken);
            return destinationPath;
        }
        catch (OperationCanceledException)
        {
            TryDelete(stagingPath);
            throw;
        }
        catch (Exception ex)
        {
            TryDelete(stagingPath);
            throw new IOException($"Could not create or maintain the database backup at '{destinationPath}'.", ex);
        }
    }

    private static void RetainNewestBackups(string folder, CancellationToken cancellationToken)
    {
        var backups = Directory
            .EnumerateFiles(folder, "Backup_*.db", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ThenByDescending(file => file.Name, StringComparer.Ordinal)
            .ToList();

        foreach (var oldBackup in backups.Skip(MaximumBackupFiles))
        {
            cancellationToken.ThrowIfCancellationRequested();
            oldBackup.Delete();
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Preserve the original backup/cancellation error; the staging file is non-final.
        }
    }
}
