using System.Windows;
using System.Windows.Input;
using PortableChess.Models;
using PortableChess.Services;

namespace PortableChess;

public partial class HistoryWindow : Window
{
    private readonly GameHistoryStore _historyStore;

    public HistoryWindow(GameHistoryStore historyStore)
    {
        InitializeComponent();
        _historyStore = historyStore;
        RefreshGames();
    }

    public SavedGame? SelectedGame => GamesList.SelectedItem as SavedGame;

    private void RefreshGames(Guid? selectedId = null)
    {
        List<SavedGame> games = _historyStore.Load()
            .OrderByDescending(game => game.SavedAt)
            .ToList();
        GamesList.ItemsSource = games;
        if (selectedId is Guid id)
        {
            GamesList.SelectedItem = games.FirstOrDefault(game => game.Id == id);
        }
    }

    private void ReplayButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedGame is null)
        {
            return;
        }

        DialogResult = true;
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedGame is not { } selectedGame)
        {
            return;
        }

        _historyStore.Delete(selectedGame.Id);
        RefreshGames();
    }

    private void GamesList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SelectedGame is not null)
        {
            DialogResult = true;
        }
    }
}