using Boardy.Domain.Enums;
using Boardy.Domain.Entities;
using Boardy.Application.GameCatalog.ScoreTemplate;
using Boardy.Domain.Shared;
using Boardy.Application.Statistics;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;
using Boardy.Application.Player;

namespace Boardy.Application.Scoring;

public class SaveMatchResultsUseCase
{
    private readonly IMatchRepository _matchRepository;
    private readonly ILogger<SaveMatchResultsUseCase> _logger;
    private readonly IPlayerRepository _playerRepository;
    private readonly IScoreTemplateRepository _scoreTemplateRepository;

    public SaveMatchResultsUseCase(
        IMatchRepository matchRepository,
        IScoreTemplateRepository scoreTemplateRepository,
        IPlayerRepository playerRepository,
        ILogger<SaveMatchResultsUseCase> logger)
    {
        _matchRepository = matchRepository;
        _scoreTemplateRepository = scoreTemplateRepository;
        _playerRepository = playerRepository;
        _logger = logger;
    }

    public async Task<Result<Guid>> ExecuteAsync(SaveMatchResultsRequest request)
    {
        var validationResult = Validate(request);
        if (!validationResult.IsSuccess)
        {
            return Result<Guid>.Failure(validationResult.ErrorMessage!);
        }

        var scoreTemplate = await _scoreTemplateRepository.GetByIdAsync(request.ScoreTemplateId);
        if (scoreTemplate is null)
        {
            _logger.LogWarning("ScoreTemplate {TemplateId} not found.", request.ScoreTemplateId);
            return Result<Guid>.Failure("Шаблон підрахунку балів не знайдено.");
        }

        var criteriaById = scoreTemplate.Criteria.ToDictionary(criterion => criterion.Id);
        var criterionValidationResult = ValidateCriterionScores(request, criteriaById);
        if (!criterionValidationResult.IsSuccess)
        {
            return Result<Guid>.Failure(criterionValidationResult.ErrorMessage!);
        }

        var requestedPlayerIds = request.ParticipantScores
            .Select(score => score.PlayerId)
            .ToList();

        var existingPlayers = await _playerRepository.GetByIdsAsync(requestedPlayerIds);
        if (existingPlayers.Count(player => !player.IsDeleted) != requestedPlayerIds.Count)
        {
            _logger.LogWarning("One or more players for match with template {TemplateId} were not found.", request.ScoreTemplateId);
            return Result<Guid>.Failure("Одного або кількох гравців не знайдено.");
        }

        var match = new Match(request.ScoreTemplateId);

        foreach (var participantScore in request.ParticipantScores)
        {
            var participant = new MatchParticipant(participantScore.PlayerId);
            var totalScore = participantScore.CriterionScores.Sum(score =>
                criteriaById[score.CriterionId].IsNegative ? -score.Score : score.Score);

            foreach (var criterionScore in participantScore.CriterionScores)
            {
                participant.UpdateCriterionScore(criterionScore.CriterionId, criterionScore.Score);
            }

            participant.UpdateTotalScore(totalScore);
            match.AddParticipant(participant);
        }

        var highestScore = match.Participants.Max(participant => participant.TotalScore);
        var winnerIds = match.Participants
            .Where(participant => participant.TotalScore == highestScore)
            .Select(participant => participant.Id)
            .ToList();

        match.SetWinners(winnerIds);
        match.ChangeStatus(MatchStatus.Completed);

        await _matchRepository.AddAsync(match);

        _logger.LogInformation("Successfully created and saved results for match {MatchId}.", match.Id);

        return Result<Guid>.Success(match.Id);
    }

    private Result ValidateCriterionScores(
        SaveMatchResultsRequest request,
        IReadOnlyDictionary<Guid, ScoreCriterion> criteriaById)
    {
        var containsInvalidCriterionScores = request.ParticipantScores.Any(participantScore =>
            participantScore.CriterionScores.Count != criteriaById.Count ||
            participantScore.CriterionScores.Select(score => score.CriterionId).Distinct().Count() != participantScore.CriterionScores.Count ||
            participantScore.CriterionScores.Any(score => !criteriaById.ContainsKey(score.CriterionId)));

        if (containsInvalidCriterionScores)
        {
            _logger.LogWarning("Validation failed: Criterion scores are incomplete or invalid for template {TemplateId}.", request.ScoreTemplateId);
            return Result.Failure("Для кожного учасника потрібно вказати бали за всіма критеріями.");
        }

        return Result.Success();
    }

    private Result Validate(SaveMatchResultsRequest request)
    {
        if (request.ScoreTemplateId == Guid.Empty)
        {
            _logger.LogWarning("Validation failed: ScoreTemplateId is empty.");
            return Result.Failure("Не вказано шаблон підрахунку балів.");
        }

        if (request.ParticipantScores is null || request.ParticipantScores.Count == 0)
        {
            _logger.LogWarning("Validation failed: No participant scores provided.");
            return Result.Failure("Не вказано результати учасників.");
        }

        if (request.ParticipantScores.Any(score => score.PlayerId == Guid.Empty))
        {
            _logger.LogWarning("Validation failed: Empty PlayerId found.");
            return Result.Failure("Некоректний ідентифікатор гравця.");
        }

        if (request.ParticipantScores.Select(score => score.PlayerId).Distinct().Count() != request.ParticipantScores.Count)
        {
            _logger.LogWarning("Validation failed: Duplicate player scores found.");
            return Result.Failure("Результати одного учасника не можуть бути вказані двічі.");
        }

        return Result.Success();
    }
}
