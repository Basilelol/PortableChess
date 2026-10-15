using System.Text.RegularExpressions;
using ChessRealms.Engine;

namespace PortableChess.Services;

public sealed class PgnImporter
{
    private static readonly Regex HeaderPattern = new(
        "^\\[(?<name>[A-Za-z0-9_]+)\\s+\"(?<value>.*)\"\\]\\s*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    public ImportedGame Parse(string pgn)
    {
        Dictionary<string, string> headers = HeaderPattern.Matches(pgn)
            .ToDictionary(
                match => match.Groups["name"].Value,
                match => match.Groups["value"].Value,
                StringComparer.OrdinalIgnoreCase);

        string startFen = headers.TryGetValue("FEN", out string? fen)
            ? fen
            : ChessGame.StartingFen;
        ChessGame game;
        try
        {
            game = ChessGame.FromFen(startFen);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            throw new FormatException("La posizione FEN nel PGN non è valida.", exception);
        }

        string movetext = HeaderPattern.Replace(pgn, string.Empty);
        List<string> tokens = Tokenize(RemoveCommentsAndVariations(movetext));
        List<string> moves = [];
        string result = headers.GetValueOrDefault("Result", "*");

        foreach (string token in tokens)
        {
            if (token is "1-0" or "0-1" or "1/2-1/2" or "*")
            {
                result = token;
                break;
            }

            if (token.StartsWith('$') || token.Equals("e.p.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string san = token.TrimEnd('+', '#', '!', '?');
            if (san.Length == 0)
            {
                continue;
            }

            string uciMove = ResolveSan(game, san);
            if (!CoordinateMove.TryParse(uciMove, out CoordinateMove move)
                || game.MakeMove(move) == MoveResult.None)
            {
                throw new FormatException($"Mossa PGN non valida: {token}");
            }

            moves.Add(uciMove);
        }

        return new ImportedGame(
            headers.GetValueOrDefault("White", "Bianco"),
            headers.GetValueOrDefault("Black", "Nero"),
            result,
            startFen,
            moves);
    }

    private static string ResolveSan(ChessGame game, string san)
    {
        san = san.Replace('0', 'O');
        IReadOnlyList<CoordinateMove> legalMoves = game.GetLegalMoves();

        if (san is "O-O" or "O-O-O")
        {
            int targetFile = san == "O-O" ? 6 : 2;
            CoordinateMove[] castles = legalMoves
                .Where(move => game.GetPiece(move.Source).Value == PieceValue.King
                    && move.Source.ToString()[0] == 'e'
                    && move.Target.ToString()[0] == (char)('a' + targetFile))
                .ToArray();
            return GetUniqueUciMove(castles, san);
        }

        PieceValue pieceValue = PieceValue.Pawn;
        int prefixLength = 0;
        if (san[0] is 'K' or 'Q' or 'R' or 'B' or 'N')
        {
            pieceValue = san[0] switch
            {
                'K' => PieceValue.King,
                'Q' => PieceValue.Queen,
                'R' => PieceValue.Rook,
                'B' => PieceValue.Bishop,
                _ => PieceValue.Knight
            };
            prefixLength = 1;
        }

        PieceValue promotion = PieceValue.None;
        int equalsIndex = san.IndexOf('=');
        if (equalsIndex >= 0)
        {
            if (equalsIndex + 1 >= san.Length)
            {
                throw new FormatException($"Promozione PGN non valida: {san}");
            }

            promotion = PromotionFrom(san[equalsIndex + 1]);
            san = san[..equalsIndex];
        }
        else if (san.Length > 2 && san[^1] is 'Q' or 'R' or 'B' or 'N' && char.IsDigit(san[^2]))
        {
            promotion = PromotionFrom(san[^1]);
            san = san[..^1];
        }

        if (san.Length < 2)
        {
            throw new FormatException($"Notazione SAN non valida: {san}");
        }

        string targetName = san[^2..];
        if (!Square.TryParse(targetName, out Square target))
        {
            throw new FormatException($"Casella SAN non valida: {targetName}");
        }

        string disambiguation = san[prefixLength..^2].Replace("x", string.Empty, StringComparison.Ordinal);
        bool isCapture = san.Contains('x');
        CoordinateMove[] candidates = legalMoves
            .Where(move => move.Target == target
                && move.Promotion == promotion
                && game.GetPiece(move.Source).Value == pieceValue
                && MatchesDisambiguation(move.Source.ToString(), disambiguation)
                && IsCapture(game, move, pieceValue) == isCapture)
            .ToArray();

        return GetUniqueUciMove(candidates, san);
    }

    private static bool MatchesDisambiguation(string source, string disambiguation)
    {
        return disambiguation.All(character => source.Contains(character));
    }

    private static bool IsCapture(ChessGame game, CoordinateMove move, PieceValue pieceValue)
    {
        if (!game.GetPiece(move.Target).IsEmpty)
        {
            return true;
        }

        return pieceValue == PieceValue.Pawn && move.Source.ToString()[0] != move.Target.ToString()[0];
    }

    private static string GetUniqueUciMove(IReadOnlyCollection<CoordinateMove> candidates, string san)
    {
        if (candidates.Count != 1)
        {
            throw new FormatException(candidates.Count == 0
                ? $"Nessuna mossa legale corrisponde a {san}."
                : $"La mossa {san} è ambigua nel PGN.");
        }

        CoordinateMove move = candidates.First();
        string promotion = move.Promotion switch
        {
            PieceValue.Knight => "n",
            PieceValue.Bishop => "b",
            PieceValue.Rook => "r",
            PieceValue.Queen => "q",
            _ => string.Empty
        };
        return $"{move.Source}{move.Target}{promotion}";
    }

    private static PieceValue PromotionFrom(char piece)
    {
        return char.ToUpperInvariant(piece) switch
        {
            'Q' => PieceValue.Queen,
            'R' => PieceValue.Rook,
            'B' => PieceValue.Bishop,
            'N' => PieceValue.Knight,
            _ => throw new FormatException($"Pezzo di promozione non valido: {piece}")
        };
    }

    private static List<string> Tokenize(string movetext)
    {
        List<string> tokens = [];
        foreach (string rawToken in movetext.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string token = rawToken;
            int index = 0;
            while (index < token.Length && char.IsDigit(token[index]))
            {
                index++;
            }

            if (index > 0 && index < token.Length && token[index] == '.')
            {
                while (index < token.Length && token[index] == '.')
                {
                    index++;
                }

                token = token[index..];
            }

            token = token.Trim();
            if (token.Length > 0)
            {
                tokens.Add(token);
            }
        }

        return tokens;
    }

    private static string RemoveCommentsAndVariations(string text)
    {
        System.Text.StringBuilder result = new(text.Length);
        int variationDepth = 0;
        bool inBraceComment = false;
        bool inLineComment = false;

        foreach (char character in text)
        {
            if (inLineComment)
            {
                if (character == '\n')
                {
                    inLineComment = false;
                    result.Append(' ');
                }

                continue;
            }

            if (inBraceComment)
            {
                if (character == '}')
                {
                    inBraceComment = false;
                    result.Append(' ');
                }

                continue;
            }

            if (character == '{')
            {
                inBraceComment = true;
                continue;
            }

            if (character == ';')
            {
                inLineComment = true;
                continue;
            }

            if (character == '(')
            {
                variationDepth++;
                continue;
            }

            if (character == ')' && variationDepth > 0)
            {
                variationDepth--;
                continue;
            }

            if (variationDepth == 0)
            {
                result.Append(character);
            }
        }

        return result.ToString();
    }
}

public sealed record ImportedGame(string White, string Black, string Result, string StartFen, List<string> Moves);