using ChessRealms.Engine;

namespace PortableChess.Services;

public sealed class ChessMatch
{
    private ChessGame _game = new();
    private readonly List<string> _uciMoves = [];
    private string _startFen = ChessGame.StartingFen;

    public PieceColor CurrentColor => _game.CurrentColor;
    public bool IsFinished => _game.IsFinished;
    public bool IsInCheck => _game.IsInCheck;
    public GameOutcome Outcome => _game.Outcome;
    public string CurrentFen => _game.ToFen();
    public string StartFen => _startFen;
    public IReadOnlyList<string> UciMoves => _uciMoves;
    public int MoveCount => _uciMoves.Count;

    public ChessPiece GetPieceAt(int squareIndex)
    {
        return _game.GetPiece(Square.Parse(ToSquareName(squareIndex)));
    }

    public HashSet<int> GetLegalTargets(int sourceIndex)
    {
        return _game.GetLegalMoves()
            .Where(move => ToSquareIndex(move.Source) == sourceIndex)
            .Select(move => ToSquareIndex(move.Target))
            .ToHashSet();
    }

    public bool TryMove(int sourceIndex, int targetIndex)
    {
        if (sourceIndex is < 0 or >= 64 || targetIndex is < 0 or >= 64)
        {
            return false;
        }

        string moveText = ToSquareName(sourceIndex) + ToSquareName(targetIndex);
        ChessPiece piece = GetPieceAt(sourceIndex);
        int targetRank = targetIndex / 8;
        if (piece.Value == PieceValue.Pawn && targetRank is 0 or 7)
        {
            moveText += "q";
        }

        return TryMove(moveText);
    }

    public bool TryMove(string moveText)
    {
        if (!CoordinateMove.TryParse(moveText, out CoordinateMove move)
            || _game.MakeMove(move) == MoveResult.None)
        {
            return false;
        }

        _uciMoves.Add(moveText);
        return true;
    }

    public bool UndoLastMove()
    {
        if (!_game.UndoMove())
        {
            return false;
        }

        _uciMoves.RemoveAt(_uciMoves.Count - 1);
        return true;
    }

    public void Reset()
    {
        LoadMoves(ChessGame.StartingFen, [], 0);
    }

    public void LoadMoves(string startFen, IReadOnlyList<string> moves, int moveCount)
    {
        if (moveCount < 0 || moveCount > moves.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(moveCount));
        }

        ChessGame loadedGame = ChessGame.FromFen(startFen);
        List<string> loadedMoves = [];
        for (int index = 0; index < moveCount; index++)
        {
            string moveText = moves[index];
            if (!CoordinateMove.TryParse(moveText, out CoordinateMove move)
                || loadedGame.MakeMove(move) == MoveResult.None)
            {
                throw new FormatException($"La sequenza contiene una mossa UCI non valida: {moveText}");
            }

            loadedMoves.Add(moveText);
        }

        _game = loadedGame;
        _startFen = startFen;
        _uciMoves.Clear();
        _uciMoves.AddRange(loadedMoves);
    }

    private static string ToSquareName(int squareIndex)
    {
        int file = squareIndex % 8;
        int rank = squareIndex / 8;
        return string.Create(2, (file, rank), static (characters, state) =>
        {
            characters[0] = (char)('a' + state.file);
            characters[1] = (char)('1' + state.rank);
        });
    }

    private static int ToSquareIndex(Square square)
    {
        string squareName = square.ToString();
        return (squareName[1] - '1') * 8 + squareName[0] - 'a';
    }
}