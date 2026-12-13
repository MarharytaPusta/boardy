using Boardy.Application.Authentication.Admin;
using Boardy.Application.DatabaseBackup;
using Boardy.Application.GameCatalog.Catalog;
using Boardy.Application.GameCatalog.Game;
using Boardy.Application.GameCatalog.ScoreTemplate;
using Boardy.Application.Player;
using Boardy.Application.Scoring;
using Boardy.Application.Shared;
using Boardy.Application.Statistics;
using Boardy.Domain.Authentication;
using Boardy.Infrastructure;
using Boardy.Infrastructure.Authentication;
using Boardy.Infrastructure.DatabaseBackup;
using Boardy.Infrastructure.Repositories;
using Boardy.WPF.Authentication;
using Boardy.WPF.DatabaseBackup;
using Boardy.WPF.GameCatalog;
using Boardy.WPF.Home;
using Boardy.WPF.Player;
using Boardy.WPF.Scoring;
using Boardy.WPF.Services;
using Boardy.WPF.Statistics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using System.Configuration;
using System.Data;
using System.IO;
using System.Windows;

namespace Boardy.WPF
{
    public partial class App : System.Windows.Application
    {

        public static IServiceProvider ServiceProvider { get; private set; } = null!;

        public App()
        {
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.Seq("http://localhost:5341")
                .CreateLogger();

            Log.Information("Boardy application started");
        }
        protected override void OnStartup(StartupEventArgs e)
        {
            var services = new ServiceCollection();

            string appDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Boardy");
            Directory.CreateDirectory(appDataFolder);

            string externalConfigPath = Path.Combine(appDataFolder, "appsettings.json");

            IConfigurationRoot configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .AddJsonFile(externalConfigPath, optional: true, reloadOnChange: false)
                .Build();

            var connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
            

            var pgDumpPath = configuration["Backup:PgDumpPath"] ?? "pg_dump";
            var pgRestorePath = configuration["Backup:PgRestorePath"] ?? "pg_restore";

            services.AddDbContext<BoardyDbContext>(options =>
            {
                options.UseNpgsql(connectionString);
            });

            services.AddLogging(loggingBuilder =>
            {
                loggingBuilder.AddSerilog(dispose: true);
            });

            services.AddSingleton<IPasswordHasher, PasswordHasher>();
            services.AddSingleton<IAdminCredentialsRepository, FileAdminCredentialsRepository>();

            services.AddSingleton<MainViewModel>();

            services.AddTransient<LoginAdminUseCase>();
            services.AddTransient<ChangeAdminPasswordUseCase>();

            services.AddTransient<AdminLoginViewModel>();
            services.AddTransient<AdminChangePasswordViewModel>();

            services.AddTransient<LogoutAdminUseCase>();
            services.AddTransient<HomeViewModel>();

            services.AddScoped<IPlayerRepository, PlayerRepository>();
            services.AddTransient<CreatePlayerUseCase>();
            services.AddTransient<GetAllPlayers>();
            services.AddTransient<GetOverallRatingUseCase>();
            services.AddTransient<GetPlayerStatisticsUseCase>();
            services.AddTransient<UpdatePlayerUseCase>();

            services.AddTransient<DeletePlayerUseCase>();

            services.AddTransient<CreatePlayerViewModel>();
            services.AddTransient<EditPlayerViewModel>();
            services.AddTransient<OverallRatingViewModel>();
            services.AddTransient<PlayerStatisticsViewModel>();

            services.AddSingleton<IUserSession, UserSession>();

            services.AddTransient<IDatabaseBackupExporter>(serviceProvider =>
                new PostgreSqlDatabaseBackupExporter(
                    connectionString,
                    pgDumpPath,
                    serviceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PostgreSqlDatabaseBackupExporter>>()));
            services.AddTransient<IDatabaseBackupImporter>(serviceProvider =>
                new PostgreSqlDatabaseBackupImporter(
                    connectionString,
                    pgRestorePath,
                    serviceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PostgreSqlDatabaseBackupImporter>>()));
            services.AddTransient<CreateDatabaseBackupUseCase>();
            services.AddTransient<RestoreDatabaseBackupUseCase>();
            services.AddTransient<DatabaseBackupViewModel>();

            services.AddSingleton<IDialogService, DialogService>();

            services.AddScoped<IScoreTemplateRepository, ScoreTemplateRepository>();
            services.AddTransient<CreateScoreTemplateUseCase>();
            services.AddTransient<CreateScoreTemplateViewModel>();
            services.AddTransient<CreateGameViewModel>();

            services.AddScoped<IGameRepository, GameRepository>();
            services.AddTransient<CreateGameUseCase>();
            services.AddTransient<DeleteGameUseCase>();

            services.AddTransient<GetGameCatalogUseCase>();
            services.AddTransient<GameCatalogViewModel>();

            services.AddTransient<GetGameDetailsUseCase>();
            services.AddTransient<SelectMatchPlayersViewModel>();
            services.AddTransient<SelectMatchGameViewModel>();
            services.AddTransient<CreateMatchUseCase>();
            services.AddTransient<GetMatchResultsUseCase>();
            services.AddTransient<GetMatchHistoryUseCase>();
            services.AddTransient<SaveMatchResultsUseCase>();
            services.AddTransient<UpdateMatchResultsUseCase>();
            services.AddTransient<MatchResultsViewModel>();
            services.AddTransient<MatchCompletionViewModel>();
            services.AddTransient<MatchHistoryViewModel>();

            services.AddTransient<UpdateGameUseCase>();
            services.AddTransient<UpdateGameViewModel>();
            services.AddTransient<UpdateScoreTemplateUseCase>();
            services.AddTransient<ToggleGameStatusUseCase>();
            services.AddTransient<DeleteMatchUseCase>();

            services.AddScoped<IGameStatisticsRepository, GameStatisticsRepository>();
            services.AddTransient<GetGameStatisticsUseCase>();

            services.AddTransient<GetGamesStatisticsUseCase>();
            services.AddTransient<GameStatisticsViewModel>();

            services.AddScoped<ICriterionStatisticsRepository, CriterionStatisticsRepository>();
            services.AddTransient<GetGameCriterionStatisticsUseCase>();

            services.AddTransient<GameStatisticsViewModel>();

            services.AddScoped<IMatchRepository, MatchRepository>();
            services.AddScoped<IPlayerStatisticsRepository, PlayerStatisticsRepository>();
            services.AddTransient<DeleteScoreTemplateUseCase>();
            services.AddTransient<PrepareNewMatchUseCase>();

            ServiceProvider = services.BuildServiceProvider();

            using (var scope = ServiceProvider.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<BoardyDbContext>();
                dbContext.Database.Migrate();
            }

            base.OnStartup(e);

            WarmUpDatabaseAsync();
        }
        protected override void OnExit(ExitEventArgs e)
        {
            Log.Information("Boardy application closed");

            Log.CloseAndFlush();

            base.OnExit(e);
        }

        private static void WarmUpDatabaseAsync()
        {
            Task.Run(async () =>
            {
                try
                {
                    using var scope = ServiceProvider.CreateScope();

                    var dbContext = scope.ServiceProvider.GetRequiredService<BoardyDbContext>();

                    await dbContext.Games.FirstOrDefaultAsync();

                }
                catch (Exception)
                {
                    //Ignore
                }
            });
        }
    }
}
