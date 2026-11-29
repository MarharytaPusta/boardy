using Boardy.Application.Statistics;
using Boardy.WPF.GameCatalog;
using Boardy.WPF.Messages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Boardy.WPF.Statistics;

public class GameStatisticsViewModel : ObservableObject
{
    private const string SortByWins = "Кількістю перемог";
    private const string SortByMatches = "Кількістю партій";
    private const string SortByBestScore = "Найкращим результатом";

    private readonly GetGameStatisticsUseCase _getGameStatisticsUseCase;
    private readonly GetGameCriterionStatisticsUseCase _getGameCriterionStatisticsUseCase;

    private List<GamePlayerStatDto> _rawPlayers = new();

    private string _gameName = string.Empty;
    public string GameName
    {
        get => _gameName;
        set => SetProperty(ref _gameName, value);
    }

    private int _totalPlayedMatches;
    public int TotalPlayedMatches
    {
        get => _totalPlayedMatches;
        set => SetProperty(ref _totalPlayedMatches, value);
    }

    private string _highestScoreDisplay = "—";
    public string HighestScoreDisplay
    {
        get => _highestScoreDisplay;
        set => SetProperty(ref _highestScoreDisplay, value);
    }

    private string _topResultsSummary = "Ще немає зіграних партій";
    public string TopResultsSummary
    {
        get => _topResultsSummary;
        set => SetProperty(ref _topResultsSummary, value);
    }

    private string _errorMessage = string.Empty;
    public string ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    private bool _isPlayersTabSelected = true;
    public bool IsPlayersTabSelected
    {
        get => _isPlayersTabSelected;
        set
        {
            if (SetProperty(ref _isPlayersTabSelected, value))
            {
                OnPropertyChanged(nameof(IsCriteriaTabSelected));
            }
        }
    }

    public bool IsCriteriaTabSelected => !IsPlayersTabSelected;

    public List<string> SortOptions { get; } = new()
    {
        SortByWins,
        SortByMatches,
        SortByBestScore
    };

    private string _selectedSortOption = SortByWins;
    public string SelectedSortOption
    {
        get => _selectedSortOption;
        set
        {
            if (SetProperty(ref _selectedSortOption, value))
            {
                ApplySorting();
            }
        }
    }

    public ObservableCollection<GamePlayerStatRowViewModel> Players { get; } = new();
    public ObservableCollection<CriterionStatRowViewModel> Criteria { get; } = new();

    public bool HasCriteria => Criteria.Count > 0;

    public ICommand BackCommand { get; }
    public ICommand ShowPlayersTabCommand { get; }
    public ICommand ShowCriteriaTabCommand { get; }

    public GameStatisticsViewModel(GetGameStatisticsUseCase getGameStatisticsUseCase, GetGameCriterionStatisticsUseCase getGameCriterionStatisticsUseCase)
    {
        _getGameStatisticsUseCase = getGameStatisticsUseCase;
        _getGameCriterionStatisticsUseCase = getGameCriterionStatisticsUseCase;

        BackCommand = new AsyncRelayCommand(NavigateBackAsync);
        ShowPlayersTabCommand = new RelayCommand(() => IsPlayersTabSelected = true);
        ShowCriteriaTabCommand = new RelayCommand(() => IsPlayersTabSelected = false);
    }

    private static async Task NavigateBackAsync()
    {
        var gameCatalogViewModel = App.ServiceProvider.GetRequiredService<GameCatalogViewModel>();
        await gameCatalogViewModel.LoadGamesAsync();
        WeakReferenceMessenger.Default.Send(new NavigationMessage(gameCatalogViewModel));
    }

    public async Task LoadAsync(Guid gameId)
    {
        ErrorMessage = string.Empty;

        var statsResult = await _getGameStatisticsUseCase.ExecuteAsync(gameId, topResultsLimit: 3);

        if (!statsResult.IsSuccess || statsResult.Data is null)
        {
            ErrorMessage = statsResult.ErrorMessage ?? "Не вдалося завантажити статистику гри.";
            return;
        }

        var stats = statsResult.Data;
        GameName = stats.GameName;
        TotalPlayedMatches = stats.TotalPlayedMatches;
        _rawPlayers = stats.Players.ToList();

        if (stats.TopResults.Count > 0)
        {
            var bestScore = stats.TopResults[0].Score;
            var recordHolders = _rawPlayers
                .Where(p => p.BestScoreInGame == bestScore)
                .Select(p => FormatPlayerName(p.PlayerName, p.IsPlayerDeleted))
                .ToList();

            if (recordHolders.Count == 0)
            {
                recordHolders = stats.TopResults
                    .Where(r => r.Score == bestScore)
                    .Select(r => FormatPlayerName(r.PlayerName, r.IsPlayerDeleted))
                    .ToList();
            }

            HighestScoreDisplay = $"{bestScore} ({string.Join(", ", recordHolders)})";
            TopResultsSummary = BuildTopResultsSummary(stats.TopResults);
        }
        else
        {
            HighestScoreDisplay = "—";
            TopResultsSummary = "Ще немає зіграних партій";
        }

        _rawPlayers = stats.Players.ToList();
        ApplySorting();

        var criteriaResult = await _getGameCriterionStatisticsUseCase.ExecuteAsync(gameId);
        Criteria.Clear();

        if (criteriaResult.IsSuccess && criteriaResult.Data is not null)
        {
            int index = 1;
            foreach (var item in criteriaResult.Data.Criteria)
            {
                string minSummary;
                string maxSummary;

                if (!item.HasResults || item.MinScore is null || item.MaxScore is null)
                {
                    minSummary = "немає даних";
                    maxSummary = "немає даних";
                }
                else
                {
                    var minPlayersList = string.Join(", ", item.MinScorePlayers.Select(p =>
                        FormatPlayerName(p.PlayerName, p.IsPlayerDeleted)));
                    var maxPlayersList = string.Join(", ", item.MaxScorePlayers.Select(p =>
                        FormatPlayerName(p.PlayerName, p.IsPlayerDeleted)));

                    minSummary = $"{item.MinScore} ({minPlayersList})";
                    maxSummary = $"{item.MaxScore} ({maxPlayersList})";
                }

                Criteria.Add(new CriterionStatRowViewModel(
                    Index: index++,
                    CriterionName: item.CriterionName,
                    MinSummary: minSummary,
                    MaxSummary: maxSummary));
            }
        }

        OnPropertyChanged(nameof(HasCriteria));
    }

    private static string BuildTopResultsSummary(IReadOnlyList<TopScoreDto> topResults)
    {
        var items = new List<string>(topResults.Count);
        int currentPlace = 1;

        for (int i = 0; i < topResults.Count; i++)
        {
            var current = topResults[i];
            if (i > 0 && current.Score < topResults[i - 1].Score)
            {
                currentPlace = i + 1;
            }

            items.Add($"{currentPlace}. {FormatPlayerName(current.PlayerName, current.IsPlayerDeleted)} — {current.Score}");
        }

        return string.Join("   •   ", items);
    }

    private void ApplySorting()
    {
        IEnumerable<GamePlayerStatDto> sorted = SelectedSortOption switch
        {
            SortByMatches => _rawPlayers
                .OrderByDescending(p => p.MatchesPlayedInGame)
                .ThenByDescending(p => p.WinsInGame)
                .ThenByDescending(p => p.BestScoreInGame),

            SortByBestScore => _rawPlayers
                .OrderByDescending(p => p.BestScoreInGame)
                .ThenByDescending(p => p.WinsInGame)
                .ThenByDescending(p => p.MatchesPlayedInGame),

            _ => _rawPlayers
                .OrderByDescending(p => p.WinsInGame)
                .ThenByDescending(p => p.MatchesPlayedInGame)
                .ThenByDescending(p => p.BestScoreInGame)
        };

        Players.Clear();
        int index = 1;
        foreach (var player in sorted)
        {
            Players.Add(new GamePlayerStatRowViewModel(
                Index: index++,
                PlayerName: FormatPlayerName(player.PlayerName, player.IsPlayerDeleted),
                MatchesPlayed: player.MatchesPlayedInGame,
                WinsCount: player.WinsInGame,
                BestScore: player.BestScoreInGame));
        }
    }

    private static string FormatPlayerName(string name, bool isDeleted)
    {
        var cleanName = name.Trim().Trim('<', '>').Trim();

        if (isDeleted || string.IsNullOrWhiteSpace(cleanName) ||
            cleanName.Equals("видалений", StringComparison.OrdinalIgnoreCase) ||
            cleanName.Equals("видалений гравець", StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrWhiteSpace(cleanName) ||
                   cleanName.Equals("видалений", StringComparison.OrdinalIgnoreCase) ||
                   cleanName.Equals("видалений гравець", StringComparison.OrdinalIgnoreCase)
                ? "видалений гравець"
                : $"{cleanName} · видалений гравець";
        }

        return cleanName;
    }
}

public record GamePlayerStatRowViewModel(
    int Index,
    string PlayerName,
    int MatchesPlayed,
    int WinsCount,
    int BestScore
);

public record CriterionStatRowViewModel(
    int Index,
    string CriterionName,
    string MinSummary,
    string MaxSummary
);