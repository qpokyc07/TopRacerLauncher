using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TopRacerLauncher;

/// <summary>
/// Мастер первого запуска: по шагам простым языком объясняет имя ПК, цвет,
/// шрифт, главный экран и настройки клуба. Всё применяется сразу.
/// </summary>
public partial class SetupWizardWindow : Window
{
    private readonly (string Title, string Hint, FrameworkElement Page)[] _steps;

    private int _step;

    public SetupWizardWindow()
    {
        InitializeComponent();

        _steps = new (string, string, FrameworkElement)[]
        {
            ("Имя ПК", "как вас видят друзья", PagePcName),
            ("Цвет", "оформление лаунчера", PageTheme),
            ("Шрифт", "читаемость текста", PageFont),
            ("Экран", "панель, друзья, снег", PageScreen),
            ("Клуб", "киоск и автодобавление игр", PageClub),
        };

        LoadSettings();
        BuildSteps();
        BuildThemes();
        FontBox.ItemsSource = AppFonts.All;
        FontBox.SelectedItem = AppFonts.All.Contains(App.Settings.AppFont) ? App.Settings.AppFont : AppFonts.All[0];

        UpdateStep();
    }

    /// <summary>Подставляет текущие настройки в мастер.</summary>
    private void LoadSettings()
    {
        var s = App.Settings;

        PcNameBox.Text = string.IsNullOrWhiteSpace(s.UserName)
            ? Environment.MachineName
            : s.UserName;

        SidePanelCheck.IsChecked = s.SidePanelVisible;
        ConfirmLaunchCheck.IsChecked = s.ConfirmGameLaunch;
        SnowCheck.IsChecked = s.SnowEnabled;

        FriendsModeBox.ItemsSource = new[] { "Справа", "Полосой снизу", "Скрыть" };
        FriendsModeBox.SelectedIndex = s.FriendsMode switch { "bottom" => 1, "off" => 2, _ => 0 };

        KioskCheck.IsChecked = s.KioskMode;
        FullScreenCheck.IsChecked = s.FullScreen;
        AchievementsCheck.IsChecked = s.AchievementsEnabled;
        AutoAddCheck.IsChecked = s.AutoAddSteamGames;
        AutoScanCheck.IsChecked = s.AutoScanGames;
    }

    // ---------- Шаги ----------

    private void BuildSteps()
    {
        StepsPanel.Children.Clear();

        for (int i = 0; i < _steps.Length; i++)
        {
            var (title, hint, _) = _steps[i];

            var panel = new StackPanel { Orientation = Orientation.Horizontal };

            var number = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)),
                Child = new TextBlock
                {
                    Text = (i + 1).ToString(),
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (Brush)FindResource("TextBrush"),
                },
            };

            var texts = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextBrush"),
            });
            texts.Children.Add(new TextBlock
            {
                Text = hint,
                FontSize = 10,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
            });

            panel.Children.Add(number);
            panel.Children.Add(texts);

            var border = new Border
            {
                Padding = new Thickness(10, 9, 10, 9),
                Margin = new Thickness(0, 0, 0, 6),
                CornerRadius = new CornerRadius(10),
                Background = Brushes.Transparent,
                Child = panel,
                Tag = i,
            };

            StepsPanel.Children.Add(border);
        }
    }

    private void HighlightStep()
    {
        for (int i = 0; i < StepsPanel.Children.Count; i++)
        {
            if (StepsPanel.Children[i] is not Border border) continue;

            bool current = i == _step;

            if (current)
            {
                // Полупрозрачный акцент: светлый текст остаётся читаемым на любой теме.
                var accent = ((SolidColorBrush)FindResource("AccentBrush")).Color;
                border.Background = new SolidColorBrush(Color.FromArgb(0x66, accent.R, accent.G, accent.B));
            }
            else
            {
                border.Background = Brushes.Transparent;
            }
        }
    }

    private void UpdateStep()
    {
        PagePcName.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageTheme.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageFont.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        PageScreen.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;
        PageClub.Visibility = _step == 4 ? Visibility.Visible : Visibility.Collapsed;

        StepCounter.Text = "шаг " + (_step + 1) + " из " + _steps.Length;
        BackButton.IsEnabled = _step > 0;
        NextButton.Content = _step == _steps.Length - 1 ? "Готово" : "Далее";

        HighlightStep();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        ApplyStep();

        if (_step < _steps.Length - 1)
        {
            _step++;
            UpdateStep();
            return;
        }

        Finish();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 0) return;

        _step--;
        UpdateStep();
    }

    /// <summary>Сохраняет то, что изменено на текущем шаге.</summary>
    private void ApplyStep()
    {
        var s = App.Settings;

        switch (_step)
        {
            case 0:
                var name = PcNameBox.Text.Trim();
                s.UserName = name.Length == 0 ? Environment.MachineName : name;
                break;

            case 2:
                if (FontBox.SelectedItem is string font) s.AppFont = font;
                break;

            case 3:
                s.SidePanelVisible = SidePanelCheck.IsChecked == true;
                s.ConfirmGameLaunch = ConfirmLaunchCheck.IsChecked == true;
                s.SnowEnabled = SnowCheck.IsChecked == true;
                s.FriendsMode = FriendsModeBox.SelectedIndex switch
                {
                    1 => "bottom",
                    2 => "off",
                    _ => "side",
                };
                break;

            case 4:
                s.KioskMode = KioskCheck.IsChecked == true;
                s.FullScreen = FullScreenCheck.IsChecked == true;
                s.AchievementsEnabled = AchievementsCheck.IsChecked == true;
                s.AutoAddSteamGames = AutoAddCheck.IsChecked == true;
                s.AutoScanGames = AutoScanCheck.IsChecked == true;
                break;
        }

        App.SaveState();
    }

    private void Finish()
    {
        var s = App.Settings;
        s.SetupDone = true;
        App.SaveState();

        try
        {
            AppFonts.Apply(s.AppFont);
            Themes.Apply(s.AccentTheme);

            if (Owner is MainWindow main) main.ApplySetupChanges();
        }
        catch { /* настройки применятся при следующем запуске */ }

        DialogResult = true;
    }

    private void Later_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.SetupDone = true;
        App.SaveState();
        DialogResult = false;
    }

    // ---------- Цвет ----------

    private void BuildThemes()
    {
        ThemePanel.Children.Clear();

        foreach (var theme in Themes.All)
        {
            var stack = new StackPanel { Width = 46 };

            var chip = new Border
            {
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Background = ParseBrush(theme.Accent),
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.Transparent,
                ToolTip = theme.Name,
                Tag = theme.Key,
                Cursor = System.Windows.Input.Cursors.Hand,
            };

            chip.MouseLeftButtonUp += ThemeChip_Click;
            stack.Children.Add(chip);

            stack.Children.Add(new TextBlock
            {
                Text = theme.Name,
                FontSize = 9.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });

            var holder = new Border
            {
                Padding = new Thickness(3),
                Margin = new Thickness(3, 0, 3, 0),
                CornerRadius = new CornerRadius(12),
                Background = Brushes.Transparent,
                Child = stack,
                Tag = theme.Key,
            };

            ThemePanel.Children.Add(holder);
        }

        MarkSelectedTheme(App.Settings.AccentTheme);
    }

    private static Brush ParseBrush(string hex)
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(hex)!;
            return new SolidColorBrush(color);
        }
        catch
        {
            return Brushes.Gray;
        }
    }

    private void ThemeChip_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not Border chip || chip.Tag is not string key) return;

        App.Settings.AccentTheme = key;
        App.SaveState();

        try { Themes.Apply(key); } catch { }

        MarkSelectedTheme(key);
        ThemeLabel.Text = "Выбрано: " + Themes.Find(key).Name;
    }

    private void MarkSelectedTheme(string key)
    {
        foreach (var child in ThemePanel.Children)
        {
            if (child is not Border holder) continue;

            holder.BorderThickness = new Thickness(2);
            holder.BorderBrush = holder.Tag is string tag && tag == key
                ? (Brush)FindResource("AccentBrush")
                : Brushes.Transparent;
        }

        try { ThemeLabel.Text = "Выбрано: " + Themes.Find(key).Name; } catch { }
    }

    private void ThemesLeft_Click(object sender, RoutedEventArgs e)
        => ThemeScroll?.ScrollToHorizontalOffset(Math.Max(0, ThemeScroll.HorizontalOffset - 240));

    private void ThemesRight_Click(object sender, RoutedEventArgs e)
        => ThemeScroll?.ScrollToHorizontalOffset(ThemeScroll.HorizontalOffset + 240);

    // ---------- Шрифт ----------

    private void Font_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (FontBox.SelectedItem is not string font) return;

        FontSample.FontFamily = new FontFamily(font);
    }

    // ---------- Экран ----------

    private void ConfirmLaunch_Changed(object sender, RoutedEventArgs e)
    {
        App.Settings.ConfirmGameLaunch = ConfirmLaunchCheck.IsChecked == true;
        App.SaveState();
    }

    private void SidePanel_Changed(object sender, RoutedEventArgs e)
    {
        App.Settings.SidePanelVisible = SidePanelCheck.IsChecked == true;
        App.SaveState();

        if (Owner is MainWindow main) main.ApplyHomeLayout();
    }

    private void FriendsMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (FriendsModeBox.SelectedIndex < 0) return;

        App.Settings.FriendsMode = FriendsModeBox.SelectedIndex switch
        {
            1 => "bottom",
            2 => "off",
            _ => "side",
        };

        App.SaveState();

        if (Owner is MainWindow main) main.ApplyHomeLayout();
    }

    private void Snow_Changed(object sender, RoutedEventArgs e)
    {
        App.Settings.SnowEnabled = SnowCheck.IsChecked == true;
        App.SaveState();

        if (Owner is MainWindow main) main.RebuildSnow();
    }
}
