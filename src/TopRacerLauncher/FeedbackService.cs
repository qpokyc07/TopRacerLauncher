using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace TopRacerLauncher;

/// <summary>Отправка сообщений об ошибках в Telegram-бот (текст + скриншоты + журнал).</summary>
public static class FeedbackService
{
    /// <summary>Chat_id по умолчанию — владельцу лаунчера.</summary>
    public const string DefaultChatId = "438672545";

    /// <summary>Токен Telegram-бота по умолчанию: работает из коробки на любом ПК,
    /// пока администратор не впишет свой в настройках.</summary>
    public const string DefaultToken = "9078403699:AAEBdA6gsBRhqokMqscO3W1lLcnlSGCCqRI";

    public static string ResolveToken =>
        string.IsNullOrWhiteSpace(App.Settings.FeedbackTelegramToken)
            ? DefaultToken
            : App.Settings.FeedbackTelegramToken.Trim();

    public static string ResolveChatId =>
        string.IsNullOrWhiteSpace(App.Settings.FeedbackChatId)
            ? DefaultChatId
            : App.Settings.FeedbackChatId.Trim();

    public static bool IsConfigured => !string.IsNullOrWhiteSpace(ResolveToken);

    public static async Task<(bool Ok, string Error)> SendAsync(
        string text, IReadOnlyList<string> files, bool attachLogs, string? club = null, CancellationToken ct = default)
    {
        if (!IsConfigured)
            return (false, "Отправка не настроена: админка → «Связь» → «Отчёт об ошибках» (токен бота и chat_id).");

        if (string.IsNullOrWhiteSpace(text))
            return (false, "Опишите, что случилось.");

        var token = ResolveToken;
        var chat = ResolveChatId;

        var body = new StringBuilder(text.Trim());
        body.AppendLine();
        body.AppendLine("—");
        var clubName = string.IsNullOrWhiteSpace(club) ? App.Settings.ClubLocation : club;
        body.AppendLine("Клуб: " + (string.IsNullOrWhiteSpace(clubName) ? "не выбран" : clubName));
        body.AppendLine("ПК: " + LanPresence.SelfName);
        body.AppendLine("Версия: " + UpdateService.CurrentVersion);
        body.AppendLine("Время: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"));

        if (attachLogs)
        {
            try
            {
                var logPath = Path.Combine(ConfigStore.ConfigDirectory, "crash.log");
                if (File.Exists(logPath))
                {
                    var logText = File.ReadAllText(logPath);
                    if (logText.Length > 2500) logText = logText[^2500..];
                    body.AppendLine().AppendLine("Журнал ошибок (последние строки):").AppendLine(logText);
                }
            }
            catch { }
        }

        var message = body.ToString();
        if (message.Length > 3900) message = message[..3900] + "\n…";

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };

            using (var form = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("chat_id", chat),
                new KeyValuePair<string, string>("text", message),
                new KeyValuePair<string, string>("disable_web_page_preview", "true"),
            }))
            {
                using var response = await http.PostAsync(
                    "https://api.telegram.org/bot" + token + "/sendMessage", form, ct);

                if (!response.IsSuccessStatusCode)
                    return (false, "Telegram не принял сообщение (" + (int)response.StatusCode +
                                   "). Проверьте токен бота и chat_id.");
            }

            foreach (var file in files)
            {
                if (!File.Exists(file)) continue;

                var info = new FileInfo(file);
                if (info.Length > 45 * 1024 * 1024) continue;

                using var form = new MultipartFormDataContent();
                form.Add(new StringContent(chat), "chat_id");
                form.Add(new StringContent(Path.GetFileNameWithoutExtension(file)), "caption");

                using var stream = File.OpenRead(file);
                var content = new StreamContent(stream);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
                form.Add(content, "document", Path.GetFileName(file));

                using var response = await http.PostAsync(
                    "https://api.telegram.org/bot" + token + "/sendDocument", form, ct);

                if (!response.IsSuccessStatusCode)
                    return (false, "Скриншот не отправился (" + (int)response.StatusCode + "): " + Path.GetFileName(file));
            }

            return (true, "");
        }
        catch (Exception ex)
        {
            return (false, "Нет связи с Telegram: " + ex.Message);
        }
    }

    private static string PendingPath => Path.Combine(ConfigStore.ConfigDirectory, "feedback-pending.json");

    /// <summary>Сохраняет неотправленную заявку (повторим при следующем запуске).</summary>
    public static void SavePending(string text, IReadOnlyList<string> files, bool logs, string? club = null)
    {
        try
        {
            var list = LoadPending();
            list.Add(new PendingFeedback { Text = text, Files = files.ToList(), Logs = logs, Club = club ?? "" });

            Directory.CreateDirectory(ConfigStore.ConfigDirectory);
            File.WriteAllText(PendingPath, JsonSerializer.Serialize(list));
        }
        catch { }
    }

    private static List<PendingFeedback> LoadPending()
    {
        try
        {
            if (!File.Exists(PendingPath)) return new();

            var list = JsonSerializer.Deserialize<List<PendingFeedback>>(File.ReadAllText(PendingPath));
            return list ?? new();
        }
        catch { return new(); }
    }

    /// <summary>Повторяет отправку сохранённых заявок.</summary>
    public static async Task RetryPendingAsync()
    {
        if (!IsConfigured) return;

        var list = LoadPending();
        if (list.Count == 0) return;

        var left = new List<PendingFeedback>();

        foreach (var item in list)
        {
            var (ok, _) = await SendAsync(item.Text, item.Files, item.Logs, item.Club);
            if (!ok) left.Add(item);
        }

        try
        {
            if (left.Count == 0)
            {
                File.Delete(PendingPath);
            }
            else
            {
                File.WriteAllText(PendingPath, JsonSerializer.Serialize(left));
            }
        }
        catch { }
    }

    public sealed class PendingFeedback
    {
        public string Text { get; set; } = "";
        public List<string> Files { get; set; } = new();
        public bool Logs { get; set; } = true;
        public string Club { get; set; } = "";
    }
}
