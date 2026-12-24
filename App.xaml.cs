using System.IO;
using System.Windows;
using System.Windows.Media;
using AlTajerPro.Services;

namespace AlTajerPro;

public partial class App : Application
{
    private StoreRepository? _repository;
    private LicensingService? _licensing;
    private SettingsService? _settingsService;
    private ProgramSettings? _settings;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var splash = new SplashWindow();
        var splashTask = splash.ShowForFiveSecondsAsync();
        try
        {
            _settingsService = new SettingsService();
            _settings = _settingsService.LoadSettings();
            _repository = new StoreRepository();
            await _repository.InitializeAsync(); // Applies schema migrations and seeds the first 50 items.
            _licensing = new LicensingService();
            ApplyStartupTypography(_settings);

            await splashTask;
            var license = _licensing.GetStatus();
            if (license.State is LicenseState.Expired or LicenseState.Invalid)
            {
                var activation = new ActivationWindow(_licensing) { WindowStartupLocation = WindowStartupLocation.CenterScreen };
                if (activation.ShowDialog() != true)
                {
                    Shutdown();
                    return;
                }
            }

            var window = new MainWindow(_licensing, _repository, _settingsService, _settings);
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            try { await splashTask; } catch { }
            MessageBox.Show($"تعذر بدء النظام: {ex.Message}", "التاجر برو", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_repository is not null)
        {
            try
            {
                var backup = new BackupService(_repository);
                backup.CreateBackupAsync(_settings?.BackupFolder).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"تعذر إنشاء النسخة الاحتياطية عند الإغلاق: {ex.Message}", "التاجر برو", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        base.OnExit(e);
    }

    private static void ApplyStartupTypography(ProgramSettings settings)
    {
        var fontName = settings.ArabicFont switch
        {
            ArabicFontOption.Tajawal => "Tajawal",
            ArabicFontOption.Almarai => "Almarai",
            ArabicFontOption.IBM_Plex_Sans_Arabic => "IBM Plex Sans Arabic",
            ArabicFontOption.Changa => "Changa",
            ArabicFontOption.Amiri => "Amiri",
            _ => "Cairo"
        };
        Current.Resources["AppFontFamily"] = new FontFamily(fontName + ", Segoe UI, Tahoma");
        Current.Resources["AppFontSize"] = Math.Clamp(settings.GlobalFontSize, 12, 20);
        Current.Resources["AppFontWeight"] = settings.GlobalFontWeight switch
        {
            SettingsFontWeight.Light => FontWeights.Light,
            SettingsFontWeight.Bold => FontWeights.Bold,
            _ => FontWeights.Medium
        };
    }
}
