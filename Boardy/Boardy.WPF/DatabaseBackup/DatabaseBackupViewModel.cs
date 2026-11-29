using Boardy.Application.Authentication.Admin;
using Boardy.Application.DatabaseBackup;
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
    private readonly IUserSession _userSession;
    private readonly ILogger<DatabaseBackupViewModel> _logger;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _successMessage = string.Empty;

    public DatabaseBackupViewModel(
        CreateDatabaseBackupUseCase createDatabaseBackupUseCase,
        IUserSession userSession,
        ILogger<DatabaseBackupViewModel> logger)
    {
        _createDatabaseBackupUseCase = createDatabaseBackupUseCase;
        _userSession = userSession;
        _logger = logger;
    }

    [RelayCommand]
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

        var result = await _createDatabaseBackupUseCase.ExecuteAsync(
            new CreateDatabaseBackupRequest(saveFileDialog.FileName));

        if (result.IsSuccess && result.Data is not null)
        {
            SuccessMessage = $"Резервну копію успішно створено: {result.Data}";
            return;
        }

        ErrorMessage = result.ErrorMessage ?? "Не вдалося створити резервну копію бази даних.";
    }

    [RelayCommand]
    private void GoBack()
    {
        var homeViewModel = App.ServiceProvider.GetRequiredService<HomeViewModel>();
        WeakReferenceMessenger.Default.Send(new Messages.NavigationMessage(homeViewModel));
    }
}
