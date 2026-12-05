using System.IO;
using System.Net.Http;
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

    /// <summary>Картинка поста в base64 (необязательно).</summary>
    public string? ImageBase64 { get; set; }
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

    private static void Log(string message)
    {
        try
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(Path.GetTempPath(), "ad-sync.log"),
                DateTime.Now.ToString("HH:mm:ss") + " " + message + Environment.NewLine);
        }
        catch { }
    }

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
                ImageBase64 = PackImage(),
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
            UnpackImage(post);
            App.SaveState();

            changed = true;
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---------- GitHub: публикация и чтение постов ----------

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    /// <summary>Картинка поста из настроек (не больше 400 КБ), в base64.</summary>
    private static string? PackImage()
    {
        try
        {
            var path = App.Settings.WelcomeAdImagePath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;

            var bytes = File.ReadAllBytes(path);
            if (bytes.Length > 400 * 1024) return null;

            return Convert.ToBase64String(bytes);
        }
        catch { return null; }
    }

    /// <summary>Сохраняет картинку из поста в медиа и запоминает путь.</summary>
    private static void UnpackImage(AdPost post)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(post.ImageBase64)) return;

            var bytes = Convert.FromBase64String(post.ImageBase64);
            if (bytes.Length == 0) return;

            var dir = ImageSearchService.MediaDirectory;
            Directory.CreateDirectory(dir);

            var ext = bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 ? ".png" : ".jpg";
            var path = Path.Combine(dir, "ad-" + post.Id[..Math.Min(8, post.Id.Length)] + ext);
            File.WriteAllBytes(path, bytes);
            App.Settings.WelcomeAdImagePath = path;
        }
        catch { }
    }

    /// <summary>Адрес чтения поста из GitHub (raw).</summary>
    public static string GitHubRawUrl =>
        "https://raw.githubusercontent.com/" + Repo + "/" + Branch + "/" + FileName;

    private static string Repo => Normalize(App.Settings.AdGitHubRepo, "qpokyc07/TopRacerLauncher");
    private static string Branch => Normalize(App.Settings.AdGitHubBranch, "main");

    private static string Normalize(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    /// <summary>Публикует пост в репозиторий GitHub (нужен токен с правом contents: write).</summary>
    public static async Task<(bool Ok, string Error)> PublishToGitHubAsync(string title, string text)
    {
        string error = "";

        var token = (App.Settings.AdGitHubToken ?? "").Trim();
        if (token.Length == 0)
        {
            return (false, "Вставьте токен GitHub (он хранится только на этом ПК).");
        }

        try
        {
            var post = new AdPost { Title = title.Trim(), Text = text.Trim(), ImageBase64 = PackImage() };
            var content = Convert.ToBase64String(Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(post, Json)));

            var api = "https://api.github.com/repos/" + Repo + "/contents/" + FileName;

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TR-Launcher");
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            // Узнаём sha текущего файла, если он уже есть.
            string? sha = null;
            try
            {
                using var get = await client.GetAsync(api + "?ref=" + Branch);
                if (get.IsSuccessStatusCode)
                {
                    var json = await get.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("sha", out var shaProp)) sha = shaProp.GetString();
                }
            }
            catch { }

            var body = new Dictionary<string, object>
            {
                ["message"] = "Рекламный пост из лаунчера: " + (post.Title.Length > 0 ? post.Title : "без заголовка"),
                ["content"] = content,
                ["branch"] = Branch,
            };

            if (!string.IsNullOrEmpty(sha)) body["sha"] = sha;

            using var request = new HttpRequestMessage(HttpMethod.Put, api)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            };

            using var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                return (false, "GitHub ответил " + (int)response.StatusCode +
                        ". Проверьте токен и права contents: write.");
            }

            App.Settings.LastAdId = post.Id;
            App.SaveState();
            return (true, "");
        }
        catch (Exception ex)
        {
            Log("GitHub publish: " + ex.Message);
            return (false, ex.Message);
        }
    }

    /// <summary>Забирает пост из GitHub, если он новее текущего.</summary>
    public static async Task<bool> TryPullFromGitHubAsync()
    {
        if (!App.Settings.AdSyncEnabled) return false;

        try
        {
            var url = GitHubRawUrl + "?t=" + DateTime.UtcNow.Ticks;

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TR-Launcher");

            var json = await client.GetStringAsync(url);
            var post = JsonSerializer.Deserialize<AdPost>(json, Json);

            if (post == null) return false;
            if (string.Equals(post.Id, App.Settings.LastAdId, StringComparison.Ordinal)) return false;

            Log("GitHub: применён пост " + post.Id);

            App.Settings.WelcomeAdTitle = post.Title;
            App.Settings.WelcomeAdText = post.Text;
            App.Settings.WelcomeAdEnabled = true;
            App.Settings.LastAdId = post.Id;
            UnpackImage(post);
            App.SaveState();
            return true;
        }
        catch { return false; }
    }
    // ---------- Папка Яндекс.Диска (без токена) ----------

    /// <summary>
    /// Ищет корень Яндекс.Диска на этом ПК: обычные папки, «Яндекс.Диск»,
    /// Yandex.Disk и значения из реестра. Пусто — значит клиент не установлен.
    /// </summary>
    public static string? DetectYandexDiskRoot()
    {
        var candidates = new List<string>
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "YandexDisk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Яндекс.Диск"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Yandex.Disk"),
            @"C:\YandexDisk",
        };

        // Клиент Диска пишет путь в реестр — читаем, если ветка есть.
        try
        {
            foreach (var key in new[]
            {
                @"Software\Yandex\YandexDisk",
                @"Software\Yandex\YandexDisk\Settings",
            })
            {
                using var reg = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key);
                if (reg == null) continue;

                foreach (var name in new[] { "Path", "Root", "DiskPath", "SyncFolder" })
                {
                    if (reg.GetValue(name) is string value && value.Length > 0) candidates.Add(value);
                }
            }
        }
        catch { }

        foreach (var candidate in candidates)
        {
            try { if (Directory.Exists(candidate)) return candidate; } catch { }
        }

        return null;
    }

    /// <summary>Папка постов внутри Диска (создаётся при необходимости).</summary>
    public static string YandexFolderPath(string root) => Path.Combine(root, "TopRacerAds");
    // ---------- Яндекс.Диск: публикация и чтение постов ----------

    private const string YandexApi = "https://cloud-api.yandex.net/v1/disk";
    private const string YandexFolder = "disk:/TopRacerAds";
    private const string YandexFilePath = "disk:/TopRacerAds/ads.json";

    /// <summary>
    /// Публикует пост на Яндекс.Диск: создаёт папку, загружает ads.json,
    /// открывает публичный доступ и возвращает ссылку для остальных клубов.
    /// </summary>
    public static async Task<(bool Ok, string Error, string PublicUrl)> PublishToYandexAsync(string title, string text)
    {
        var token = (App.Settings.AdYandexToken ?? "").Trim();
        if (token.Length == 0)
            return (false, "Вставьте OAuth-токен Яндекс.Диска (он хранится только на этом ПК).", "");

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("OAuth", token);

            // 1) Папка для постов.
            using (var mkdir = new HttpRequestMessage(HttpMethod.Put,
                       YandexApi + "/resources?path=" + Uri.EscapeDataString(YandexFolder)))
                await client.SendAsync(mkdir);   // 409 «уже есть» — нормально

            // 2) Куда заливать файл.
            var metaJson = await client.GetStringAsync(
                YandexApi + "/resources/upload?overwrite=true&path=" + Uri.EscapeDataString(YandexFilePath));

            string? href;
            using (var meta = JsonDocument.Parse(metaJson))
                href = meta.RootElement.TryGetProperty("href", out var h) ? h.GetString() : null;

            if (string.IsNullOrWhiteSpace(href))
                return (false, "Яндекс не выдал ссылку для загрузки.", "");

            // 3) Сам пост.
            var post = new AdPost { Title = title.Trim(), Text = text.Trim(), ImageBase64 = PackImage() };
            var payload = JsonSerializer.Serialize(post, Json);

            using (var upload = new HttpRequestMessage(HttpMethod.Put, href)
                   {
                       Content = new StringContent(payload, Encoding.UTF8, "application/json"),
                   })
            {
                var uploadResponse = await client.SendAsync(upload);
                if (!uploadResponse.IsSuccessStatusCode)
                    return (false, "Не удалось загрузить файл на Диск: " + (int)uploadResponse.StatusCode, "");
            }

            // 4) Публичный доступ и ссылка.
            using (var publish = new HttpRequestMessage(HttpMethod.Put,
                       YandexApi + "/resources/publish?path=" + Uri.EscapeDataString(YandexFilePath)))
                await client.SendAsync(publish);

            var linkJson = await client.GetStringAsync(
                YandexApi + "/resources?fields=public_url&path=" + Uri.EscapeDataString(YandexFilePath));

            string? publicUrl;
            using (var link = JsonDocument.Parse(linkJson))
                publicUrl = link.RootElement.TryGetProperty("public_url", out var u) ? u.GetString() : null;

            if (string.IsNullOrWhiteSpace(publicUrl))
                return (false, "Файл загружен, но публичная ссылка не получена.", "");

            App.Settings.AdYandexPublicUrl = publicUrl;
            App.Settings.LastAdId = post.Id;
            App.SaveState();

            return (true, "", publicUrl);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, "");
        }
    }

    /// <summary>Забирает пост по публичной ссылке Яндекс.Диска.</summary>
    public static async Task<bool> TryPullFromYandexAsync()
    {
        if (!App.Settings.AdSyncEnabled) return false;

        var publicUrl = (App.Settings.AdYandexPublicUrl ?? "").Trim();
        if (publicUrl.Length == 0) return false;

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TR-Launcher");

            // Публичная ссылка отдаёт метаданные со ссылкой на скачивание.
            var metaJson = await client.GetStringAsync(
                YandexApi + "/public/resources/download?public_key=" + Uri.EscapeDataString(publicUrl));

            string? href;
            using (var meta = JsonDocument.Parse(metaJson))
                href = meta.RootElement.TryGetProperty("href", out var h) ? h.GetString() : null;

            if (string.IsNullOrWhiteSpace(href)) return false;

            var json = await client.GetStringAsync(href + "&t=" + DateTime.UtcNow.Ticks);
            var post = JsonSerializer.Deserialize<AdPost>(json, Json);
            if (post == null) return false;
            if (string.Equals(post.Id, App.Settings.LastAdId, StringComparison.Ordinal)) return false;

            Log("GitHub: применён пост " + post.Id);

            App.Settings.WelcomeAdTitle = post.Title;
            App.Settings.WelcomeAdText = post.Text;
            App.Settings.WelcomeAdEnabled = true;
            App.Settings.LastAdId = post.Id;
            UnpackImage(post);
            App.SaveState();
            return true;
        }
        catch { return false; }
    }
    /// <summary>Фоновое обновление: проверяем общую папку раз в 30 секунд.</summary>
    public static void Start()
    {
        if (_timer != null) return;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        int ticks = 0;

        _timer.Tick += (_, _) =>
        {
            if (TryPull(out bool changed) && changed)
            {
                try { Updated?.Invoke(); } catch { }
            }

            // GitHub проверяем раз в 5 минут: 10 тиков по 30 секунд.
            if (++ticks % 10 != 0) return;

            _ = Task.Run(async () =>
            {
                bool changedNow = await TryPullFromGitHubAsync();
                if (!changedNow) changedNow = await TryPullFromYandexAsync();
                if (!changedNow) return;

                try { App.Current?.Dispatcher.Invoke(() => Updated?.Invoke()); } catch { }
            });
        };
        _timer.Start();

        // Сразу при запуске подтягиваем свежий пост: сначала папка, потом GitHub.
        if (TryPull(out bool first) && first)
        {
            try { Updated?.Invoke(); } catch { }
        }

        _ = Task.Run(async () =>
        {
            bool changedNow = await TryPullFromGitHubAsync();
            if (!changedNow) changedNow = await TryPullFromYandexAsync();
            if (!changedNow) return;

            try { App.Current?.Dispatcher.Invoke(() => Updated?.Invoke()); } catch { }
        });
    }
}
