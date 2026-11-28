using Boardy.Application.Authentication.Admin;
using Boardy.Application.GameCatalog.Game;
using Boardy.Application.Scoring;
using Boardy.Domain.Shared;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Boardy.Application.GameCatalog.ScoreTemplate;

public record DeleteScoreTemplateRequest(Guid GameId, Guid ScoreTemplateId);

public class DeleteScoreTemplateUseCase
{
    private readonly IGameRepository _gameRepository;
    private readonly IMatchRepository _matchRepository;
    private readonly IUserSession _userSession;
    private readonly ILogger<DeleteScoreTemplateUseCase> _logger;

    public DeleteScoreTemplateUseCase(
        IGameRepository gameRepository,
        IMatchRepository matchRepository,
        IUserSession userSession,
        ILogger<DeleteScoreTemplateUseCase> logger)
    {
        _gameRepository = gameRepository;
        _matchRepository = matchRepository;
        _userSession = userSession;
        _logger = logger;
    }

    public async Task<Result> ExecuteAsync(DeleteScoreTemplateRequest request)
    {
        _logger.LogInformation(
            "Attempting to delete ScoreTemplate {TemplateId} from Game {GameId}.",
            request.ScoreTemplateId,
            request.GameId);

        var validationResult = Validate(request);
        if (!validationResult.IsSuccess)
        {
            return validationResult;
        }

        var game = await _gameRepository.GetByIdAsync(request.GameId);
        if (game is null)
        {
            _logger.LogWarning("Game with ID {GameId} was not found.", request.GameId);
            return Result.Failure("Гру не знайдено в базі даних.");
        }

        if (!game.ScoreTemplates.Any(template => template.Id == request.ScoreTemplateId))
        {
            _logger.LogWarning(
                "ScoreTemplate {TemplateId} does not belong to Game {GameId}.",
                request.ScoreTemplateId,
                request.GameId);
            return Result.Failure("Шаблон підрахунку балів не знайдено.");
        }

        if (game.ScoreTemplates.Count <= 1)
        {
            _logger.LogWarning(
                "Cannot delete ScoreTemplate {TemplateId} because it is the only template in Game {GameId}.",
                request.ScoreTemplateId,
                request.GameId);
            return Result.Failure("Неможливо видалити єдиний шаблон гри. Гра повинна мати хоча б один шаблон підрахунку балів.");
        }

        bool isUsedInMatches = await _matchRepository.ExistsByScoreTemplateIdAsync(request.ScoreTemplateId);
        if (isUsedInMatches)
        {
            _logger.LogWarning(
                "Cannot delete ScoreTemplate {TemplateId} because it is referenced by existing matches.",
                request.ScoreTemplateId);
            return Result.Failure("Неможливо видалити шаблон, оскільки за ним уже створені або зіграні партії.");
        }

        game.RemoveScoreTemplate(request.ScoreTemplateId);
        await _gameRepository.UpdateAsync(game);

        _logger.LogInformation(
            "Successfully deleted ScoreTemplate {TemplateId} from Game {GameId}.",
            request.ScoreTemplateId,
            request.GameId);

        return Result.Success();
    }

    private Result Validate(DeleteScoreTemplateRequest request)
    {
        if (!_userSession.IsAdminMode)
        {
            _logger.LogWarning(
                "Unauthorized attempt to delete ScoreTemplate {TemplateId}. User is not in admin mode.",
                request.ScoreTemplateId);
            return Result.Failure("Видаляти шаблони підрахунку балів може лише адміністратор.");
        }

        if (request.GameId == Guid.Empty)
        {
            _logger.LogWarning("Validation failed: GameId is empty.");
            return Result.Failure("Некоректний ідентифікатор гри.");
        }

        if (request.ScoreTemplateId == Guid.Empty)
        {
            _logger.LogWarning("Validation failed: ScoreTemplateId is empty.");
            return Result.Failure("Некоректний ідентифікатор шаблону.");
        }

        return Result.Success();
    }
}