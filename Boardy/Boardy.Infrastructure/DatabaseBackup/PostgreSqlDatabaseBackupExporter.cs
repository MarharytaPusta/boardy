using Boardy.Application.DatabaseBackup;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.ComponentModel;
using System.Diagnostics;

namespace Boardy.Infrastructure.DatabaseBackup;

public class PostgreSqlDatabaseBackupExporter : IDatabaseBackupExporter
{
    private readonly string _connectionString;
    private readonly string _pgDumpPath;
    private readonly ILogger<PostgreSqlDatabaseBackupExporter> _logger;

    public PostgreSqlDatabaseBackupExporter(
        string connectionString,
        string pgDumpPath,
        ILogger<PostgreSqlDatabaseBackupExporter> logger)
    {
        _connectionString = connectionString;
        _pgDumpPath = pgDumpPath;
        _logger = logger;
    }

    public async Task<Result> ExportAsync(string filePath)
    {
        if (Path.IsPathFullyQualified(_pgDumpPath) && !File.Exists(_pgDumpPath))
        {
            _logger.LogError("The pg_dump executable was not found at the configured path.");
            return Result.Failure("Не знайдено програму pg_dump для створення резервної копії.");
        }

        try
        {
            var connectionStringBuilder = new NpgsqlConnectionStringBuilder(_connectionString);
            var startInfo = CreateProcessStartInfo(connectionStringBuilder, filePath);

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                _logger.LogError("The pg_dump process could not be started.");
                return Result.Failure("Не вдалося запустити pg_dump для створення резервної копії.");
            }

            var standardErrorTask = process.StandardError.ReadToEndAsync();
            var standardOutputTask = process.StandardOutput.ReadToEndAsync();

            await process.WaitForExitAsync();
            await Task.WhenAll(standardErrorTask, standardOutputTask);
            var standardError = await standardErrorTask;

            if (process.ExitCode != 0)
            {
                _logger.LogError(
                    "The pg_dump process finished with exit code {ExitCode}. Error: {ErrorMessage}",
                    process.ExitCode,
                    standardError);

                return Result.Failure("Не вдалося створити резервну копію бази даних.");
            }

            return Result.Success();
        }
        catch (ArgumentException exception)
        {
            _logger.LogError(exception, "The PostgreSQL backup configuration is invalid.");
            return Result.Failure("Налаштування резервного копіювання бази даних некоректні.");
        }
        catch (Win32Exception exception)
        {
            _logger.LogError(exception, "The pg_dump process could not be started.");
            return Result.Failure("Не вдалося запустити pg_dump для створення резервної копії.");
        }
        catch (IOException exception)
        {
            _logger.LogError(exception, "The database backup file could not be created.");
            return Result.Failure("Не вдалося створити файл резервної копії.");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "An unexpected error occurred while creating the database backup.");
            return Result.Failure("Не вдалося створити резервну копію бази даних.");
        }
    }

    private ProcessStartInfo CreateProcessStartInfo(
        NpgsqlConnectionStringBuilder connectionStringBuilder,
        string filePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _pgDumpPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        startInfo.ArgumentList.Add("--format=custom");
        startInfo.ArgumentList.Add("--file");
        startInfo.ArgumentList.Add(filePath);
        startInfo.ArgumentList.Add("--host");
        startInfo.ArgumentList.Add(GetRequiredConnectionValue(connectionStringBuilder.Host, "Host"));
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(connectionStringBuilder.Port.ToString());
        startInfo.ArgumentList.Add("--username");
        startInfo.ArgumentList.Add(GetRequiredConnectionValue(connectionStringBuilder.Username, "Username"));
        startInfo.ArgumentList.Add("--no-password");
        startInfo.ArgumentList.Add(GetRequiredConnectionValue(connectionStringBuilder.Database, "Database"));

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
