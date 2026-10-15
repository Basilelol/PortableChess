using System.IO;
using System.Text.Json;
using PortableChess.Models;

namespace PortableChess.Services;

public sealed class GameHistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;

    public GameHistoryStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PortableChess",
            "games.json");
    }

    public string FilePath => _filePath;

    public List<SavedGame> Load()
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<SavedGame>>(File.ReadAllText(_filePath), JsonOptions) ?? [];
    }

    public void Save(SavedGame game)
    {
        List<SavedGame> games = Load();
        games.RemoveAll(existing => existing.Id == game.Id);
        games.Add(game);

        string directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = _filePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(games, JsonOptions));
        File.Move(temporaryPath, _filePath, overwrite: true);
    }

    public void Delete(Guid id)
    {
        List<SavedGame> games = Load();
        if (games.RemoveAll(game => game.Id == id) == 0)
        {
            return;
        }

        string temporaryPath = _filePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(games, JsonOptions));
        File.Move(temporaryPath, _filePath, overwrite: true);
    }
}