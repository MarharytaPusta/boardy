using Boardy.Application.Authentication.Admin;
using Boardy.Application.DatabaseBackup;
using Boardy.Application.Shared;
using Boardy.WPF.Home;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Boardy.WPF.DatabaseBackup;

public partial class DatabaseBackupViewModel : ObservableObject
{
    private readonly CreateDatabaseBackupUseCase _createDatabaseBackupUseCase;
    private readonly RestoreDatabaseBackupUseCase _restoreDatabaseBackupUseCase;
    private readonly IUserSession _userSession;
    private readonly IDialogService _dialogService;
    private readonly ILogger<DatabaseBackupViewModel> _logger;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _successMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateDatabaseBackupCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestoreDatabaseBackupCommand))]
    [NotifyCanExecuteChangedFor(nameof(GoBackCommand))]
    private bool _isBusy;

    public DatabaseBackupViewModel(
        CreateDatabaseBackupUseCase createDatabaseBackupUseCase,
        RestoreDatabaseBackupUseCase restoreDatabaseBackupUseCase,
        IUserSession userSession,
        IDialogService dialogService,
        ILogger<DatabaseBackupViewModel> logger)
    {
        _createDatabaseBackupUseCase = createDatabaseBackupUseCase;
        _restoreDatabaseBackupUseCase = restoreDatabaseBackupUseCase;
        _userSession = userSession;
        _dialogService = dialogService;
        _logger = logger;
    }

    [RelayCommand(CanExecute = nameof(CanManageDatabaseBackup))]
    private async Task CreateDatabaseBackupAsync()
    {
        if (!_userSession.IsAdminMode)
        {
            ErrorMessage = "Створювати резервну копію бази даних може лише адміністратор.";
            return;
        }

        var saveFileDialog = new SaveFileDialog
        {
            Title = "Зберегти резервну копію бази даних",
            Filter = "Резервна копія PostgreSQL (*.backup)|*.backup",
            DefaultExt = ".backup",
            AddExtension = true,
            FileName = $"boardy_{DateTime.Now:yyyyMMdd_HHmmss}.backup"
        };

        if (saveFileDialog.ShowDialog() != true)
        {
            return;
        }

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        _logger.LogInformation("Button 'Створити резервну копію' clicked.");

        IsBusy = true;
        try
        {
            var result = await _createDatabaseBackupUseCase.ExecuteAsync(
                new CreateDatabaseBackupRequest(saveFileDialog.FileName));

            if (result.IsSuccess && result.Data is not null)
            {
                SuccessMessage = $"Резервну копію успішно створено: {result.Data}";
                return;
            }

            ErrorMessage = result.ErrorMessage ?? "Не вдалося створити резервну копію бази даних.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanManageDatabaseBackup))]
    private async Task RestoreDatabaseBackupAsync()
    {
        if (!_userSession.IsAdminMode)
        {
            ErrorMessage = "Відновлювати базу даних може лише адміністратор.";
            return;
        }

        var openFileDialog = new OpenFileDialog
        {
            Title = "Вибрати резервну копію бази даних",
            Filter = "Резервна копія PostgreSQL (*.backup)|*.backup",
            CheckFileExists = true
        };

        if (openFileDialog.ShowDialog() != true)
        {
            return;
        }

        if (!_dialogService.Confirm(
            "Відновлення бази даних",
            "Дані в базі буде замінено даними з резервної копії. Продовжити?"))
        {
            return;
        }

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        _logger.LogInformation("Button 'Відновити базу даних' clicked.");

        IsBusy = true;
        try
        {
            var result = await _restoreDatabaseBackupUseCase.ExecuteAsync(
                new RestoreDatabaseBackupRequest(openFileDialog.FileName));

            if (result.IsSuccess && result.Data is not null)
            {
                SuccessMessage = "Базу даних успішно відновлено. Перезапустіть застосунок, щоб оновити дані.";
                return;
            }

            ErrorMessage = result.ErrorMessage ?? "Не вдалося відновити базу даних.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanManageDatabaseBackup() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanManageDatabaseBackup))]
    private void GoBack()
    {
        var homeViewModel = App.ServiceProvider.GetRequiredService<HomeViewModel>();
        WeakReferenceMessenger.Default.Send(new Messages.NavigationMessage(homeViewModel));
    }
}
