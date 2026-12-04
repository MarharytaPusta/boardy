using Boardy.Application.GameCatalog.Game;
using Boardy.Application.GameCatalog.ScoreTemplate;
using Boardy.Application.Player;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Boardy.Application.Scoring;

public record PrepareNewMatchRequest(
    Guid ScoreTemplateId,
    IReadOnlyList<Guid> PlayerIds);

public record NewMatchParticipantDto(
    Guid PlayerId,
    string PlayerName);

public record NewMatchSetupDto(
    Guid ScoreTemplateId,
    string GameName,
    IReadOnlyList<ScoreCriterionDto> Criteria,
    IReadOnlyList<NewMatchParticipantDto> Participants);

public class PrepareNewMatchUseCase
{
    private readonly IScoreTemplateRepository _scoreTemplateRepository;
    private readonly IGameRepository _gameRepository;
    private readonly IPlayerRepository _playerRepository;
    private readonly ILogger<PrepareNewMatchUseCase> _logger;

    public PrepareNewMatchUseCase(
        IScoreTemplateRepository scoreTemplateRepository,
        IGameRepository gameRepository,
        IPlayerRepository playerRepository,
        ILogger<PrepareNewMatchUseCase> logger)
    {
        _scoreTemplateRepository = scoreTemplateRepository;
        _gameRepository = gameRepository;
        _playerRepository = playerRepository;
        _logger = logger;
    }

    public async Task<Result<NewMatchSetupDto>> ExecuteAsync(PrepareNewMatchRequest request)
    {
        if (request.ScoreTemplateId == Guid.Empty)
        {
            return Result<NewMatchSetupDto>.Failure("Шаблон підрахунку балів не вказано.");
        }

        if (request.PlayerIds is null || request.PlayerIds.Count == 0)
        {
            return Result<NewMatchSetupDto>.Failure("Для початку партії необхідно обрати хоча б одного гравця.");
        }

        var scoreTemplate = await _scoreTemplateRepository.GetByIdAsync(request.ScoreTemplateId);
        if (scoreTemplate is null)
        {
            _logger.LogWarning("ScoreTemplate {TemplateId} not found.", request.ScoreTemplateId);
            return Result<NewMatchSetupDto>.Failure("Шаблон підрахунку балів не знайдено.");
        }

        var allGames = await _gameRepository.GetAllAsync();
        var gameName = allGames
            .FirstOrDefault(game => game.ScoreTemplates.Any(template => template.Id == request.ScoreTemplateId))
            ?.Name ?? string.Empty;

        var players = await _playerRepository.GetByIdsAsync(request.PlayerIds);
        var playersById = players
            .Where(player => !player.IsDeleted)
            .ToDictionary(player => player.Id);

        var participants = new List<NewMatchParticipantDto>(request.PlayerIds.Count);
        foreach (var playerId in request.PlayerIds)
        {
            if (!playersById.TryGetValue(playerId, out var player))
            {
                return Result<NewMatchSetupDto>.Failure("Одного з обраних гравців не знайдено.");
            }

            participants.Add(new NewMatchParticipantDto(player.Id, player.Name));
        }

        var criteria = scoreTemplate.Criteria
            .Select(criterion => new ScoreCriterionDto(
                criterion.Id,
                criterion.Name,
                criterion.IsNegative))
            .ToList();

        return Result<NewMatchSetupDto>.Success(
            new NewMatchSetupDto(request.ScoreTemplateId, gameName, criteria, participants));
    }
}