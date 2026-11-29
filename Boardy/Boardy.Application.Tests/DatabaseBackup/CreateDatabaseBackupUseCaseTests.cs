using Boardy.Application.Authentication.Admin;
using Boardy.Application.DatabaseBackup;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;
using Moq;

namespace Boardy.Application.Tests.DatabaseBackup;

public class CreateDatabaseBackupUseCaseTests
{
    private readonly Mock<IDatabaseBackupExporter> _databaseBackupExporter;
    private readonly Mock<IUserSession> _userSession;
    private readonly CreateDatabaseBackupUseCase _useCase;

    public CreateDatabaseBackupUseCaseTests()
    {
        _databaseBackupExporter = new Mock<IDatabaseBackupExporter>();
        _userSession = new Mock<IUserSession>();
        var logger = new Mock<ILogger<CreateDatabaseBackupUseCase>>();

        _useCase = new CreateDatabaseBackupUseCase(
            _databaseBackupExporter.Object,
            _userSession.Object,
            logger.Object);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnFailure_WhenUserIsNotAdmin()
    {
        _userSession.Setup(session => session.IsAdminMode).Returns(false);
        var request = new CreateDatabaseBackupRequest(@"C:\Backups\boardy.backup");

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal(
            "Створювати резервну копію бази даних може лише адміністратор.",
            result.ErrorMessage);
        _databaseBackupExporter.Verify(
            exporter => exporter.ExportAsync(It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnFailure_WhenFilePathIsEmpty()
    {
        _userSession.Setup(session => session.IsAdminMode).Returns(true);
        var request = new CreateDatabaseBackupRequest(" ");

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Потрібно вказати шлях для збереження резервної копії.", result.ErrorMessage);
        _databaseBackupExporter.Verify(
            exporter => exporter.ExportAsync(It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnExporterError_WhenExportFails()
    {
        const string filePath = @"C:\Backups\boardy.backup";
        _userSession.Setup(session => session.IsAdminMode).Returns(true);
        _databaseBackupExporter
            .Setup(exporter => exporter.ExportAsync(filePath))
            .ReturnsAsync(Result.Failure("Не вдалося підключитися до бази даних."));

        var result = await _useCase.ExecuteAsync(new CreateDatabaseBackupRequest(filePath));

        Assert.False(result.IsSuccess);
        Assert.Equal("Не вдалося підключитися до бази даних.", result.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldExportDatabaseAndReturnFilePath_WhenRequestIsValid()
    {
        const string filePath = @"C:\Backups\boardy.backup";
        _userSession.Setup(session => session.IsAdminMode).Returns(true);
        _databaseBackupExporter
            .Setup(exporter => exporter.ExportAsync(filePath))
            .ReturnsAsync(Result.Success());

        var result = await _useCase.ExecuteAsync(new CreateDatabaseBackupRequest(filePath));

        Assert.True(result.IsSuccess);
        Assert.Equal(filePath, result.Data);
        _databaseBackupExporter.Verify(exporter => exporter.ExportAsync(filePath), Times.Once);
    }
}
