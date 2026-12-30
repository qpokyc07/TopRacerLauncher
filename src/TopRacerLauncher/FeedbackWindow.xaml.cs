using System.IO;
using System.Windows;

namespace TopRacerLauncher;

/// <summary>Окно «Нашли ошибку — пишите»: текст, скриншоты, журнал → Telegram.</summary>
public partial class FeedbackWindow : Window
{
    private readonly List<string> _files = new();

    public FeedbackWindow()
    {
        InitializeComponent();

        var clubItems = new List<string> { "Радуга", "Проспект", "ЛетоСити" };

        if (!string.IsNullOrWhiteSpace(App.Settings.ClubLocation) && !clubItems.Contains(App.Settings.ClubLocation))
            clubItems.Add(App.Settings.ClubLocation);

        ClubBox.ItemsSource = clubItems;
        ClubBox.SelectedItem = !string.IsNullOrWhiteSpace(App.Settings.ClubLocation) && clubItems.Contains(App.Settings.ClubLocation)
            ? App.Settings.ClubLocation
            : clubItems[0];

        if (!FeedbackService.IsConfigured)
        {
            StatusText.Text = "Отправка ещё не настроена администратором (админка → «Связь» → «Отчёт об ошибках»).";
        }
    }

    private void PickFiles_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Скриншоты ошибки",
            Multiselect = true,
            Filter = "Картинки (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|Все файлы (*.*)|*.*",
        };

        if (dlg.ShowDialog(this) != true) return;

        foreach (var file in dlg.FileNames)
        {
            if (_files.Count >= 5) break;
            if (!_files.Contains(file)) _files.Add(file);
        }

        RefreshFiles();
    }

    private void ClearFiles_Click(object sender, RoutedEventArgs e)
    {
        _files.Clear();
        RefreshFiles();
    }

    private void RefreshFiles()
    {
        FilesText.Text = _files.Count == 0
            ? "Скриншоты не прикреплены (нажмите Win+Shift+S, чтобы снять экран, и выберите файл)"
            : "Прикреплено: " + string.Join(", ", _files.Select(Path.GetFileName));
    }

    private async void Send_Click(object sender, RoutedEventArgs e)
    {
        var text = MessageBox.Text.Trim();

        if (text.Length == 0)
        {
            StatusText.Text = "Напишите, что случилось.";
            return;
        }

        SendButton.IsEnabled = false;
        StatusText.Text = "Отправляю…";

        var club = (ClubBox.SelectedItem as string ?? ClubBox.Text ?? "").Trim();
        var (ok, error) = await FeedbackService.SendAsync(text, _files, LogsCheck.IsChecked == true, club);

        if (ok)
        {
            StatusText.Text = "Отправлено — спасибо!";
            DialogResult = true;
            Close();
            return;
        }

        SendButton.IsEnabled = true;
        StatusText.Text = error;

        // Сохраняем заявку: отправится при следующем запуске, если появится сеть.
        if (FeedbackService.IsConfigured)
            FeedbackService.SavePending(text, _files, LogsCheck.IsChecked == true, club);
    }
}
