using System.Windows;
using System.Windows.Threading;

namespace TopRacerLauncher;

/// <summary>
/// Полупрозрачное окно со списком друзей в сети: открывается кнопкой «Друзья»
/// в нижней панели. Список обновляется сам, пока окно открыто.
/// </summary>
public partial class FriendsWindow : Window
{
    private readonly Func<List<FriendVm>> _provider;
    private readonly Action<FriendVm> _onChat;
    private readonly Action<FriendVm> _onCall;
    private readonly DispatcherTimer _timer;

    public FriendsWindow(Func<List<FriendVm>> provider, Action<FriendVm> onChat, Action<FriendVm> onCall)
    {
        InitializeComponent();

        _provider = provider;
        _onChat = onChat;
        _onCall = onCall;

        Opacity = 0;
        BeginAnimation(OpacityProperty,
            new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));

        Loaded += (_, _) => Reload();
        Closing += (_, _) => _timer.Stop();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => Reload();
        _timer.Start();
    }

    /// <summary>Перечитывает список друзей.</summary>
    private void Reload()
    {
        try
        {
            var items = _provider();

            FriendsItems.ItemsSource = items;
            CountText.Text = items.Count == 0 ? "" : items.Count.ToString();
            EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch { /* окно не должно падать из-за сети */ }
    }

    private void Chat_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not FriendVm vm) return;

        _onChat(vm);
        Close();
    }

    private void Call_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not FriendVm vm) return;

        _onCall(vm);
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
