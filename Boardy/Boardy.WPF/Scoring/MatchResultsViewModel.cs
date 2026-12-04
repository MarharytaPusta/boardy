using Boardy.Application.Scoring;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace Boardy.WPF.Scoring;

public partial class MatchResultsViewModel : ObservableObject
{
    private readonly PrepareNewMatchUseCase _prepareNewMatchUseCase;
    private readonly GetMatchResultsUseCase _getMatchResultsUseCase;
    private readonly SaveMatchResultsUseCase _saveMatchResultsUseCase;
    private readonly UpdateMatchResultsUseCase _updateMatchResultsUseCase;

    private Guid _matchId;
    private Guid _scoreTemplateId;
    private object? _callerViewModel;
    private bool _isEditingCompletedMatch;

    public bool IsEditingCompletedMatch
    {
        get => _isEditingCompletedMatch;
        private set
        {
            if (SetProperty(ref _isEditingCompletedMatch, value))
            {
                OnPropertyChanged(nameof(SaveButtonText));
            }
        }
    }


    [ObservableProperty]
    private ObservableCollection<MatchParticipantResultItem> _participants = new();

    [ObservableProperty]
    private string _matchDate = string.Empty;

    [ObservableProperty]
    private string _gameName = string.Empty;

    [ObservableProperty]
    private string _matchStatus = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;


    private bool _canSaveResults;

    public bool CanSaveResults
    {
        get => _canSaveResults;
        set => SetProperty(ref _canSaveResults, value);
    }

    public string SaveButtonText => _isEditingCompletedMatch
        ? "Зберегти зміни"
        : "Зберегти результати";

    public MatchResultsViewModel(
        PrepareNewMatchUseCase prepareNewMatchUseCase,
        GetMatchResultsUseCase getMatchResultsUseCase,
        SaveMatchResultsUseCase saveMatchResultsUseCase,
        UpdateMatchResultsUseCase updateMatchResultsUseCase)
    {
        _prepareNewMatchUseCase = prepareNewMatchUseCase;
        _getMatchResultsUseCase = getMatchResultsUseCase;
        _saveMatchResultsUseCase = saveMatchResultsUseCase;
        _updateMatchResultsUseCase = updateMatchResultsUseCase;
    }

    public void Initialize(
            Guid scoreTemplateId,
            IReadOnlyList<Guid> playerIds,
            SelectMatchGameViewModel callerViewModel)
    {
        _matchId = Guid.Empty;
        _scoreTemplateId = scoreTemplateId;
        _callerViewModel = callerViewModel;
        IsEditingCompletedMatch = false;
        _ = LoadNewMatchSetupAsync(scoreTemplateId, playerIds);
    }

    public void InitializeForEditing(Guid matchId, MatchHistoryViewModel callerViewModel)
    {
        _matchId = matchId;
        _scoreTemplateId = Guid.Empty;
        _callerViewModel = callerViewModel;
        IsEditingCompletedMatch = true;
        _ = LoadMatchResultsAsync(matchId);
    }

    private async Task LoadNewMatchSetupAsync(Guid scoreTemplateId, IReadOnlyList<Guid> playerIds)
    {
        var result = await _prepareNewMatchUseCase.ExecuteAsync(
            new PrepareNewMatchRequest(scoreTemplateId, playerIds));

        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Не вдалося підготувати форму підрахунку балів.";
            CanSaveResults = false;
            return;
        }

        ErrorMessage = string.Empty;
        GameName = result.Data.GameName;
        MatchDate = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        MatchStatus = "У процесі";
        CanSaveResults = true;

        Participants = new ObservableCollection<MatchParticipantResultItem>(
            result.Data.Participants.Select(participant => new MatchParticipantResultItem(
                participant.PlayerId,
                participant.PlayerName,
                totalScore: 0,
                isWinner: false,
                result.Data.Criteria,
                Array.Empty<CriterionResultDto>())));
    }

    private async Task LoadMatchResultsAsync(Guid matchId)
    {
        var result = await _getMatchResultsUseCase.ExecuteAsync(new GetMatchResultsRequest(matchId));

        if (!result.IsSuccess || result.Data is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Не вдалося завантажити результати партії.";
            return;
        }

        ErrorMessage = string.Empty;
        GameName = result.Data.GameName;
        MatchDate = result.Data.Date.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
        MatchStatus = result.Data.Status == Boardy.Domain.Enums.MatchStatus.Completed ? "Завершена" : "У процесі";
        CanSaveResults = result.Data.Status == Boardy.Domain.Enums.MatchStatus.InProgress
            || _isEditingCompletedMatch;

        Participants = new ObservableCollection<MatchParticipantResultItem>(
            result.Data.Participants.Select(participant => new MatchParticipantResultItem(
                participant.Id,
                participant.PlayerName,
                participant.TotalScore,
                participant.IsWinner,
                result.Data.Criteria,
                participant.CriterionResults)));
    }

    [RelayCommand]
    private async Task SaveResultsAsync()
    {
        if (!CanSaveResults)
        {
            return;
        }

        var parsedParticipants = new List<(Guid Id, List<CriterionScoreRequest> Scores)>();

        foreach (var participant in Participants)
        {
            var criterionScores = new List<CriterionScoreRequest>();
            foreach (var criterion in participant.Criteria)
            {
                if (!int.TryParse(criterion.ScoreText, out var score))
                {
                    ErrorMessage = $"Значення критерію «{criterion.Name}» для гравця {participant.PlayerName} має бути цілим числом.";
                    return;
                }

                criterionScores.Add(new CriterionScoreRequest(criterion.Id, score));
            }

            parsedParticipants.Add((participant.Id, criterionScores));
        }

        if (_isEditingCompletedMatch)
        {
            var updateScores = parsedParticipants
                .Select(p => new MatchParticipantScoreRequest(p.Id, p.Scores))
                .ToList();

            var updateResult = await _updateMatchResultsUseCase.ExecuteAsync(
                new UpdateMatchResultsRequest(_matchId, updateScores));

            if (!updateResult.IsSuccess)
            {
                ErrorMessage = updateResult.ErrorMessage ?? "Не вдалося зберегти результати партії.";
                return;
            }

            await LoadMatchResultsAsync(_matchId);

            if (_callerViewModel is MatchHistoryViewModel matchHistoryViewModel)
            {
                await matchHistoryViewModel.LoadMatchesAsync();
                WeakReferenceMessenger.Default.Send(new Messages.NavigationMessage(matchHistoryViewModel));
            }

            return;
        }

        var newMatchScores = parsedParticipants
            .Select(p => new NewMatchParticipantScoreRequest(p.Id, p.Scores))
            .ToList();

        var saveResult = await _saveMatchResultsUseCase.ExecuteAsync(
            new SaveMatchResultsRequest(_scoreTemplateId, newMatchScores));

        if (!saveResult.IsSuccess)
        {
            ErrorMessage = saveResult.ErrorMessage ?? "Не вдалося зберегти результати партії.";
            return;
        }

        _matchId = saveResult.Data;
        await LoadMatchResultsAsync(_matchId);

        var matchCompletionVm = App.ServiceProvider.GetRequiredService<MatchCompletionViewModel>();
        matchCompletionVm.Initialize(this);
        WeakReferenceMessenger.Default.Send(new Messages.NavigationMessage(matchCompletionVm));
    }

    [RelayCommand]
    private void GoBack()
    {
        if (_callerViewModel is not null)
        {
            WeakReferenceMessenger.Default.Send(new Messages.NavigationMessage(_callerViewModel));
        }
    }
}

public partial class MatchParticipantResultItem : ObservableObject
{
    public Guid Id { get; }
    public string PlayerName { get; }
    public int TotalScore { get; }
    public int PreviousTotalScore { get; }

    public ObservableCollection<CriterionScoreItem> Criteria { get; } = new();
    public string TotalScoreText => CalculateTotal().ToString();

    public bool IsWinner { get; }

    public MatchParticipantResultItem(
        Guid id,
        string playerName,
        int totalScore,
        bool isWinner,
        IEnumerable<ScoreCriterionDto> criteria,
        IEnumerable<CriterionResultDto> criterionResults)
    {
        Id = id;
        PlayerName = playerName;
        TotalScore = totalScore;
        PreviousTotalScore = totalScore;
        IsWinner = isWinner;

        var scoresByCriterion = criterionResults.ToDictionary(result => result.CriterionId, result => result.Score);
        foreach (var criterion in criteria)
        {
            var hasSavedScore = scoresByCriterion.TryGetValue(criterion.Id, out var score);
            var item = new CriterionScoreItem(
                criterion.Id,
                criterion.Name,
                criterion.IsNegative,
                hasSavedScore ? score.ToString() : string.Empty,
                hasSavedScore ? score : null);

            item.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(CriterionScoreItem.ScoreText))
                {
                    OnPropertyChanged(nameof(TotalScoreText));
                }
            };
            Criteria.Add(item);
        }
    }

    private int CalculateTotal()
    {
        return Criteria.Sum(criterion =>
        {
            if (!int.TryParse(criterion.ScoreText, out var score))
            {
                return 0;
            }

            return criterion.IsNegative ? -score : score;
        });
    }
}

public partial class CriterionScoreItem : ObservableObject
{
    public Guid Id { get; }
    public string Name { get; }
    public bool IsNegative { get; }

    public string PreviousScoreText { get; }
    public bool HasPreviousScore { get; }

    [ObservableProperty]
    private string _scoreText;

    public CriterionScoreItem(Guid id, string name, bool isNegative, string scoreText, int? previousScore = null)
    {
        Id = id;
        Name = isNegative ? $"{name} (штраф)" : name;
        IsNegative = isNegative;
        _scoreText = scoreText;
        HasPreviousScore = previousScore.HasValue;
        PreviousScoreText = previousScore.HasValue ? $"Було: {previousScore.Value}" : string.Empty;
    }
}
