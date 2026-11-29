using Boardy.Application.Statistics;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Boardy.UnitTests.Application.Statistics;

public class GetGameCriterionStatisticsUseCaseTests
{
    private readonly Mock<ICriterionStatisticsRepository> _repositoryMock;
    private readonly Mock<ILogger<GetGameCriterionStatisticsUseCase>> _loggerMock;
    private readonly GetGameCriterionStatisticsUseCase _useCase;

    public GetGameCriterionStatisticsUseCaseTests()
    {
        _repositoryMock = new Mock<ICriterionStatisticsRepository>();
        _loggerMock = new Mock<ILogger<GetGameCriterionStatisticsUseCase>>();
        _useCase = new GetGameCriterionStatisticsUseCase(_repositoryMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameIdIsEmpty_ReturnsFailureAndDoesNotCallRepository()
    {
        var result = await _useCase.ExecuteAsync(Guid.Empty);

        Assert.False(result.IsSuccess);
        Assert.Equal("Некоректний ідентифікатор гри.", result.ErrorMessage);
        _repositoryMock.Verify(
            r => r.GetByGameIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenGameNotFound_ReturnsFailure()
    {
        var gameId = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByGameIdAsync(gameId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((GameCriterionStatisticsDto?)null);

        var result = await _useCase.ExecuteAsync(gameId);

        Assert.False(result.IsSuccess);
        Assert.Equal("Гру не знайдено.", result.ErrorMessage);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task ExecuteAsync_WhenStatisticsExist_ReturnsSuccessWithData()
    {
        var gameId = Guid.NewGuid();
        var player1Id = Guid.NewGuid();
        var player2Id = Guid.NewGuid();

        var expectedDto = new GameCriterionStatisticsDto(
            gameId,
            "Дивокрай",
            new List<CriterionStatItemDto>
            {
                new(
                    CriterionName: "Карти",
                    IsNegative: false,
                    HasResults: true,
                    MinScore: 12,
                    MinScorePlayers: new List<CriterionPlayerRecordDto>
                    {
                        new(player1Id, "Данило", false)
                    },
                    MaxScore: 48,
                    MaxScorePlayers: new List<CriterionPlayerRecordDto>
                    {
                        new(player2Id, "Маргарита", false)
                    })
            });

        _repositoryMock
            .Setup(r => r.GetByGameIdAsync(gameId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedDto);

        var result = await _useCase.ExecuteAsync(gameId);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.Equal("Дивокрай", result.Data.GameName);
        Assert.Single(result.Data.Criteria);
        Assert.Equal("Карти", result.Data.Criteria[0].CriterionName);
        Assert.Equal(12, result.Data.Criteria[0].MinScore);
        Assert.Equal(48, result.Data.Criteria[0].MaxScore);
    }
}