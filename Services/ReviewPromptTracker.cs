using System.IO;
using System.Text.Json;

namespace PortableChess.Services;

/// <summary>
/// Decides when to ask the player for a review. The app asks only after real use
/// (enough minutes across more than one launch, or a few finished games), never
/// during a game, and never again once the player has answered "leave a review"
/// or "don't ask again". "Later" postpones the question by a week.
/// </summary>
public sealed class ReviewPromptTracker
{
    public static readonly TimeSpan MinimumUsage = TimeSpan.FromMinutes(45);
    public const int MinimumLaunches = 2;
    public const int FinishedGamesThreshold = 3;
    public static readonly TimeSpan SnoozeDuration = TimeSpan.FromDays(7);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly Func<DateTimeOffset> _clock;
    private DateTimeOffset _sessionStart;
    private ReviewPromptState _state;

    public ReviewPromptTracker(string? filePath = null, Func<DateTimeOffset>? clock = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PortableChess",
            "review-prompt.json");
        _clock = clock ?? (() => DateTimeOffset.Now);
        _state = Load();
        _sessionStart = _clock();
    }

    public ReviewPromptState State => _state;

    public void RegisterLaunch()
    {
        _state.Launches++;
        Persist();
    }

    public void RegisterFinishedGame()
    {
        _state.FinishedGames++;
        Persist();
    }

    public bool ShouldAsk()
    {
        if (_state.Answered)
        {
            return false;
        }

        DateTimeOffset now = _clock();
        if (_state.SnoozedUntil is { } snoozedUntil && now < snoozedUntil)
        {
            return false;
        }

        TimeSpan usage = TimeSpan.FromSeconds(_state.UsageSeconds) + (now - _sessionStart);
        bool usedEnough = usage >= MinimumUsage && _state.Launches >= MinimumLaunches;
        return usedEnough || _state.FinishedGames >= FinishedGamesThreshold;
    }

    public void MarkReviewed()
    {
        _state.Answered = true;
        Persist();
    }

    public void MarkNeverAsk()
    {
        _state.Answered = true;
        Persist();
    }

    public void Snooze()
    {
        _state.SnoozedUntil = _clock() + SnoozeDuration;
        Persist();
    }

    /// <summary>Adds the time of the current session to the stored total.</summary>
    public void FlushUsage()
    {
        DateTimeOffset now = _clock();
        _state.UsageSeconds += Math.Max(0, (now - _sessionStart).TotalSeconds);
        _sessionStart = now;
        Persist();
    }

    private ReviewPromptState Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                return JsonSerializer.Deserialize<ReviewPromptState>(File.ReadAllText(_filePath), JsonOptions) ?? new();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
        }

        return new();
    }

    private void Persist()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            string temporaryPath = _filePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(_state, JsonOptions));
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A missing prompt is harmless; never interrupt the game for this.
        }
    }
}

public sealed class ReviewPromptState
{
    public int Launches { get; set; }
    public int FinishedGames { get; set; }
    public double UsageSeconds { get; set; }
    public DateTimeOffset? SnoozedUntil { get; set; }
    public bool Answered { get; set; }
}
