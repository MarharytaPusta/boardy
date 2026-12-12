using Boardy.Application.Authentication.Admin;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;

namespace Boardy.Application.DatabaseBackup;

public class RestoreDatabaseBackupUseCase
{
    private readonly IDatabaseBackupImporter _databaseBackupImporter;
    private readonly IUserSession _userSession;
    private readonly ILogger<RestoreDatabaseBackupUseCase> _logger;

    public RestoreDatabaseBackupUseCase(
        IDatabaseBackupImporter databaseBackupImporter,
        IUserSession userSession,
        ILogger<RestoreDatabaseBackupUseCase> logger)
    {
        _databaseBackupImporter = databaseBackupImporter;
        _userSession = userSession;
        _logger = logger;
    }

    public async Task<Result<string>> ExecuteAsync(RestoreDatabaseBackupRequest request)
    {
        var validationResult = Validate(request);
        if (!validationResult.IsSuccess)
        {
            return Result<string>.Failure(validationResult.ErrorMessage!);
        }

        _logger.LogInformation("Attempting to restore a database backup from {BackupFilePath}.", request.FilePath);

        var importResult = await _databaseBackupImporter.ImportAsync(request.FilePath);
        if (!importResult.IsSuccess)
        {
            _logger.LogWarning(
                "Database backup import from {BackupFilePath} failed: {ErrorMessage}",
                request.FilePath,
                importResult.ErrorMessage);

            return Result<string>.Failure(importResult.ErrorMessage ?? "Не вдалося відновити базу даних.");
        }

        _logger.LogInformation("Database backup was successfully restored from {BackupFilePath}.", request.FilePath);
        return Result<string>.Success(request.FilePath);
    }

    private Result Validate(RestoreDatabaseBackupRequest request)
    {
        if (!_userSession.IsAdminMode)
        {
            _logger.LogWarning("Unauthorized attempt to restore a database backup. User is not in admin mode.");
            return Result.Failure("Відновлювати базу даних може лише адміністратор.");
        }

        if (string.IsNullOrWhiteSpace(request.FilePath))
        {
            return Result.Failure("Потрібно вказати шлях до резервної копії.");
        }

        return Result.Success();
    }
}
