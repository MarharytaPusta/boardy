using System;
using System.Threading;
using System.Threading.Tasks;

namespace Boardy.Application.Statistics;

public interface ICriterionStatisticsRepository
{
    Task<GameCriterionStatisticsDto?> GetByGameIdAsync(
        Guid gameId,
        CancellationToken cancellationToken = default);
}
