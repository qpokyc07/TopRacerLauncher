using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TopRacerLauncher;

/// <summary>Режимы окна входа.</summary>
public enum GateMode
{
    /// <summary>Обычный вход при старте.</summary>
    Login,

    /// <summary>Экран ограничения: время истекло, нужен пароль.</summary>
    Restricted,

    /// <summary>Запрос пароля перед админ-меню (Ctrl+1).</summary>
    AdminPrompt,
}

public partial class LoginWindow : Window
{
    /// <summary>Текст окна входа подстраивается под светлый или тёмный фон темы.</summary>
    private void ApplyReadableTextColors()
    {
        try
        {
            var background = (TryFindResource("BgWindowBrush") as System.Windows.Media.SolidColorBrush)?.Color;
            if (background is null) return;

            var c = background.Value;
            bool lightBg = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 150;

            var primary = lightBg
                ? System.Windows.Media.Color.FromRgb(0x1A, 0x1D, 0x24)
                : System.Windows.Media.Color.FromRgb(0xED, 0xF2, 0xFB);

            var secondary = lightBg
                ? System.Windows.Media.Color.FromRgb(0x55, 0x5F, 0x6E)
                : System.Windows.Media.Color.FromRgb(0x9F, 0xB0, 0xC4);

            TitleText.Foreground = new System.Windows.Media.SolidColorBrush(primary);
            SubtitleText.Foreground = new System.Windows.Media.SolidColorBrush(secondary);
            VersionLabel.Foreground = new System.Windows.Media.SolidColorBrush(secondary);
        }
        catch { }
    }

    private readonly GateMode _mode;
    private int _failedAttempts;
    private readonly DispatcherTimer _lockTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _lockSecondsLeft;

    public LoginWindow(GateMode mode)
    {
        InitializeComponent();

        try { VersionLabel.Text = "TR Launcher — версия " + UpdateService.CurrentVersion; } catch { }

        ApplyReadableTextColors();
        _mode = mode;
        ApplyMode();
        Loaded += (_, _) => PasswordInput.Focus();

        // Закрыть лаунчер без пароля нельзя: перехватываем Alt+F4 и крестик.
        Closing += (_, e) =>
        {
            if (_mode != GateMode.AdminPrompt && DialogResult != true)
                e.Cancel = true;
        };
    }

    private void ApplyMode()
    {
        switch (_mode)
        {
            case GateMode.Restricted:
                TitleText.Text = "Доступ ограничен";
                SubtitleText.Text = "Время игры истекло. Игра закрыта.\nВведите пароль администратора, чтобы начать новый сеанс.";
                SubmitButton.Content = "Разблокировать";
                CancelButton.Visibility = Visibility.Collapsed;
                CloseButton.Visibility = Visibility.Collapsed;
                IconBadge.Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x2A, 0x2A));
                IconText.Text = "\u26D4"; // ⛔
                break;

            case GateMode.AdminPrompt:
                TitleText.Text = "Админ-меню";
                SubtitleText.Text = "Требуется пароль администратора.\nCtrl+1 — установка времени и список игр.";
                SubmitButton.Content = "Продолжить";
                CancelButton.Content = "Отмена";
                IconBadge.Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x3F, 0x5F));
                IconText.Text = "\u2699"; // ⚙
                break;

            default:
                // Обычный вход: крестик доступен, чтобы можно было закрыть приложение без пароля.
                TitleText.Text = "Вход в TR Launcher";
                SubtitleText.Text = "Введите пароль администратора";
                CancelButton.Visibility = Visibility.Collapsed;
                CloseButton.Visibility = Visibility.Visible;
                SubmitButton.Content = "Войти";
                break;
        }
    }

    private void Password_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Submit_Click(sender, e);
        }
    }

    private void Submit_Click(object sender, RoutedEventArgs e)
    {
        HideError();

        if (_lockSecondsLeft > 0) return;

        var password = PasswordInput.Secret;
        if (ConfigStore.VerifyPassword(App.Settings, password))
        {
            _failedAttempts = 0;
            HistoryLog.Add(_mode == GateMode.AdminPrompt ? "admin_ok" : "unlock_ok");
            DialogResult = true;
            return;
        }

        _failedAttempts++;
        PasswordInput.Clear();

        // Слышно даже из другой комнаты: кто-то пытается подобрать пароль.
        SoundAlert.Denied();
        HistoryLog.Add(
            _mode == GateMode.AdminPrompt ? "admin_fail" : "unlock_fail",
            detail: "попытка " + _failedAttempts);

        if (_failedAttempts >= 3)
        {
            StartLockout(10);
            ShowError("Слишком много попыток. Подождите 10 секунд.");
        }
        else
        {
            ShowError("Неверный пароль.");
            PasswordInput.Focus();
        }
    }

    private void StartLockout(int seconds)
    {
        _lockSecondsLeft = seconds;
        PasswordInput.IsEnabled = false;
        SubmitButton.IsEnabled = false;
        _lockTimer.Stop();
        _lockTimer.Tick -= OnLockTick;
        _lockTimer.Tick += OnLockTick;
        _lockTimer.Start();
    }

    private void OnLockTick(object? sender, EventArgs e)
    {
        _lockSecondsLeft--;
        if (_lockSecondsLeft <= 0)
        {
            _lockTimer.Stop();
            _lockTimer.Tick -= OnLockTick;
            PasswordInput.IsEnabled = true;
            SubmitButton.IsEnabled = true;
            HideError();
            PasswordInput.Focus();
        }
        else
        {
            ErrorText.Text = $"Слишком много попыток. Подождите {_lockSecondsLeft} сек.";
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void HideError() => ErrorText.Visibility = Visibility.Collapsed;
}
