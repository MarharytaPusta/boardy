using Boardy.Application.GameCatalog.ScoreTemplate;
using Boardy.Application.Player;
using Boardy.Application.Scoring;
using Boardy.Domain.Entities;
using Boardy.Domain.Enums;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using DomainMatch = Boardy.Domain.Entities.Match;
using DomainPlayer = Boardy.Domain.Entities.Player;

namespace Boardy.Application.Tests.Scoring.SaveMatchResults;

public class SaveMatchResultsUseCaseTests
{
    private readonly Mock<IMatchRepository> _matchRepositoryMock = new();
    private readonly Mock<IScoreTemplateRepository> _scoreTemplateRepositoryMock = new();
    private readonly Mock<IPlayerRepository> _playerRepositoryMock = new();
    private readonly SaveMatchResultsUseCase _useCase;
    private readonly ScoreTemplate _scoreTemplate;

    public SaveMatchResultsUseCaseTests()
    {
        _scoreTemplate = new ScoreTemplate("Базовий");
        _scoreTemplate.AddCriterion(new ScoreCriterion("Очки"));
        _scoreTemplateRepositoryMock
            .Setup(repository => repository.GetByIdAsync(_scoreTemplate.Id))
            .ReturnsAsync(_scoreTemplate);

        var loggerMock = new Mock<ILogger<SaveMatchResultsUseCase>>();

        _useCase = new SaveMatchResultsUseCase(
            _matchRepositoryMock.Object,
            _scoreTemplateRepositoryMock.Object,
            _playerRepositoryMock.Object,
            loggerMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WithValidResults_CreatesCompletedMatchAndSetsWinner()
    {
        var firstPlayer = new DomainPlayer("Маргарита");
        var secondPlayer = new DomainPlayer("Максим");
        SetupPlayers(firstPlayer, secondPlayer);

        var request = CreateRequest(
            (firstPlayer.Id, 10),
            (secondPlayer.Id, 20));

        DomainMatch? savedMatch = null;
        _matchRepositoryMock
            .Setup(repository => repository.AddAsync(It.IsAny<DomainMatch>()))
            .Callback<DomainMatch>(match => savedMatch = match)
            .Returns(Task.CompletedTask);

        var result = await _useCase.ExecuteAsync(request);

        Assert.True(result.IsSuccess);
        Assert.NotNull(savedMatch);
        Assert.Equal(savedMatch.Id, result.Data);
        Assert.Equal(_scoreTemplate.Id, savedMatch.ScoreTemplateId);
        Assert.Equal(MatchStatus.Completed, savedMatch.Status);

        var participants = savedMatch.Participants.ToList();
        Assert.Equal(2, participants.Count);
        Assert.Equal(10, participants[0].TotalScore);
        Assert.Equal(20, participants[1].TotalScore);
        Assert.False(participants[0].IsWinner);
        Assert.True(participants[1].IsWinner);
        _matchRepositoryMock.Verify(repository => repository.AddAsync(It.IsAny<DomainMatch>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithNegativeCriterion_SubtractsPenaltyFromTotalScore()
    {
        var templateWithPenalty = new ScoreTemplate("Зі штрафами");
        var bonusCriterion = new ScoreCriterion("Монети", isNegative: false);
        var penaltyCriterion = new ScoreCriterion("Борги", isNegative: true);
        templateWithPenalty.AddCriterion(bonusCriterion);
        templateWithPenalty.AddCriterion(penaltyCriterion);

        _scoreTemplateRepositoryMock
            .Setup(repository => repository.GetByIdAsync(templateWithPenalty.Id))
            .ReturnsAsync(templateWithPenalty);

        var firstPlayer = new DomainPlayer("Маргарита");
        var secondPlayer = new DomainPlayer("Максим");
        SetupPlayers(firstPlayer, secondPlayer);

        var request = new SaveMatchResultsRequest(
            templateWithPenalty.Id,
            new List<NewMatchParticipantScoreRequest>
            {
                new(firstPlayer.Id, new List<CriterionScoreRequest>
                {
                    new(bonusCriterion.Id, 30),
                    new(penaltyCriterion.Id, 5)
                }),
                new(secondPlayer.Id, new List<CriterionScoreRequest>
                {
                    new(bonusCriterion.Id, 35),
                    new(penaltyCriterion.Id, 15)
                })
            });

        DomainMatch? savedMatch = null;
        _matchRepositoryMock
            .Setup(repository => repository.AddAsync(It.IsAny<DomainMatch>()))
            .Callback<DomainMatch>(match => savedMatch = match)
            .Returns(Task.CompletedTask);

        var result = await _useCase.ExecuteAsync(request);

        Assert.True(result.IsSuccess);
        Assert.NotNull(savedMatch);
        var participants = savedMatch.Participants.ToList();
        Assert.Equal(25, participants[0].TotalScore);
        Assert.Equal(20, participants[1].TotalScore);
        Assert.True(participants[0].IsWinner);
        Assert.False(participants[1].IsWinner);
    }

    [Fact]
    public async Task ExecuteAsync_WithTie_SetsAllTopParticipantsAsWinners()
    {
        var firstPlayer = new DomainPlayer("Маргарита");
        var secondPlayer = new DomainPlayer("Максим");
        SetupPlayers(firstPlayer, secondPlayer);

        var request = CreateRequest(
            (firstPlayer.Id, 20),
            (secondPlayer.Id, 20));

        DomainMatch? savedMatch = null;
        _matchRepositoryMock
            .Setup(repository => repository.AddAsync(It.IsAny<DomainMatch>()))
            .Callback<DomainMatch>(match => savedMatch = match)
            .Returns(Task.CompletedTask);

        var result = await _useCase.ExecuteAsync(request);

        Assert.True(result.IsSuccess);
        Assert.NotNull(savedMatch);
        Assert.All(savedMatch.Participants, participant => Assert.True(participant.IsWinner));
        _matchRepositoryMock.Verify(repository => repository.AddAsync(It.IsAny<DomainMatch>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyScoreTemplateId_ReturnsFailure()
    {
        var request = new SaveMatchResultsRequest(
            Guid.Empty,
            new List<NewMatchParticipantScoreRequest>());

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Не вказано шаблон підрахунку балів.", result.ErrorMessage);
        _scoreTemplateRepositoryMock.Verify(repository => repository.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
        _matchRepositoryMock.Verify(repository => repository.AddAsync(It.IsAny<DomainMatch>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithDuplicatePlayerResults_ReturnsFailure()
    {
        var playerId = Guid.NewGuid();
        var request = new SaveMatchResultsRequest(
            _scoreTemplate.Id,
            new List<NewMatchParticipantScoreRequest>
            {
                new(playerId, new List<CriterionScoreRequest> { new(_scoreTemplate.Criteria.First().Id, 10) }),
                new(playerId, new List<CriterionScoreRequest> { new(_scoreTemplate.Criteria.First().Id, 20) })
            });

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Результати одного учасника не можуть бути вказані двічі.", result.ErrorMessage);
        _scoreTemplateRepositoryMock.Verify(repository => repository.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
        _matchRepositoryMock.Verify(repository => repository.AddAsync(It.IsAny<DomainMatch>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenScoreTemplateDoesNotExist_ReturnsFailure()
    {
        var missingTemplateId = Guid.NewGuid();
        _scoreTemplateRepositoryMock
            .Setup(repository => repository.GetByIdAsync(missingTemplateId))
            .ReturnsAsync((ScoreTemplate?)null);

        var request = new SaveMatchResultsRequest(
            missingTemplateId,
            new List<NewMatchParticipantScoreRequest>
            {
                new(Guid.NewGuid(), new List<CriterionScoreRequest> { new(_scoreTemplate.Criteria.First().Id, 10) })
            });

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Шаблон підрахунку балів не знайдено.", result.ErrorMessage);
        _matchRepositoryMock.Verify(repository => repository.AddAsync(It.IsAny<DomainMatch>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenPlayerDoesNotExistOrIsDeleted_ReturnsFailure()
    {
        var activePlayer = new DomainPlayer("Маргарита");
        var deletedPlayer = new DomainPlayer("Максим");
        deletedPlayer.MarkAsDeleted();
        SetupPlayers(activePlayer, deletedPlayer);

        var request = CreateRequest(
            (activePlayer.Id, 10),
            (deletedPlayer.Id, 20));

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Одного або кількох гравців не знайдено.", result.ErrorMessage);
        _matchRepositoryMock.Verify(repository => repository.AddAsync(It.IsAny<DomainMatch>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCriterionScoresAreIncomplete_ReturnsFailure()
    {
        var player = new DomainPlayer("Маргарита");
        SetupPlayers(player);

        var request = new SaveMatchResultsRequest(
            _scoreTemplate.Id,
            new List<NewMatchParticipantScoreRequest>
            {
                new(player.Id, new List<CriterionScoreRequest>())
            });

        var result = await _useCase.ExecuteAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("Для кожного учасника потрібно вказати бали за всіма критеріями.", result.ErrorMessage);
        _matchRepositoryMock.Verify(repository => repository.AddAsync(It.IsAny<DomainMatch>()), Times.Never);
    }

    private void SetupPlayers(params DomainPlayer[] players)
    {
        _playerRepositoryMock
            .Setup(repository => repository.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>()))
            .ReturnsAsync(players.ToList());
    }

    private SaveMatchResultsRequest CreateRequest(params (Guid PlayerId, int Score)[] entries)
    {
        var criterionId = _scoreTemplate.Criteria.First().Id;

        return new SaveMatchResultsRequest(
            _scoreTemplate.Id,
            entries
                .Select(entry => new NewMatchParticipantScoreRequest(
                    entry.PlayerId,
                    new List<CriterionScoreRequest> { new(criterionId, entry.Score) }))
                .ToList());
    }
}