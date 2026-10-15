using System.Diagnostics;
using ChessRealms.Engine;

namespace PortableChess.Services;

public sealed class MatchClock
{
    private readonly TimeSpan _initialTime;
    private TimeSpan _whiteRemaining;
    private TimeSpan _blackRemaining;
    private readonly Stopwatch _turnStopwatch = new();

    public MatchClock(TimeSpan initialTime)
    {
        _initialTime = initialTime;
        Reset();
    }

    public PieceColor? ActiveColor { get; private set; }

    public TimeSpan GetRemaining(PieceColor color)
    {
        TimeSpan remaining = color == PieceColor.White ? _whiteRemaining : _blackRemaining;
        if (ActiveColor == color && _turnStopwatch.IsRunning)
        {
            remaining -= _turnStopwatch.Elapsed;
        }

        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    public ClockSnapshot Capture()
    {
        return new ClockSnapshot(GetRemaining(PieceColor.White), GetRemaining(PieceColor.Black), ActiveColor);
    }

    public void SwitchTo(PieceColor color)
    {
        CommitActiveTime();
        ActiveColor = color;
        _turnStopwatch.Restart();
    }

    public void Restore(ClockSnapshot snapshot)
    {
        _turnStopwatch.Reset();
        _whiteRemaining = snapshot.WhiteRemaining;
        _blackRemaining = snapshot.BlackRemaining;
        ActiveColor = snapshot.ActiveColor;
        if (ActiveColor is not null)
        {
            _turnStopwatch.Start();
        }
    }

    public void Stop()
    {
        CommitActiveTime();
        ActiveColor = null;
        _turnStopwatch.Reset();
    }

    public void Reset()
    {
        _turnStopwatch.Reset();
        _whiteRemaining = _initialTime;
        _blackRemaining = _initialTime;
        ActiveColor = null;
    }

    private void CommitActiveTime()
    {
        if (ActiveColor is not { } color)
        {
            return;
        }

        if (color == PieceColor.White)
        {
            _whiteRemaining = GetRemaining(color);
        }
        else
        {
            _blackRemaining = GetRemaining(color);
        }

        _turnStopwatch.Reset();
    }
}

public readonly record struct ClockSnapshot(
    TimeSpan WhiteRemaining,
    TimeSpan BlackRemaining,
    PieceColor? ActiveColor);