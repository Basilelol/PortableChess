using System.Diagnostics;
using System.IO;
using System.Threading.Channels;

namespace PortableChess.Services;

public sealed class StockfishEngine : IAsyncDisposable
{
    public const int MinimumElo = 1320;
    public const int MaximumElo = 3190;

    private readonly Process _process;
    private readonly Channel<string> _output = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });
    private readonly SemaphoreSlim _commandLock = new(1, 1);
    private bool _started;
    private bool _disposed;

    private StockfishEngine(string executablePath)
    {
        _process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                WorkingDirectory = Path.GetDirectoryName(executablePath)!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        _process.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is null)
            {
                _output.Writer.TryComplete();
            }
            else
            {
                _output.Writer.TryWrite(eventArgs.Data);
            }
        };
        _process.ErrorDataReceived += (_, _) => { };
    }

    public static async Task<StockfishEngine> StartAsync(string executablePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException("Non trovo l'eseguibile Stockfish.", executablePath);
        }

        StockfishEngine engine = new(executablePath);
        try
        {
            if (!engine._process.Start())
            {
                throw new InvalidOperationException("Non è stato possibile avviare Stockfish.");
            }

            engine._started = true;
            engine._process.BeginOutputReadLine();
            engine._process.BeginErrorReadLine();
            await engine.SendCommandAsync("uci", cancellationToken);
            await engine.ReadUntilAsync(line => line == "uciok", TimeSpan.FromSeconds(15), cancellationToken);
            await engine.SendCommandAsync("setoption name Threads value 1", cancellationToken);
            await engine.SendCommandAsync("setoption name Hash value 64", cancellationToken);
            await engine.SendCommandAsync("isready", cancellationToken);
            await engine.ReadUntilAsync(line => line == "readyok", TimeSpan.FromSeconds(15), cancellationToken);
            return engine;
        }
        catch
        {
            await engine.DisposeAsync();
            throw;
        }
    }

    public async Task<string?> FindBestMoveAsync(IReadOnlyList<string> moves, int elo, CancellationToken cancellationToken = default)
    {
        if (elo is < MinimumElo or > MaximumElo)
        {
            throw new ArgumentOutOfRangeException(nameof(elo), $"L'Elo deve essere tra {MinimumElo} e {MaximumElo}.");
        }

        await _commandLock.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_process.HasExited)
            {
                throw new InvalidOperationException("Stockfish si è chiuso inaspettatamente.");
            }

            await SendCommandAsync("setoption name UCI_LimitStrength value true", cancellationToken);
            await SendCommandAsync($"setoption name UCI_Elo value {elo}", cancellationToken);
            await SendCommandAsync("isready", cancellationToken);
            await ReadUntilAsync(line => line == "readyok", TimeSpan.FromSeconds(15), cancellationToken);

            string moveList = moves.Count == 0 ? string.Empty : $" moves {string.Join(' ', moves)}";
            await SendCommandAsync($"position startpos{moveList}", cancellationToken);
            await SendCommandAsync("go movetime 700", cancellationToken);
            string bestMoveLine = await ReadUntilAsync(
                line => line.StartsWith("bestmove ", StringComparison.Ordinal),
                TimeSpan.FromSeconds(20),
                cancellationToken);

            string[] parts = bestMoveLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 1 && parts[1] != "(none)" ? parts[1] : null;
        }
        finally
        {
            _commandLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_started && !_process.HasExited)
        {
            try
            {
                await SendCommandAsync("quit", CancellationToken.None);
                await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (TimeoutException)
            {
                _process.Kill(entireProcessTree: true);
                await _process.WaitForExitAsync();
            }
            catch (InvalidOperationException)
            {
            }
        }

        _process.Dispose();
        _commandLock.Dispose();
    }

    private async Task SendCommandAsync(string command, CancellationToken cancellationToken)
    {
        await _process.StandardInput.WriteLineAsync(command.AsMemory(), cancellationToken);
        await _process.StandardInput.FlushAsync(cancellationToken);
    }

    private async Task<string> ReadUntilAsync(
        Func<string, bool> predicate,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            while (true)
            {
                string line = await _output.Reader.ReadAsync(timeoutSource.Token);
                if (predicate(line))
                {
                    return line;
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Stockfish non ha risposto entro il tempo previsto.");
        }
    }
}