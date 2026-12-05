using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;

namespace TopRacerLauncher;

/// <summary>Рекламный пост, который клуб публикует на все свои лаунчеры.</summary>
public sealed class AdPost
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime PublishedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Обмен рекламными постами между лаунчерами клуба через общую папку
/// (сетевая папка, Яндекс.Диск, OneDrive — любая синхронизируемая папка).
/// Админ публикует пост на одном ПК, остальные забирают его сами.
/// </summary>
public static class AdSync
{
    private const string FileName = "tr-ad.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static DispatcherTimer? _timer;

    /// <summary>Опубликован новый пост (для обновления экрана приветствия).</summary>
    public static event Action? Updated;

    /// <summary>Публикует пост в общую папку.</summary>
    public static bool Publish(string? folder, string title, string text, out string error)
    {
        error = "";

        if (string.IsNullOrWhiteSpace(folder))
        {
            error = "Укажите общую папку клубов (например \\\\PC-ADMIN\\TopRacerAds).";
            return false;
        }

        try
        {
            Directory.CreateDirectory(folder);

            var post = new AdPost
            {
                Title = title.Trim(),
                Text = text.Trim(),
            };

            var target = Path.Combine(folder, FileName);
            var tmp = target + ".tmp";

            File.WriteAllText(tmp, JsonSerializer.Serialize(post, Json), new UTF8Encoding(true));
            File.Move(tmp, target, overwrite: true);

            App.Settings.LastAdId = post.Id;
            App.SaveState();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Забирает пост из общей папки, если он новее того, что уже показан.</summary>
    public static bool TryPull(out bool changed)
    {
        changed = false;

        if (!App.Settings.AdSyncEnabled) return false;

        var folder = App.Settings.AdSyncFolder;
        if (string.IsNullOrWhiteSpace(folder)) return false;

        try
        {
            var path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return false;

            var json = File.ReadAllText(path, Encoding.UTF8);
            var post = JsonSerializer.Deserialize<AdPost>(json, Json);
            if (post == null) return false;

            if (string.Equals(post.Id, App.Settings.LastAdId, StringComparison.Ordinal)) return false;

            App.Settings.WelcomeAdTitle = post.Title;
            App.Settings.WelcomeAdText = post.Text;
            App.Settings.WelcomeAdEnabled = true;
            App.Settings.LastAdId = post.Id;
            App.SaveState();

            changed = true;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Фоновое обновление: проверяем общую папку раз в 30 секунд.</summary>
    public static void Start()
    {
        if (_timer != null) return;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += (_, _) =>
        {
            if (TryPull(out bool changed) && changed)
            {
                try { Updated?.Invoke(); } catch { }
            }
        };
        _timer.Start();

        // Сразу при запуске подтягиваем свежий пост.
        if (TryPull(out bool first) && first)
        {
            try { Updated?.Invoke(); } catch { }
        }
    }
}
