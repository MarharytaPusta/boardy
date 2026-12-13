using Boardy.Domain.Shared;

namespace Boardy.Application.DatabaseBackup;

public interface IDatabaseBackupImporter
{
    Task<Result> ImportAsync(string filePath);
}
