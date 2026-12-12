using Boardy.Application.Authentication.Admin;
using Boardy.Application.DatabaseBackup;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;
using Moq;

namespace Boardy.Application.Tests.DatabaseBackup;

public class RestoreDatabaseBackupUseCaseTests
{
    private readonly Mock<IDatabaseBackupImporter> _databaseBackupImporter;
    private readonly Mock<IUserSession> _userSession;
    private readonly RestoreDatabaseBackupUseCase _useCase;

    public RestoreDatabaseBackupUseCaseTests()
    {
        _databaseBackupImporter = new Mock<IDatabaseBackupImporter>();
        _userSession = new Mock<IUserSession>();
        var logger = new Mock<ILogger<RestoreDatabaseBackupUseCase>>();

        _useCase = new RestoreDatabaseBackupUseCase(
            _databaseBackupImporter.Object,
            _userSession.Object,
            logger.Object);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnFailure_WhenUserIsNotAdmin()
    {
        _userSession.Setup(session => session.IsAdminMode).Returns(false);
        var request = new RestoreDatabaseBackupRequest(@"C:\Backups\boardy.backup");

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Відновлювати базу даних може лише адміністратор.", result.ErrorMessage);
        _databaseBackupImporter.Verify(
            importer => importer.ImportAsync(It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnFailure_WhenFilePathIsEmpty()
    {
        _userSession.Setup(session => session.IsAdminMode).Returns(true);
        var request = new RestoreDatabaseBackupRequest(" ");

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Потрібно вказати шлях до резервної копії.", result.ErrorMessage);
        _databaseBackupImporter.Verify(
            importer => importer.ImportAsync(It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnImporterError_WhenImportFails()
    {
        const string filePath = @"C:\Backups\boardy.backup";
        _userSession.Setup(session => session.IsAdminMode).Returns(true);
        _databaseBackupImporter
            .Setup(importer => importer.ImportAsync(filePath))
            .ReturnsAsync(Result.Failure("Не вдалося підключитися до бази даних."));

        var result = await _useCase.ExecuteAsync(new RestoreDatabaseBackupRequest(filePath));

        Assert.False(result.IsSuccess);
        Assert.Equal("Не вдалося підключитися до бази даних.", result.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldImportDatabaseAndReturnFilePath_WhenRequestIsValid()
    {
        const string filePath = @"C:\Backups\boardy.backup";
        _userSession.Setup(session => session.IsAdminMode).Returns(true);
        _databaseBackupImporter
            .Setup(importer => importer.ImportAsync(filePath))
            .ReturnsAsync(Result.Success());

        var result = await _useCase.ExecuteAsync(new RestoreDatabaseBackupRequest(filePath));

        Assert.True(result.IsSuccess);
        Assert.Equal(filePath, result.Data);
        _databaseBackupImporter.Verify(importer => importer.ImportAsync(filePath), Times.Once);
    }
}
