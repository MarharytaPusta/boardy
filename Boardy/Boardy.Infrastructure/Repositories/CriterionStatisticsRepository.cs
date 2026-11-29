using Boardy.Application.Statistics;
using Boardy.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Boardy.Infrastructure.Repositories;

public class CriterionStatisticsRepository : ICriterionStatisticsRepository
{
    private readonly BoardyDbContext _context;

    public CriterionStatisticsRepository(BoardyDbContext context)
    {
        _context = context;
    }

    public async Task<GameCriterionStatisticsDto?> GetByGameIdAsync(
        Guid gameId,
        CancellationToken cancellationToken = default)
    {
        var gameInfo = await _context.Games
            .AsNoTracking()
            .Where(g => g.Id == gameId)
            .Select(g => new { g.Id, g.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (gameInfo is null)
        {
            return null;
        }

        var templatesData = await _context.Games
            .AsNoTracking()
            .Where(g => g.Id == gameId)
            .SelectMany(g => g.ScoreTemplates)
            .Select(st => new
            {
                TemplateId = st.Id,
                Criteria = st.Criteria.Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.IsNegative
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        var allCriteria = templatesData
            .SelectMany(t => t.Criteria)
            .ToList();

        if (allCriteria.Count == 0)
        {
            return new GameCriterionStatisticsDto(
                gameInfo.Id,
                gameInfo.Name,
                Array.Empty<CriterionStatItemDto>());
        }

        var criterionNameById = allCriteria.ToDictionary(
            c => c.Id,
            c => c.Name.Trim());

        var templateIds = templatesData.Select(t => t.TemplateId).ToList();

        var rawCriterionResults = await (
            from match in _context.Matches.AsNoTracking()
            where templateIds.Contains(match.ScoreTemplateId) && match.Status == MatchStatus.Completed
            from participant in match.Participants
            join player in _context.Players.AsNoTracking() on participant.PlayerId equals player.Id
            from criterionResult in participant.CriterionResults
            select new
            {
                criterionResult.ScoreCriterionId,
                criterionResult.Score,
                PlayerId = player.Id,
                PlayerName = player.Name,
                IsPlayerDeleted = player.IsDeleted
            })
            .ToListAsync(cancellationToken);

        var resultsByCriterionName = rawCriterionResults
            .Where(r => criterionNameById.ContainsKey(r.ScoreCriterionId))
            .GroupBy(r => criterionNameById[r.ScoreCriterionId], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.ToList(),
                StringComparer.OrdinalIgnoreCase);

        var uniqueCriteriaStats = allCriteria
            .GroupBy(c => c.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var displayName = group.First().Name.Trim();
                var isNegative = group.First().IsNegative;

                if (!resultsByCriterionName.TryGetValue(displayName, out var results) || results.Count == 0)
                {
                    return new CriterionStatItemDto(
                        CriterionName: displayName,
                        IsNegative: isNegative,
                        HasResults: false,
                        MinScore: null,
                        MinScorePlayers: Array.Empty<CriterionPlayerRecordDto>(),
                        MaxScore: null,
                        MaxScorePlayers: Array.Empty<CriterionPlayerRecordDto>());
                }

                var minScore = results.Min(r => r.Score);
                var maxScore = results.Max(r => r.Score);

                var minPlayers = results
                    .Where(r => r.Score == minScore)
                    .DistinctBy(r => r.PlayerId)
                    .Select(r => new CriterionPlayerRecordDto(r.PlayerId, r.PlayerName, r.IsPlayerDeleted))
                    .ToList();

                var maxPlayers = results
                    .Where(r => r.Score == maxScore)
                    .DistinctBy(r => r.PlayerId)
                    .Select(r => new CriterionPlayerRecordDto(r.PlayerId, r.PlayerName, r.IsPlayerDeleted))
                    .ToList();

                return new CriterionStatItemDto(
                    CriterionName: displayName,
                    IsNegative: isNegative,
                    HasResults: true,
                    MinScore: minScore,
                    MinScorePlayers: minPlayers,
                    MaxScore: maxScore,
                    MaxScorePlayers: maxPlayers);
            })
            .ToList();

        return new GameCriterionStatisticsDto(
            gameInfo.Id,
            gameInfo.Name,
            uniqueCriteriaStats);
    }
}
