using Boardy.Application.Authentication.Admin;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;

namespace Boardy.Application.DatabaseBackup;

public class CreateDatabaseBackupUseCase
{
    private readonly IDatabaseBackupExporter _databaseBackupExporter;
    private readonly IUserSession _userSession;
    private readonly ILogger<CreateDatabaseBackupUseCase> _logger;

    public CreateDatabaseBackupUseCase(
        IDatabaseBackupExporter databaseBackupExporter,
        IUserSession userSession,
        ILogger<CreateDatabaseBackupUseCase> logger)
    {
        _databaseBackupExporter = databaseBackupExporter;
        _userSession = userSession;
        _logger = logger;
    }

    public async Task<Result<string>> ExecuteAsync(CreateDatabaseBackupRequest request)
    {
        var validationResult = Validate(request);
        if (!validationResult.IsSuccess)
        {
            return Result<string>.Failure(validationResult.ErrorMessage!);
        }

        _logger.LogInformation("Attempting to create a database backup at {BackupFilePath}.", request.FilePath);

        var exportResult = await _databaseBackupExporter.ExportAsync(request.FilePath);
        if (!exportResult.IsSuccess)
        {
            _logger.LogWarning(
                "Database backup export to {BackupFilePath} failed: {ErrorMessage}",
                request.FilePath,
                exportResult.ErrorMessage);

            return Result<string>.Failure(exportResult.ErrorMessage ?? "Не вдалося створити резервну копію бази даних.");
        }

        _logger.LogInformation("Database backup was successfully created at {BackupFilePath}.", request.FilePath);
        return Result<string>.Success(request.FilePath);
    }

    private Result Validate(CreateDatabaseBackupRequest request)
    {
        if (!_userSession.IsAdminMode)
        {
            _logger.LogWarning("Unauthorized attempt to create a database backup. User is not in admin mode.");
            return Result.Failure("Створювати резервну копію бази даних може лише адміністратор.");
        }

        if (string.IsNullOrWhiteSpace(request.FilePath))
        {
            return Result.Failure("Потрібно вказати шлях для збереження резервної копії.");
        }

        return Result.Success();
    }
}
