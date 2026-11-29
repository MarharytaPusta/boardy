using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Boardy.Application.Statistics;

public class GetGameCriterionStatisticsUseCase
{
    private readonly ICriterionStatisticsRepository _repository;
    private readonly ILogger<GetGameCriterionStatisticsUseCase> _logger;

    public GetGameCriterionStatisticsUseCase(
        ICriterionStatisticsRepository repository,
        ILogger<GetGameCriterionStatisticsUseCase> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<Result<GameCriterionStatisticsDto>> ExecuteAsync(
        Guid gameId,
        CancellationToken cancellationToken = default)
    {
        if (gameId == Guid.Empty)
        {
            _logger.LogWarning("Validation failed: GameId is empty when loading criterion statistics.");
            return Result<GameCriterionStatisticsDto>.Failure("Некоректний ідентифікатор гри.");
        }

        var statistics = await _repository.GetByGameIdAsync(gameId, cancellationToken);

        if (statistics is null)
        {
            _logger.LogWarning("Game with ID {GameId} was not found when loading criterion statistics.", gameId);
            return Result<GameCriterionStatisticsDto>.Failure("Гру не знайдено.");
        }

        _logger.LogInformation(
            "Loaded criterion statistics for game {GameId}: {CriteriaCount} unique criteria.",
            gameId,
            statistics.Criteria.Count);

        return Result<GameCriterionStatisticsDto>.Success(statistics);
    }
}