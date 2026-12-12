using Boardy.Application.DatabaseBackup;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.ComponentModel;
using System.Diagnostics;

namespace Boardy.Infrastructure.DatabaseBackup;

public class PostgreSqlDatabaseBackupImporter : IDatabaseBackupImporter
{
    private readonly string _connectionString;
    private readonly string _pgRestorePath;
    private readonly ILogger<PostgreSqlDatabaseBackupImporter> _logger;

    public PostgreSqlDatabaseBackupImporter(
        string connectionString,
        string pgRestorePath,
        ILogger<PostgreSqlDatabaseBackupImporter> logger)
    {
        _connectionString = connectionString;
        _pgRestorePath = pgRestorePath;
        _logger = logger;
    }

    public async Task<Result> ImportAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return Result.Failure("Файл резервної копії не знайдено або він недоступний.");
        }

        if (Path.IsPathFullyQualified(_pgRestorePath) && !File.Exists(_pgRestorePath))
        {
            _logger.LogError("The pg_restore executable was not found at the configured path.");
            return Result.Failure("Не знайдено програму pg_restore для відновлення бази даних.");
        }

        try
        {
            using var backupFile = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var validationResult = await ValidateBackupAsync(filePath);
            if (!validationResult.IsSuccess)
            {
                return validationResult;
            }

            var connectionStringBuilder = new NpgsqlConnectionStringBuilder(_connectionString);
            var startInfo = CreateProcessStartInfo(connectionStringBuilder, filePath);

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                _logger.LogError("The pg_restore process could not be started.");
                return Result.Failure("Не вдалося запустити pg_restore для відновлення бази даних.");
            }

            var standardErrorTask = process.StandardError.ReadToEndAsync();
            var standardOutputTask = process.StandardOutput.ReadToEndAsync();

            await process.WaitForExitAsync();
            await Task.WhenAll(standardErrorTask, standardOutputTask);

            if (process.ExitCode != 0)
            {
                _logger.LogError(
                    "The pg_restore process finished with exit code {ExitCode}.",
                    process.ExitCode);

                return Result.Failure("Не вдалося відновити базу даних із резервної копії.");
            }

            return Result.Success();
        }
        catch (ArgumentException exception)
        {
            _logger.LogError(exception, "The PostgreSQL restore configuration is invalid.");
            return Result.Failure("Налаштування відновлення бази даних некоректні.");
        }
        catch (Win32Exception exception)
        {
            _logger.LogError(exception, "The pg_restore process could not be started.");
            return Result.Failure("Не вдалося запустити pg_restore для відновлення бази даних.");
        }
        catch (IOException exception)
        {
            _logger.LogError(exception, "The database backup file could not be read.");
            return Result.Failure("Не вдалося прочитати файл резервної копії.");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "An unexpected error occurred while restoring the database backup.");
            return Result.Failure("Не вдалося відновити базу даних із резервної копії.");
        }
    }

    private async Task<Result> ValidateBackupAsync(string filePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _pgRestorePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("--list");
        startInfo.ArgumentList.Add("--");
        startInfo.ArgumentList.Add(filePath);

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            return Result.Failure("Не вдалося запустити pg_restore для перевірки резервної копії.");
        }

        var standardOutputTask = process.StandardOutput.ReadToEndAsync();
        var standardErrorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        await Task.WhenAll(standardOutputTask, standardErrorTask);

        if (process.ExitCode != 0)
        {
            _logger.LogWarning("The backup archive could not be inspected. pg_restore exit code: {ExitCode}.", process.ExitCode);
            return Result.Failure("Не вдалося прочитати резервну копію. Перевірте, чи файл не пошкоджений.");
        }

        if (!BoardyBackupCompatibility.HasRequiredTables(await standardOutputTask))
        {
            _logger.LogWarning("The backup archive does not contain the required Boardy tables and data.");
            return Result.Failure("Несумісна резервна копія. Дані не змінено.");
        }

        return Result.Success();
    }

    private ProcessStartInfo CreateProcessStartInfo(
        NpgsqlConnectionStringBuilder connectionStringBuilder,
        string filePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _pgRestorePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        startInfo.ArgumentList.Add("--single-transaction");
        startInfo.ArgumentList.Add("--clean");
        startInfo.ArgumentList.Add("--if-exists");
        startInfo.ArgumentList.Add("--host");
        startInfo.ArgumentList.Add(GetRequiredConnectionValue(connectionStringBuilder.Host, "Host"));
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(connectionStringBuilder.Port.ToString());
        startInfo.ArgumentList.Add("--username");
        startInfo.ArgumentList.Add(GetRequiredConnectionValue(connectionStringBuilder.Username, "Username"));
        startInfo.ArgumentList.Add("--no-password");
        startInfo.ArgumentList.Add("--dbname");
        startInfo.ArgumentList.Add(GetRequiredConnectionValue(connectionStringBuilder.Database, "Database"));
        startInfo.ArgumentList.Add("--");
        startInfo.ArgumentList.Add(filePath);

        if (!string.IsNullOrEmpty(connectionStringBuilder.Password))
        {
            startInfo.Environment["PGPASSWORD"] = connectionStringBuilder.Password;
        }

        return startInfo;
    }

    private static string GetRequiredConnectionValue(string? value, string settingName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"The PostgreSQL connection string must specify {settingName}.");
        }

        return value;
    }
}
