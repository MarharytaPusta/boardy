using Boardy.Domain.Shared;

namespace Boardy.Application.DatabaseBackup;

public interface IDatabaseBackupExporter
{
    Task<Result> ExportAsync(string filePath);
}
