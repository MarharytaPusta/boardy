using Boardy.Application.Authentication.Admin;
using Boardy.Application.GameCatalog.Game;
using Boardy.Application.GameCatalog.ScoreTemplate;
using Boardy.Application.Scoring;
using Boardy.Domain.Entities;
using Boardy.Domain.Enums;
using Microsoft.Extensions.Logging;
using Moq;
using DomainGame = Boardy.Domain.Entities.Game;
using DomainScoreTemplate = Boardy.Domain.Entities.ScoreTemplate;

namespace Boardy.Application.Tests.GameCatalog.ScoreTemplate;

public class DeleteScoreTemplateUseCaseTests
{
    private readonly Mock<IGameRepository> _gameRepositoryMock = new();
    private readonly Mock<IMatchRepository> _matchRepositoryMock = new();
    private readonly Mock<IUserSession> _userSessionMock = new();
    private readonly DeleteScoreTemplateUseCase _useCase;

    public DeleteScoreTemplateUseCaseTests()
    {
        _userSessionMock.Setup(session => session.IsAdminMode).Returns(true);
        var loggerMock = new Mock<ILogger<DeleteScoreTemplateUseCase>>();

        _useCase = new DeleteScoreTemplateUseCase(
            _gameRepositoryMock.Object,
            _matchRepositoryMock.Object,
            _userSessionMock.Object,
            loggerMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequestAndMultipleTemplates_DeletesTemplate()
    {
        var (game, templates) = CreateGameWithTemplates("Базовий", "Доповнення");
        var templateToDelete = templates[1];
        var remainingTemplate = templates[0];
        var request = new DeleteScoreTemplateRequest(game.Id, templateToDelete.Id);

        _gameRepositoryMock
            .Setup(repository => repository.GetByIdAsync(game.Id))
            .ReturnsAsync(game);
        _matchRepositoryMock
            .Setup(repository => repository.ExistsByScoreTemplateIdAsync(templateToDelete.Id))
            .ReturnsAsync(false);

        var result = await _useCase.ExecuteAsync(request);

        Assert.True(result.IsSuccess);
        var singleTemplate = Assert.Single(game.ScoreTemplates);
        Assert.Equal(remainingTemplate.Id, singleTemplate.Id);
        _gameRepositoryMock.Verify(repository => repository.UpdateAsync(game), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenUserIsNotAdmin_ReturnsFailure()
    {
        _userSessionMock.Setup(session => session.IsAdminMode).Returns(false);
        var request = new DeleteScoreTemplateRequest(Guid.NewGuid(), Guid.NewGuid());

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Видаляти шаблони підрахунку балів може лише адміністратор.", result.ErrorMessage);
        _gameRepositoryMock.Verify(repository => repository.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
        _gameRepositoryMock.Verify(repository => repository.UpdateAsync(It.IsAny<DomainGame>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameIdIsEmpty_ReturnsFailure()
    {
        var request = new DeleteScoreTemplateRequest(Guid.Empty, Guid.NewGuid());

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Некоректний ідентифікатор гри.", result.ErrorMessage);
        _gameRepositoryMock.Verify(repository => repository.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenScoreTemplateIdIsEmpty_ReturnsFailure()
    {
        var request = new DeleteScoreTemplateRequest(Guid.NewGuid(), Guid.Empty);

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Некоректний ідентифікатор шаблону.", result.ErrorMessage);
        _gameRepositoryMock.Verify(repository => repository.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameDoesNotExist_ReturnsFailure()
    {
        var gameId = Guid.NewGuid();
        var request = new DeleteScoreTemplateRequest(gameId, Guid.NewGuid());

        _gameRepositoryMock
            .Setup(repository => repository.GetByIdAsync(gameId))
            .ReturnsAsync((DomainGame?)null);

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Гру не знайдено в базі даних.", result.ErrorMessage);
        _matchRepositoryMock.Verify(
            repository => repository.ExistsByScoreTemplateIdAsync(It.IsAny<Guid>()),
            Times.Never);
        _gameRepositoryMock.Verify(repository => repository.UpdateAsync(It.IsAny<DomainGame>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTemplateDoesNotBelongToGame_ReturnsFailure()
    {
        var (game, _) = CreateGameWithTemplates("Базовий", "Доповнення");
        var request = new DeleteScoreTemplateRequest(game.Id, Guid.NewGuid());

        _gameRepositoryMock
            .Setup(repository => repository.GetByIdAsync(game.Id))
            .ReturnsAsync(game);

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Шаблон підрахунку балів не знайдено.", result.ErrorMessage);
        _matchRepositoryMock.Verify(
            repository => repository.ExistsByScoreTemplateIdAsync(It.IsAny<Guid>()),
            Times.Never);
        _gameRepositoryMock.Verify(repository => repository.UpdateAsync(It.IsAny<DomainGame>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameHasOnlyOneTemplate_ReturnsFailure()
    {
        var (game, templates) = CreateGameWithTemplates("Єдиний шаблон");
        var onlyTemplate = templates[0];
        var request = new DeleteScoreTemplateRequest(game.Id, onlyTemplate.Id);

        _gameRepositoryMock
            .Setup(repository => repository.GetByIdAsync(game.Id))
            .ReturnsAsync(game);

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal(
            "Неможливо видалити єдиний шаблон гри. Гра повинна мати хоча б один шаблон підрахунку балів.",
            result.ErrorMessage);
        _matchRepositoryMock.Verify(
            repository => repository.ExistsByScoreTemplateIdAsync(It.IsAny<Guid>()),
            Times.Never);
        _gameRepositoryMock.Verify(repository => repository.UpdateAsync(It.IsAny<DomainGame>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTemplateIsUsedInMatches_ReturnsFailure()
    {
        var (game, templates) = CreateGameWithTemplates("Базовий", "Турнірний");
        var templateInUse = templates[1];
        var request = new DeleteScoreTemplateRequest(game.Id, templateInUse.Id);

        _gameRepositoryMock
            .Setup(repository => repository.GetByIdAsync(game.Id))
            .ReturnsAsync(game);
        _matchRepositoryMock
            .Setup(repository => repository.ExistsByScoreTemplateIdAsync(templateInUse.Id))
            .ReturnsAsync(true);

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal(
            "Неможливо видалити шаблон, оскільки за ним уже створені або зіграні партії.",
            result.ErrorMessage);
        _gameRepositoryMock.Verify(repository => repository.UpdateAsync(It.IsAny<DomainGame>()), Times.Never);
    }

    private static (DomainGame Game, List<DomainScoreTemplate> Templates) CreateGameWithTemplates(
        params string[] templateNames)
    {
        var game = new DomainGame("Крила", "Опис гри", 1, 5, GameStatus.Active);
        var templates = new List<DomainScoreTemplate>();

        foreach (var name in templateNames)
        {
            var template = new DomainScoreTemplate(name);
            template.AddCriterion(new ScoreCriterion("Очки"));
            game.AddScoreTemplate(template);
            templates.Add(template);
        }

        return (game, templates);
    }
}