using Boardy.Application.GameCatalog.Game;
using Boardy.Application.Scoring;
using Boardy.Domain.Enums;
using Microsoft.Extensions.Logging;
using Moq;

namespace Boardy.Application.Tests.GameCatalog.Game;

public class DeleteGameUseCaseTests
{
    private readonly Mock<IGameRepository> _mockGameRepository;
    private readonly Mock<IMatchRepository> _mockMatchRepository;
    private readonly DeleteGameUseCase _useCase;

    public DeleteGameUseCaseTests()
    {
        _mockGameRepository = new Mock<IGameRepository>();
        _mockMatchRepository = new Mock<IMatchRepository>();
        var mockLogger = new Mock<ILogger<DeleteGameUseCase>>();

        _useCase = new DeleteGameUseCase(
            _mockGameRepository.Object,
            _mockMatchRepository.Object,
            mockLogger.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameDoesNotExist_ReturnsFailure()
    {
        var gameId = Guid.NewGuid();
        var request = new DeleteGameRequest(gameId);

        _mockGameRepository.Setup(repository => repository.GetByIdAsync(gameId))
            .ReturnsAsync((Domain.Entities.Game?)null);

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Гру не знайдено.", result.ErrorMessage);
        _mockMatchRepository.Verify(repository => repository.ExistsByGameIdAsync(It.IsAny<Guid>()), Times.Never);
        _mockGameRepository.Verify(repository => repository.DeleteAsync(It.IsAny<Domain.Entities.Game>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameExistsAndHasNoMatches_DeletesGameAndReturnsSuccess()
    {
        var game = new Domain.Entities.Game("Шахи", "Класична стратегічна гра", 2, 2, GameStatus.Active);
        var request = new DeleteGameRequest(game.Id);

        _mockGameRepository.Setup(repository => repository.GetByIdAsync(game.Id))
            .ReturnsAsync(game);
        _mockMatchRepository.Setup(repository => repository.ExistsByGameIdAsync(game.Id))
            .ReturnsAsync(false);

        var result = await _useCase.ExecuteAsync(request);

        Assert.True(result.IsSuccess);
        Assert.Null(result.ErrorMessage);
        _mockGameRepository.Verify(repository => repository.DeleteAsync(game), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameHasPlayedMatches_ReturnsFailureAndDoesNotDelete()
    {
        var game = new Domain.Entities.Game("Шахи", "Класична стратегічна гра", 2, 2, GameStatus.Active);
        var request = new DeleteGameRequest(game.Id);

        _mockGameRepository.Setup(repository => repository.GetByIdAsync(game.Id))
            .ReturnsAsync(game);
        _mockMatchRepository.Setup(repository => repository.ExistsByGameIdAsync(game.Id))
            .ReturnsAsync(true);

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal(
            "Неможливо видалити гру, оскільки за нею вже зіграні партії. Ви можете перевести її в неактивний стан.",
            result.ErrorMessage);
        _mockGameRepository.Verify(repository => repository.DeleteAsync(It.IsAny<Domain.Entities.Game>()), Times.Never);
    }
}