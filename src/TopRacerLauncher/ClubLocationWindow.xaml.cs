using System.Windows;
using System.Windows.Controls;

namespace TopRacerLauncher;

/// <summary>Первый запуск после обновления: выбор клуба, откуда приходят заявки.</summary>
public partial class ClubLocationWindow : Window
{
    public string SelectedClub { get; private set; } = "";

    public ClubLocationWindow()
    {
        InitializeComponent();
    }

    private void Pick_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string club } && club.Length > 0)
            Accept(club);
    }

    private void Other_Click(object sender, RoutedEventArgs e)
    {
        var custom = OtherBox.Text.Trim();
        if (custom.Length > 0) Accept(custom);
    }

    private void Accept(string club)
    {
        SelectedClub = club;
        DialogResult = true;
        Close();
    }
}
