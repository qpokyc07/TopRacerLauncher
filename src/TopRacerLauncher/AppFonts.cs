using System.Windows.Media;

namespace TopRacerLauncher;

/// <summary>Шрифты интерфейса с поддержкой кириллицы.</summary>
public static class AppFonts
{
    public static readonly string[] All =
    {
        "Segoe UI",
        "Tahoma",
        "Verdana",
        "Arial",
        "Calibri",
        "Trebuchet MS",
        "Georgia",
        "Times New Roman",
        "Palatino Linotype",
        "Microsoft Sans Serif",
    };

    /// <summary>Применяет шрифт ко всему приложению.</summary>
    public static void Apply(string? name)
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;

        var font = string.IsNullOrWhiteSpace(name) ? "Segoe UI" : name;

        try { app.Resources["AppFont"] = new FontFamily(font); } catch { }

        foreach (System.Windows.Window window in app.Windows)
        {
            try { window.FontFamily = new FontFamily(font); } catch { }
        }
    }
}