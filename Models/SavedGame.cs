using System.Text.Json.Serialization;

namespace PortableChess.Models;

public sealed class SavedGame
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset SavedAt { get; init; } = DateTimeOffset.Now;
    public string White { get; init; } = "Bianco";
    public string Black { get; init; } = "Nero";
    public string Result { get; init; } = "*";
    public string StartFen { get; init; } = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
    public List<string> Moves { get; init; } = [];
    public string Source { get; init; } = "Partita locale";

    [JsonIgnore]
    public string Summary => $"{SavedAt:dd/MM/yyyy HH:mm}  ·  {White} - {Black}  ·  {Result}  ·  {Moves.Count} mosse";
}