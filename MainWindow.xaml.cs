using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Threading;
using System.Windows.Interop;
using ChessRealms.Engine;
using PortableChess.Models;
using PortableChess.Services;
using System.Windows.Shapes;

namespace PortableChess;
public partial class MainWindow : Window
{
    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNotTopmost = new(-2);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr handle, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    private Brush LightSquareBrush = new SolidColorBrush(Color.FromRgb(149, 169, 154));
    private Brush DarkSquareBrush = new SolidColorBrush(Color.FromRgb(80, 107, 91));
    private Brush SelectedSquareBrush = new SolidColorBrush(Color.FromRgb(210, 138, 89));
    private Brush LastMoveBrush = new SolidColorBrush(Color.FromRgb(194, 170, 110));
    private Brush WhitePieceBrush = new SolidColorBrush(Color.FromRgb(255, 253, 246));
    private Brush BlackPieceBrush = new SolidColorBrush(Color.FromRgb(23, 35, 27));
    private Brush MoveMarkerBrush = new SolidColorBrush(Color.FromArgb(105, 32, 53, 45));
    private Brush WindowForegroundBrush = new SolidColorBrush(Color.FromRgb(32, 51, 42));
    private Brush MutedTextBrush = new SolidColorBrush(Color.FromRgb(100, 117, 106));
    private Brush ControlSurfaceBrush = new SolidColorBrush(Color.FromRgb(222, 229, 222));
    private Brush AccentBrush = new SolidColorBrush(Color.FromRgb(210, 127, 80));
    private Color WhitePieceShadowColor = Color.FromRgb(32, 48, 39);

    private readonly Button[,] _squareButtons = new Button[8, 8];
    private readonly TextBlock[,] _pieceLabels = new TextBlock[8, 8];
    private readonly List<TextBlock> _coordinateLabels = [];
    private readonly Ellipse[,] _moveMarkers = new Ellipse[8, 8];
    private readonly Border[,] _checkmateMarkers = new Border[8, 8];
    private readonly ChessMatch _match = new();
    private readonly MatchClock _clock = new(TimeSpan.FromMinutes(10));
    private readonly Stack<ClockSnapshot> _clockHistory = new();
    private readonly DispatcherTimer _uiTimer;
    private readonly CancellationTokenSource _shutdownToken = new();
    private readonly GameHistoryStore _historyStore = new();
    private readonly PgnImporter _pgnImporter = new();
    private readonly ReviewPromptTracker _reviewPrompt = new();
    private bool _reviewPromptShownThisSession;
    private bool _isClosing;
    private StockfishEngine? _stockfish;
    private HashSet<int> _legalTargets = [];
    private readonly HashSet<int> _redSquareAnnotations = [];
    private readonly List<(int Source, int Target)> _arrowAnnotations = [];
    private int? _selectedSquare;
    private int? _pendingDragSource;
    private int? _pendingAnnotationSource;
    private Point _dragOrigin;
    private bool _isDraggingPieces;
    private int? _flaggedColor;
    private int? _lastMoveSource;
    private int? _lastMoveTarget;
    private bool _interfaceReady;
    private bool _engineThinking;
    private bool _gameStarted;
    private bool _isDarkTheme;
    private string? _engineError;
    private bool _isCompact;
    private double _expandedWidth = 900;
    private double _expandedHeight = 700;
    private WindowState _expandedWindowState = WindowState.Normal;
    private int? _positionScoreCentipawns;
    private int? _positionMateIn;
    private bool _isReviewMode;
    private bool _currentGameSaved;
    private string _reviewStartFen = ChessGame.StartingFen;
    private List<string> _reviewMoves = [];
    private string _reviewWhite = "Bianco";
    private string _reviewBlack = "Nero";
    private string _reviewResult = "*";
    private int _reviewPly;
    private Guid? _currentSavedGameId;

    private bool IsEngineMode => ModeComboBox.SelectedIndex == 1;
    private PieceColor EngineColor => PlayerColorComboBox.SelectedIndex == 0 ? PieceColor.Black : PieceColor.White;
    private bool IsEngineTurn => IsEngineMode && _match.CurrentColor == EngineColor;

    public MainWindow()
    {
        InitializeComponent();
        BuildBoard();
        ApplyTheme();

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _uiTimer.Tick += UiTimer_Tick;
        _uiTimer.Start();

        RefreshBoard();
        RefreshSidebar();
        _interfaceReady = true;
        RefreshEngineSettings();

        _reviewPrompt.RegisterLaunch();
        Loaded += (_, _) =>
        {
            DispatcherTimer startupPromptTimer = new() { Interval = TimeSpan.FromSeconds(4) };
            startupPromptTimer.Tick += (_, _) =>
            {
                startupPromptTimer.Stop();
                MaybeAskForReview();
            };
            startupPromptTimer.Start();
        };
    }

    private bool IsGameInProgress => _gameStarted && !_isReviewMode && !_match.IsFinished && _flaggedColor is null;

    private void MaybeAskForReview()
    {
        if (_reviewPromptShownThisSession || _isClosing || _isCompact || _engineThinking || IsGameInProgress || !IsVisible || !_reviewPrompt.ShouldAsk())
        {
            return;
        }

        _reviewPromptShownThisSession = true;
        ReviewPromptWindow prompt = new() { Owner = this, Topmost = Topmost };
        prompt.ShowDialog();
        switch (prompt.Choice)
        {
            case ReviewPromptChoice.Review:
                _reviewPrompt.MarkReviewed();
                AppLinks.TryOpen(AppLinks.ReviewUrl);
                break;
            case ReviewPromptChoice.Never:
                _reviewPrompt.MarkNeverAsk();
                break;
            default:
                _reviewPrompt.Snooze();
                break;
        }
    }

    private void ApplyTheme()
    {
        Color windowColor = _isDarkTheme ? Color.FromRgb(25, 31, 27) : Color.FromRgb(232, 236, 230);
        Color textColor = _isDarkTheme ? Color.FromRgb(240, 240, 232) : Color.FromRgb(32, 51, 42);
        Color frameColor = _isDarkTheme ? Color.FromRgb(12, 18, 14) : Color.FromRgb(32, 53, 45);
        Color lightSquareColor = _isDarkTheme ? Color.FromRgb(102, 123, 109) : Color.FromRgb(149, 169, 154);
        Color darkSquareColor = _isDarkTheme ? Color.FromRgb(51, 69, 57) : Color.FromRgb(80, 107, 91);
        Color selectedColor = _isDarkTheme ? Color.FromRgb(166, 91, 54) : Color.FromRgb(210, 138, 89);
        Color lastMoveColor = _isDarkTheme ? Color.FromRgb(125, 108, 64) : Color.FromRgb(194, 170, 110);
        Color controlColor = _isDarkTheme ? Color.FromRgb(47, 57, 50) : Color.FromRgb(222, 229, 222);
        Color mutedColor = _isDarkTheme ? Color.FromRgb(178, 188, 178) : Color.FromRgb(100, 117, 106);
        Color whiteClockColor = _isDarkTheme ? Color.FromRgb(45, 55, 48) : Color.FromRgb(245, 246, 240);
        Color blackClockColor = _isDarkTheme ? Color.FromRgb(12, 18, 14) : Color.FromRgb(32, 53, 45);
        Color clockBorderColor = _isDarkTheme ? Color.FromRgb(83, 99, 86) : Color.FromRgb(201, 210, 200);
        Color whitePieceColor = Color.FromRgb(216, 184, 119);
        Color blackPieceColor = Color.FromRgb(14, 20, 16);

        Background = new SolidColorBrush(windowColor);
        Foreground = new SolidColorBrush(textColor);
        WindowForegroundBrush = new SolidColorBrush(textColor);
        MutedTextBrush = new SolidColorBrush(mutedColor);
        ControlSurfaceBrush = new SolidColorBrush(controlColor);
        AccentBrush = new SolidColorBrush(selectedColor);
        LightSquareBrush = new SolidColorBrush(lightSquareColor);
        DarkSquareBrush = new SolidColorBrush(darkSquareColor);
        SelectedSquareBrush = new SolidColorBrush(selectedColor);
        LastMoveBrush = new SolidColorBrush(lastMoveColor);
        WhitePieceBrush = new SolidColorBrush(whitePieceColor);
        BlackPieceBrush = new SolidColorBrush(blackPieceColor);
        MoveMarkerBrush = new SolidColorBrush(Color.FromArgb(110, 14, 24, 18));
        WhitePieceShadowColor = _isDarkTheme ? Color.FromRgb(45, 61, 51) : Color.FromRgb(32, 48, 39);
        foreach (TextBlock coordinateLabel in _coordinateLabels)
        {
            coordinateLabel.Foreground = MutedTextBrush;
        }

        BoardBorder.Background = new SolidColorBrush(frameColor);
        EvaluationBar.Background = new SolidColorBrush(frameColor);
        BlackEvaluationFace.Background = new SolidColorBrush(darkSquareColor);
        WhiteEvaluationFace.Background = new SolidColorBrush(lightSquareColor);
        PositionScoreText.Foreground = Foreground;
        StatusText.Foreground = Foreground;
        ReviewStatusText.Foreground = Foreground;
        PlayerColorHeaderText.Foreground = MutedTextBrush;
        StrengthHeaderText.Foreground = MutedTextBrush;
        MoveHistoryHeaderText.Foreground = MutedTextBrush;

        WhiteClockBorder.Background = new SolidColorBrush(whiteClockColor);
        WhiteClockBorder.BorderBrush = new SolidColorBrush(clockBorderColor);
        WhiteClockText.Foreground = WindowForegroundBrush;
        WhiteClockLabel.Foreground = MutedTextBrush;
        CompactWhiteClockBorder.Background = new SolidColorBrush(whiteClockColor);
        CompactWhiteClockBorder.BorderBrush = new SolidColorBrush(clockBorderColor);
        CompactWhiteClockText.Foreground = WindowForegroundBrush;
        CompactWhiteClockLabel.Foreground = MutedTextBrush;

        BlackClockBorder.Background = new SolidColorBrush(blackClockColor);
        BlackClockBorder.BorderBrush = new SolidColorBrush(frameColor);
        BlackClockText.Foreground = new SolidColorBrush(Color.FromRgb(248, 247, 240));
        BlackClockLabel.Foreground = new SolidColorBrush(Color.FromRgb(202, 212, 202));
        CompactBlackClockBorder.Background = new SolidColorBrush(blackClockColor);
        CompactBlackClockBorder.BorderBrush = new SolidColorBrush(frameColor);
        CompactBlackClockText.Foreground = new SolidColorBrush(Color.FromRgb(248, 247, 240));
        CompactBlackClockLabel.Foreground = new SolidColorBrush(Color.FromRgb(202, 212, 202));

        foreach (Button button in new[]
        {
            UndoButton, SaveGameButton, ImportPgnButton, HistoryButton, CompactModeButton,
            ThemeButton, PreviousPlyButton, NextPlyButton, RestoreWindowButton
        })
        {
            button.Background = ControlSurfaceBrush;
            button.Foreground = WindowForegroundBrush;
        }

        NewGameButton.Background = AccentBrush;
        NewGameButton.Foreground = Brushes.White;
        StartGameButton.Background = AccentBrush;
        StartGameButton.Foreground = Brushes.White;
        CompactStartButton.Background = AccentBrush;
        CompactStartButton.Foreground = Brushes.White;
        ModeComboBox.Background = ControlSurfaceBrush;
        ModeComboBox.Foreground = WindowForegroundBrush;
        ModeComboBox.BorderBrush = new SolidColorBrush(clockBorderColor);
        PlayerColorComboBox.Background = ControlSurfaceBrush;
        PlayerColorComboBox.Foreground = WindowForegroundBrush;
        PlayerColorComboBox.BorderBrush = new SolidColorBrush(clockBorderColor);
        ApplyComboBoxItemTheme(ModeComboBox);
        ApplyComboBoxItemTheme(PlayerColorComboBox);
        ThemeButton.Content = _isDarkTheme ? "Tema chiaro" : "Tema scuro";

        if (HeaderPanel.Children.Count > 1 && HeaderPanel.Children[1] is TextBlock title)
        {
            title.Foreground = WindowForegroundBrush;
        }

        RefreshBoard();
        RefreshSidebar();
    }

    private void ApplyComboBoxItemTheme(ComboBox comboBox)
    {
        foreach (object item in comboBox.Items)
        {
            if (item is ComboBoxItem comboBoxItem)
            {
                comboBoxItem.Background = Brushes.Transparent;
                comboBoxItem.Foreground = WindowForegroundBrush;
            }
        }
    }

    private void BuildBoard()
    {
        BuildCoordinateLabels();

        for (int row = 0; row < 8; row++)
        {
            BoardGrid.RowDefinitions.Add(new RowDefinition());
            BoardGrid.ColumnDefinitions.Add(new ColumnDefinition());
        }

        for (int row = 0; row < 8; row++)
        {
            for (int column = 0; column < 8; column++)
            {
                int squareIndex = (7 - row) * 8 + column;
                Grid squareContent = new();
                TextBlock pieceLabel = new()
                {
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    FontSize = 48,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
                Ellipse moveMarker = new()
                {
                    Width = 15,
                    Height = 15,
                    Fill = MoveMarkerBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed
                };
                squareContent.Children.Add(moveMarker);
                squareContent.Children.Add(pieceLabel);

                Border checkmateMarker = new()
                {
                    Width = 19,
                    Height = 19,
                    CornerRadius = new CornerRadius(10),
                    Background = Brushes.Crimson,
                    BorderBrush = Brushes.White,
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(2),
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed,
                    Child = new TextBlock
                    {
                        Text = "×",
                        Foreground = Brushes.White,
                        FontSize = 14,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextAlignment = TextAlignment.Center
                    }
                };
                squareContent.Children.Add(checkmateMarker);

                Button squareButton = new()
                {
                    Tag = squareIndex,
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(0),
                    Focusable = false,
                    Cursor = Cursors.Hand,
                    Content = squareContent,
                    ToolTip = SquareName(squareIndex)
                };
                System.Windows.Automation.AutomationProperties.SetName(squareButton, SquareName(squareIndex));
                squareButton.Click += SquareButton_Click;

                Grid.SetRow(squareButton, row);
                Grid.SetColumn(squareButton, column);
                BoardGrid.Children.Add(squareButton);
                _squareButtons[row, column] = squareButton;
                _pieceLabels[row, column] = pieceLabel;
                _moveMarkers[row, column] = moveMarker;
                _checkmateMarkers[row, column] = checkmateMarker;
            }
        }
    }

    private void BuildCoordinateLabels()
    {
        for (int file = 0; file < 8; file++)
        {
            TextBlock topLabel = CreateCoordinateLabel(((char)('a' + file)).ToString());
            Grid.SetRow(topLabel, 0);
            Grid.SetColumn(topLabel, file + 1);
            BoardCoordinateGrid.Children.Add(topLabel);
            _coordinateLabels.Add(topLabel);

            TextBlock bottomLabel = CreateCoordinateLabel(((char)('a' + file)).ToString());
            Grid.SetRow(bottomLabel, 2);
            Grid.SetColumn(bottomLabel, file + 1);
            BoardCoordinateGrid.Children.Add(bottomLabel);
            _coordinateLabels.Add(bottomLabel);
        }

        for (int rank = 0; rank < 8; rank++)
        {
            TextBlock leftLabel = CreateCoordinateLabel((8 - rank).ToString());
            Grid.SetRow(leftLabel, rank + 1);
            Grid.SetColumn(leftLabel, 0);
            BoardCoordinateGrid.Children.Add(leftLabel);
            _coordinateLabels.Add(leftLabel);

            TextBlock rightLabel = CreateCoordinateLabel((8 - rank).ToString());
            Grid.SetRow(rightLabel, rank + 1);
            Grid.SetColumn(rightLabel, 2);
            BoardCoordinateGrid.Children.Add(rightLabel);
            _coordinateLabels.Add(rightLabel);
        }
    }

    private TextBlock CreateCoordinateLabel(string text)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = 9,
            FontWeight = FontWeights.SemiBold,
            Foreground = MutedTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
    }

    private async void SquareButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_gameStarted || _isReviewMode || _flaggedColor is not null || _engineThinking || IsEngineTurn || _match.IsFinished || sender is not Button { Tag: int squareIndex })
        {
            return;
        }

        if (_selectedSquare is int sourceIndex && _legalTargets.Contains(squareIndex))
        {
            await TryUserMoveAsync(sourceIndex, squareIndex);
            return;
        }

        ChessPiece clickedPiece = _match.GetPieceAt(squareIndex);
        if (!clickedPiece.IsEmpty && clickedPiece.Color == _match.CurrentColor)
        {
            _selectedSquare = squareIndex;
            _legalTargets = _match.GetLegalTargets(squareIndex);
        }
        else
        {
            _selectedSquare = null;
            _legalTargets.Clear();
        }

        RefreshBoard();
    }

    private async void StartGameButton_Click(object sender, RoutedEventArgs e)
    {
        if (_gameStarted || _isReviewMode)
        {
            return;
        }

        _gameStarted = true;
        CompactStartOverlay.Visibility = Visibility.Collapsed;
        _clock.SwitchTo(PieceColor.White);
        RefreshSidebar();
        await PlayEngineTurnAsync();
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        _isDarkTheme = !_isDarkTheme;
        ApplyTheme();
    }

    private async Task TryUserMoveAsync(int sourceIndex, int targetIndex)
    {
        bool wasCapture = IsCaptureMove(sourceIndex, targetIndex);
        if (!_gameStarted || _isReviewMode || !_match.TryMove(sourceIndex, targetIndex))
        {
            return;
        }

        PlayMoveSound(wasCapture);

        _clockHistory.Push(_clock.Capture());
        _currentGameSaved = false;
        _lastMoveSource = sourceIndex;
        _lastMoveTarget = targetIndex;
        _selectedSquare = null;
        _legalTargets.Clear();

        if (_match.IsFinished)
        {
            _clock.Stop();
        }
        else
        {
            _clock.SwitchTo(_match.CurrentColor);
        }

        RefreshBoard();
        RefreshSidebar();
        if (_match.IsFinished)
        {
            SaveCurrentGame(showFeedback: false);
        }

        await PlayEngineTurnAsync();
    }

    private void BoardSurface_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_redSquareAnnotations.Count > 0 || _arrowAnnotations.Count > 0)
        {
            _redSquareAnnotations.Clear();
            _arrowAnnotations.Clear();
            RefreshAnnotations();
        }

        _pendingDragSource = null;
        if (!_gameStarted || _isReviewMode || _flaggedColor is not null || _engineThinking || IsEngineTurn || _match.IsFinished)
        {
            return;
        }

        Point point = e.GetPosition(BoardSurface);
        int squareIndex = GetSquareIndexAt(point);
        ChessPiece piece = _match.GetPieceAt(squareIndex);
        if (!piece.IsEmpty && piece.Color == _match.CurrentColor)
        {
            _pendingDragSource = squareIndex;
            _dragOrigin = point;
            _isDraggingPieces = false;
        }
    }

    private void BoardSurface_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_pendingDragSource is not int source || e.LeftButton != MouseButtonState.Pressed || _isDraggingPieces)
        {
            return;
        }

        Point point = e.GetPosition(BoardSurface);
        if (Math.Abs(point.X - _dragOrigin.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(point.Y - _dragOrigin.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _isDraggingPieces = true;
        BoardSurface.Cursor = Cursors.SizeAll;
        BoardSurface.CaptureMouse();
        _selectedSquare = source;
        _legalTargets = _match.GetLegalTargets(source);
        RefreshBoard();
    }

    private async void BoardSurface_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDraggingPieces || _pendingDragSource is not int source)
        {
            _pendingDragSource = null;
            return;
        }

        int target = GetSquareIndexAt(e.GetPosition(BoardSurface));
        _isDraggingPieces = false;
        _pendingDragSource = null;
        BoardSurface.Cursor = Cursors.Hand;
        BoardSurface.ReleaseMouseCapture();
        e.Handled = true;
        await TryUserMoveAsync(source, target);
    }

    private void BoardSurface_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pendingAnnotationSource = GetSquareIndexAt(e.GetPosition(BoardSurface));
    }

    private void BoardSurface_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_pendingAnnotationSource is not int source)
        {
            return;
        }

        int target = GetSquareIndexAt(e.GetPosition(BoardSurface));
        if (source == target)
        {
            if (!_redSquareAnnotations.Add(source))
            {
                _redSquareAnnotations.Remove(source);
            }
        }
        else
        {
            int existingArrow = _arrowAnnotations.FindIndex(arrow => arrow.Source == source && arrow.Target == target);
            if (existingArrow >= 0)
            {
                _arrowAnnotations.RemoveAt(existingArrow);
            }
            else
            {
                _arrowAnnotations.Add((source, target));
            }
        }

        _pendingAnnotationSource = null;
        RefreshAnnotations();
        e.Handled = true;
    }

    private async void NewGameButton_Click(object sender, RoutedEventArgs e)
    {
        await StartNewGameAsync();
    }

    private async void ModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_interfaceReady)
        {
            return;
        }

        RefreshEngineSettings();
        await StartNewGameAsync();
    }

    private async void PlayerColorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_interfaceReady && IsEngineMode)
        {
            await StartNewGameAsync();
        }
    }

    private void EloSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (EloValueText is not null)
        {
            EloValueText.Text = FormatStrength((int)Math.Round(e.NewValue));
        }
    }

    private async Task StartNewGameAsync()
    {
        if (!_isReviewMode)
        {
            SaveCurrentGame(showFeedback: false);
        }

        _match.Reset();
        _currentSavedGameId = null;
        _clock.Reset();
        _gameStarted = false;
        _clockHistory.Clear();
        _selectedSquare = null;
        _legalTargets.Clear();
        _flaggedColor = null;
        _lastMoveSource = null;
        _lastMoveTarget = null;
        _redSquareAnnotations.Clear();
        _arrowAnnotations.Clear();
        RefreshAnnotations();
        _engineError = null;
        _positionScoreCentipawns = null;
        _positionMateIn = null;
        _isReviewMode = false;
        _currentGameSaved = false;
        _reviewMoves = [];
        ReviewPanel.Visibility = Visibility.Collapsed;
        UpdateEvaluationBar();
        RefreshBoard();
        RefreshSidebar();
    }

    private void SaveGameButton_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentGame(showFeedback: true);
    }

    private void SaveCurrentGame(bool showFeedback)
    {
        if (_isReviewMode || _currentGameSaved || _match.MoveCount == 0)
        {
            return;
        }

        string white = !IsEngineMode ? "Bianco" : EngineColor == PieceColor.White ? "Stockfish" : "Giocatore";
        string black = !IsEngineMode ? "Nero" : EngineColor == PieceColor.Black ? "Stockfish" : "Giocatore";
        SavedGame savedGame = new()
        {
            Id = _currentSavedGameId ?? Guid.NewGuid(),
            White = white,
            Black = black,
            Result = GetCurrentResult(),
            StartFen = _match.StartFen,
            Moves = _match.UciMoves.ToList(),
            Source = "Partita locale"
        };

        try
        {
            _historyStore.Save(savedGame);
            _currentSavedGameId = savedGame.Id;
            _currentGameSaved = true;
            if (savedGame.Result != "*" && !_isClosing)
            {
                _reviewPrompt.RegisterFinishedGame();
                Dispatcher.BeginInvoke(MaybeAskForReview, DispatcherPriority.ApplicationIdle);
            }
            if (showFeedback)
            {
                StatusText.Text = "Partita salvata nello storico.";
                RefreshSidebar();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _engineError = $"Impossibile salvare lo storico: {exception.Message}";
            RefreshSidebar();
        }
    }

    private string GetCurrentResult()
    {
        if (_flaggedColor == 0)
        {
            return "0-1";
        }

        if (_flaggedColor == 1)
        {
            return "1-0";
        }

        return _match.Outcome.Result switch
        {
            GameResult.WhiteWin => "1-0",
            GameResult.BlackWin => "0-1",
            GameResult.Draw => "1/2-1/2",
            _ => "*"
        };
    }

    private void ImportPgnButton_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "Importa una partita PGN",
            Filter = "Partite PGN (*.pgn)|*.pgn|File di testo (*.txt)|*.txt|Tutti i file (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            SaveCurrentGame(showFeedback: false);
            ImportedGame importedGame = _pgnImporter.Parse(File.ReadAllText(dialog.FileName));
            SavedGame savedGame = new()
            {
                White = importedGame.White,
                Black = importedGame.Black,
                Result = importedGame.Result,
                StartFen = importedGame.StartFen,
                Moves = importedGame.Moves,
                Source = System.IO.Path.GetFileName(dialog.FileName)
            };
            _historyStore.Save(savedGame);
            LoadReview(savedGame);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException)
        {
            MessageBox.Show(this, exception.Message, "Importazione PGN non riuscita", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void HistoryButton_Click(object sender, RoutedEventArgs e)
    {
        HistoryWindow historyWindow = new(_historyStore)
        {
            Owner = this,
            Background = Background,
            Foreground = Foreground
        };
        if (historyWindow.ShowDialog() == true && historyWindow.SelectedGame is { } selectedGame)
        {
            SaveCurrentGame(showFeedback: false);
            LoadReview(selectedGame);
        }
    }

    private void LoadReview(SavedGame savedGame)
    {
        _isReviewMode = true;
        _currentGameSaved = true;
        _reviewStartFen = savedGame.StartFen;
        _reviewMoves = savedGame.Moves.ToList();
        _reviewWhite = savedGame.White;
        _reviewBlack = savedGame.Black;
        _reviewResult = savedGame.Result;
        _reviewPly = 0;
        _clock.Stop();
        _clockHistory.Clear();
        _redSquareAnnotations.Clear();
        _arrowAnnotations.Clear();
        _engineError = null;
        _positionScoreCentipawns = null;
        _positionMateIn = null;
        ReviewPanel.Visibility = Visibility.Visible;
        _currentSavedGameId = null;
        SetReviewPly(0);
    }

    private void SetReviewPly(int ply)
    {
        _reviewPly = Math.Clamp(ply, 0, _reviewMoves.Count);
        _match.LoadMoves(_reviewStartFen, _reviewMoves, _reviewPly);
        _lastMoveSource = _reviewPly > 0 ? ParseSquareIndex(_reviewMoves[_reviewPly - 1][..2]) : null;
        _lastMoveTarget = _reviewPly > 0 ? ParseSquareIndex(_reviewMoves[_reviewPly - 1].Substring(2, 2)) : null;
        _selectedSquare = null;
        _legalTargets.Clear();
        _flaggedColor = null;
        ReviewStatusText.Text = $"{_reviewWhite} - {_reviewBlack} · {_reviewPly}/{_reviewMoves.Count}";
        UpdateEvaluationBar();
        RefreshBoard();
        RefreshSidebar();
    }

    private void PreviousPlyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isReviewMode)
        {
            SetReviewPly(_reviewPly - 1);
        }
    }

    private void NextPlyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isReviewMode)
        {
            SetReviewPly(_reviewPly + 1);
        }
    }

    private async Task PlayEngineTurnAsync()
    {
        if (!_gameStarted || !IsEngineTurn || _match.IsFinished || _engineThinking)
        {
            return;
        }

        _engineThinking = true;
        _engineError = null;
        RefreshSidebar();

        try
        {
            string enginePath = System.IO.Path.Combine(
                AppContext.BaseDirectory,
                "stockfish",
                "stockfish-windows-x86-64-universal.exe");
            _stockfish ??= await StockfishEngine.StartAsync(enginePath, _shutdownToken.Token);
            PieceColor searchColor = _match.CurrentColor;
            int elo = (int)Math.Round(EloSlider.Value);
            EngineSearchResult searchResult = await _stockfish.FindBestMoveAsync(
                _match.UciMoves,
                elo,
                SkillLevelForElo(elo),
                _shutdownToken.Token);

            _positionScoreCentipawns = searchResult.ScoreCentipawns is int score
                ? searchColor == PieceColor.White ? score : -score
                : null;
            _positionMateIn = searchResult.MateIn is int mate
                ? searchColor == PieceColor.White ? mate : -mate
                : null;

            if (_flaggedColor is not null)
            {
                return;
            }

            if (searchResult.BestMove is not { } bestMove)
            {
                throw new InvalidOperationException("Stockfish non ha restituito una mossa valida.");
            }

            bool wasCapture = IsCaptureMove(ParseSquareIndex(bestMove[..2]), ParseSquareIndex(bestMove.Substring(2, 2)));
            if (!_match.TryMove(bestMove))
            {
                throw new InvalidOperationException("Stockfish non ha restituito una mossa valida.");
            }

            PlayMoveSound(wasCapture);

            _clockHistory.Push(_clock.Capture());
            _currentGameSaved = false;
            _lastMoveSource = ParseSquareIndex(bestMove[..2]);
            _lastMoveTarget = ParseSquareIndex(bestMove.Substring(2, 2));
            UpdateEvaluationBar();
            if (_match.IsFinished)
            {
                _clock.Stop();
            }
            else
            {
                _clock.SwitchTo(_match.CurrentColor);
            }

            RefreshBoard();
            if (_match.IsFinished)
            {
                SaveCurrentGame(showFeedback: false);
            }
        }
        catch (OperationCanceledException) when (_shutdownToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _engineError = $"Errore Stockfish: {exception.Message}";
        }
        finally
        {
            _engineThinking = false;
            RefreshSidebar();
        }
    }

    private async void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_gameStarted || _isReviewMode)
        {
            return;
        }

        int movesToUndo = IsEngineMode ? 2 : 1;
        if (_match.MoveCount < movesToUndo || _clockHistory.Count < movesToUndo)
        {
            return;
        }

        ClockSnapshot restoreSnapshot = default;
        for (int index = 0; index < movesToUndo; index++)
        {
            if (!_match.UndoLastMove())
            {
                return;
            }

            restoreSnapshot = _clockHistory.Pop();
        }

        _clock.Restore(restoreSnapshot);
        _selectedSquare = null;
        _legalTargets.Clear();
        _flaggedColor = null;
        _lastMoveSource = null;
        _lastMoveTarget = null;
        _positionScoreCentipawns = null;
        _positionMateIn = null;
        _currentGameSaved = false;
        RefreshBoard();
        RefreshSidebar();
        UpdateEvaluationBar();
        await PlayEngineTurnAsync();
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        if (_clock.ActiveColor is PieceColor activeColor && _clock.GetRemaining(activeColor) == TimeSpan.Zero)
        {
            _flaggedColor = activeColor == PieceColor.White ? 0 : 1;
            _clock.Stop();
            _currentGameSaved = false;
            SaveCurrentGame(showFeedback: false);
        }

        RefreshSidebar();
    }

    private void RefreshBoard()
    {
        for (int row = 0; row < 8; row++)
        {
            for (int column = 0; column < 8; column++)
            {
                int squareIndex = (7 - row) * 8 + column;
                Brush squareBrush = (row + column) % 2 == 0 ? LightSquareBrush : DarkSquareBrush;
                if (squareIndex == _selectedSquare)
                {
                    squareBrush = SelectedSquareBrush;
                }
                else if (squareIndex == _lastMoveSource || squareIndex == _lastMoveTarget)
                {
                    squareBrush = LastMoveBrush;
                }

                _squareButtons[row, column].Background = squareBrush;
                _moveMarkers[row, column].Visibility = _legalTargets.Contains(squareIndex)
                    && _match.GetPieceAt(squareIndex).IsEmpty
                    ? Visibility.Visible
                    : Visibility.Collapsed;

                ChessPiece piece = _match.GetPieceAt(squareIndex);
                string pieceGlyph = PieceGlyph(piece);
                _pieceLabels[row, column].Text = pieceGlyph;
                bool isMatedKing = _match.IsFinished
                    && _match.Outcome.Reason == FinishReason.Checkmate
                    && piece.Value == PieceValue.King
                    && piece.Color == _match.CurrentColor;
                _checkmateMarkers[row, column].Visibility = isMatedKing ? Visibility.Visible : Visibility.Collapsed;
                _pieceLabels[row, column].Foreground = piece.Color == PieceColor.White
                    ? WhitePieceBrush
                    : BlackPieceBrush;
                _pieceLabels[row, column].Effect = piece.Color == PieceColor.White
                    ? new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = Color.FromRgb(32, 48, 39),
                        BlurRadius = 1.5,
                        ShadowDepth = 0,
                        Opacity = 0.55
                    }
                    : null;
            }
        }

        RefreshAnnotations();
    }

    private void RefreshAnnotations()
    {
        AnnotationCanvas.Children.Clear();
        foreach (int square in _redSquareAnnotations)
        {
            Rectangle marker = new()
            {
                Width = 64,
                Height = 64,
                RadiusX = 4,
                RadiusY = 4,
                Fill = new SolidColorBrush(Color.FromArgb(115, 226, 52, 57))
            };
            Canvas.SetLeft(marker, square % 8 * 64);
            Canvas.SetTop(marker, (7 - square / 8) * 64);
            AnnotationCanvas.Children.Add(marker);
        }

        foreach ((int source, int target) in _arrowAnnotations)
        {
            Point start = SquareCenter(source);
            Point end = SquareCenter(target);
            int fileDistance = Math.Abs(target % 8 - source % 8);
            int rankDistance = Math.Abs(target / 8 - source / 8);
            bool isKnightMove = (fileDistance == 1 && rankDistance == 2)
                || (fileDistance == 2 && rankDistance == 1);
            Point bend = fileDistance == 2
                ? new Point(end.X, start.Y)
                : new Point(start.X, end.Y);
            Vector finalDirection = end - (isKnightMove ? bend : start);
            finalDirection.Normalize();
            Point lineEnd = end - finalDirection * 17;
            Vector perpendicular = new(-finalDirection.Y, finalDirection.X);
            Point arrowBase = end - finalDirection * 24;
            Polygon head = new()
            {
                Fill = new SolidColorBrush(Color.FromRgb(42, 158, 96)),
                Points = new PointCollection
                {
                    end,
                    arrowBase + perpendicular * 9,
                    arrowBase - perpendicular * 9
                }
            };
            Polyline arrowLine = new()
            {
                Points = isKnightMove
                    ? new PointCollection { start, bend, lineEnd }
                    : new PointCollection { start, lineEnd },
                Stroke = new SolidColorBrush(Color.FromArgb(220, 42, 158, 96)),
                StrokeThickness = 8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            AnnotationCanvas.Children.Add(arrowLine);
            AnnotationCanvas.Children.Add(head);
        }
    }

    private static int GetSquareIndexAt(Point point)
    {
        int file = Math.Clamp((int)(point.X / 64), 0, 7);
        int displayedRank = Math.Clamp((int)(point.Y / 64), 0, 7);
        return (7 - displayedRank) * 8 + file;
    }

    private static Point SquareCenter(int squareIndex)
    {
        return new Point((squareIndex % 8 + 0.5) * 64, (7 - squareIndex / 8 + 0.5) * 64);
    }

    private void RefreshSidebar()
    {
        WhiteClockText.Text = FormatClock(_clock.GetRemaining(PieceColor.White));
        BlackClockText.Text = FormatClock(_clock.GetRemaining(PieceColor.Black));
        CompactWhiteClockText.Text = WhiteClockText.Text;
        CompactBlackClockText.Text = BlackClockText.Text;
        WhiteClockBorder.BorderBrush = _clock.ActiveColor == PieceColor.White ? SelectedSquareBrush : LightSquareBrush;
        BlackClockBorder.BorderBrush = _clock.ActiveColor == PieceColor.Black ? SelectedSquareBrush : DarkSquareBrush;
        CompactWhiteClockBorder.BorderBrush = _clock.ActiveColor == PieceColor.White ? SelectedSquareBrush : LightSquareBrush;
        CompactBlackClockBorder.BorderBrush = _clock.ActiveColor == PieceColor.Black ? SelectedSquareBrush : DarkSquareBrush;

        if (_isReviewMode)
        {
            StatusText.Text = $"Revisione · {_reviewWhite} - {_reviewBlack} · {_reviewResult}";
        }
        else if (_engineError is not null)
        {
            StatusText.Text = _engineError;
        }
        else if (_engineThinking)
        {
            StatusText.Text = "Stockfish sta pensando...";
        }
        else if (!_gameStarted && !_isReviewMode)
        {
            StatusText.Text = "Pronto. Premi Inizia partita.";
        }
        else if (_flaggedColor is int flaggedColor)
        {
            StatusText.Text = flaggedColor == 0 ? "Tempo scaduto. Vince il Nero." : "Tempo scaduto. Vince il Bianco.";
        }
        else if (_match.IsFinished)
        {
            StatusText.Text = _match.Outcome.Result switch
            {
                GameResult.WhiteWin => "Scacco matto. Vince il Bianco.",
                GameResult.BlackWin => "Scacco matto. Vince il Nero.",
                _ => "Partita patta."
            };
        }
        else if (_match.IsInCheck)
        {
            StatusText.Text = _match.CurrentColor == PieceColor.White ? "Scacco al Re bianco" : "Scacco al Re nero";
        }
        else
        {
            StatusText.Text = _match.CurrentColor == PieceColor.White ? "Muove il Bianco" : "Muove il Nero";
        }

        int minimumUndoMoves = IsEngineMode ? 2 : 1;
        UndoButton.IsEnabled = !_isReviewMode && _match.MoveCount >= minimumUndoMoves && !_engineThinking;
        NewGameButton.IsEnabled = !_engineThinking;
        ModeComboBox.IsEnabled = !_engineThinking && !_isReviewMode;
        PlayerColorComboBox.IsEnabled = !_engineThinking && !_isReviewMode;
        EloSlider.IsEnabled = !_engineThinking && !_isReviewMode;
        SaveGameButton.IsEnabled = !_isReviewMode && !_engineThinking && _match.MoveCount > 0 && !_currentGameSaved;
        ImportPgnButton.IsEnabled = !_engineThinking;
        HistoryButton.IsEnabled = !_engineThinking;
        PreviousPlyButton.IsEnabled = _isReviewMode && _reviewPly > 0;
        NextPlyButton.IsEnabled = _isReviewMode && _reviewPly < _reviewMoves.Count;
        StartGameButton.Visibility = !_gameStarted && !_isReviewMode ? Visibility.Visible : Visibility.Collapsed;
        StartGameButton.IsEnabled = !_engineThinking;
        CompactStartOverlay.Visibility = _isCompact && !_gameStarted && !_isReviewMode
            ? Visibility.Visible
            : Visibility.Collapsed;
        CompactStartButton.IsEnabled = !_engineThinking;
        ThemeButton.IsEnabled = !_engineThinking;
        RefreshMoveList();
    }

    private void RefreshEngineSettings()
    {
        EngineSettingsPanel.Visibility = IsEngineMode ? Visibility.Visible : Visibility.Collapsed;
        EloValueText.Text = FormatStrength((int)Math.Round(EloSlider.Value));
    }

    private void CompactModeButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleCompactMode();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _isCompact)
        {
            ToggleCompactMode();
            e.Handled = true;
        }
    }

    private void Window_Activated(object? sender, EventArgs e)
    {
        if (_interfaceReady)
        {
            ApplyCompactTopmost();
        }
    }

    private void ToggleCompactMode()
    {
        _isCompact = !_isCompact;
        if (_isCompact)
        {
            _expandedWidth = Width;
            _expandedHeight = Height;
            _expandedWindowState = WindowState;
            WindowState = WindowState.Normal;
            MainLayoutGrid.Children.Remove(BoardBorder);
            CompactBoardHost.Child = BoardBorder;
            EvaluationColumn.Width = new GridLength(0);
            MainLayoutGrid.Visibility = Visibility.Collapsed;
            CompactPanel.Visibility = Visibility.Visible;
            MinWidth = 230;
            MinHeight = 280;
            Width = 250;
            Height = 300;
            Topmost = true;
            Activate();
            RestoreWindowButton.Focus();
        }
        else
        {
            CompactBoardHost.Child = null;
            MainLayoutGrid.Children.Add(BoardBorder);
            Grid.SetRow(BoardBorder, 1);
            Grid.SetColumn(BoardBorder, 0);
            EvaluationColumn.Width = new GridLength(24);
            CompactPanel.Visibility = Visibility.Collapsed;
            MainLayoutGrid.Visibility = Visibility.Visible;
            MinWidth = 790;
            MinHeight = 650;
            Width = Math.Max(_expandedWidth, MinWidth);
            Height = Math.Max(_expandedHeight, MinHeight);
            WindowState = _expandedWindowState;
            Topmost = false;
        }

        RefreshSidebar();
        Activate();
        ApplyCompactTopmost();
    }

    private void ApplyCompactTopmost()
    {
        Topmost = _isCompact;
        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            IntPtr insertAfter = _isCompact ? HwndTopmost : HwndNotTopmost;
            SetWindowPos(handle, insertAfter, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        }
    }

    private bool IsCaptureMove(int sourceIndex, int targetIndex)
    {
        ChessPiece movingPiece = _match.GetPieceAt(sourceIndex);
        return !_match.GetPieceAt(targetIndex).IsEmpty
            || (movingPiece.Value == PieceValue.Pawn && sourceIndex % 8 != targetIndex % 8);
    }

    private void PlayMoveSound(bool wasCapture)
    {
        if (_match.IsFinished && _match.Outcome.Reason == FinishReason.Checkmate)
        {
            System.Media.SystemSounds.Hand.Play();
        }
        else if (_match.IsInCheck)
        {
            System.Media.SystemSounds.Exclamation.Play();
        }
        else if (wasCapture)
        {
            System.Media.SystemSounds.Asterisk.Play();
        }
        else
        {
            System.Media.SystemSounds.Beep.Play();
        }
    }

    private void UpdateEvaluationBar()
    {
        double whiteShare = 0.5;
        if (_positionMateIn is int mate)
        {
            whiteShare = mate > 0 ? 0.97 : 0.03;
            PositionScoreText.Text = $"M{(mate > 0 ? "+" : string.Empty)}{mate}";
        }
        else if (_positionScoreCentipawns is int score)
        {
            int boundedScore = Math.Clamp(score, -1200, 1200);
            whiteShare = 1 / (1 + Math.Pow(10, -boundedScore / 400.0));
            PositionScoreText.Text = $"{score / 100.0:+0.0;-0.0;0.0}";
        }
        else
        {
            PositionScoreText.Text = "-";
        }

        whiteShare = Math.Clamp(whiteShare, 0.03, 0.97);
        BlackEvaluationRow.Height = new GridLength(1 - whiteShare, GridUnitType.Star);
        WhiteEvaluationRow.Height = new GridLength(whiteShare, GridUnitType.Star);
        PositionScoreText.ToolTip = "Valutazione Stockfish dal punto di vista del Bianco";
    }

    private static int SkillLevelForElo(int elo)
    {
        return (int)Math.Round((elo - StockfishEngine.MinimumElo) * 20.0
            / (StockfishEngine.MaximumElo - StockfishEngine.MinimumElo));
    }

    private static string FormatStrength(int elo)
    {
        return elo == StockfishEngine.MinimumElo ? "Minimo · Skill 0" : $"{elo} Elo";
    }

    private void RefreshMoveList()
    {
        MovesPanel.Children.Clear();
        if (_match.UciMoves.Count == 0)
        {
            MovesPanel.Children.Add(new TextBlock
            {
                Text = "Nessuna mossa",
                FontSize = 12,
                Foreground = MutedTextBrush,
                Margin = new Thickness(0, 4, 0, 0)
            });
            return;
        }

        for (int index = 0; index < _match.UciMoves.Count; index += 2)
        {
            string whiteMove = FormatMove(_match.UciMoves[index]);
            string blackMove = index + 1 < _match.UciMoves.Count ? FormatMove(_match.UciMoves[index + 1]) : string.Empty;
            MovesPanel.Children.Add(new TextBlock
            {
                Text = $"{index / 2 + 1,2}.  {whiteMove,-8} {blackMove}",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = WindowForegroundBrush,
                Margin = new Thickness(0, 3, 0, 3)
            });
        }
    }

    private static string PieceGlyph(ChessPiece piece)
    {
        return (piece.Color, piece.Value) switch
        {
            (PieceColor.White, PieceValue.King) => "♔",
            (PieceColor.White, PieceValue.Queen) => "♕",
            (PieceColor.White, PieceValue.Rook) => "♖",
            (PieceColor.White, PieceValue.Bishop) => "♗",
            (PieceColor.White, PieceValue.Knight) => "♘",
            (PieceColor.White, PieceValue.Pawn) => "♙",
            (PieceColor.Black, PieceValue.King) => "♚",
            (PieceColor.Black, PieceValue.Queen) => "♛",
            (PieceColor.Black, PieceValue.Rook) => "♜",
            (PieceColor.Black, PieceValue.Bishop) => "♝",
            (PieceColor.Black, PieceValue.Knight) => "♞",
            (PieceColor.Black, PieceValue.Pawn) => "♟",
            _ => string.Empty
        };
    }

    private static string FormatClock(TimeSpan remaining)
    {
        int totalSeconds = (int)Math.Ceiling(remaining.TotalSeconds);
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    private static string FormatMove(string uciMove)
    {
        return uciMove.Length >= 4 ? $"{uciMove[..2]}-{uciMove.Substring(2, 2)}" : uciMove;
    }

    private static string SquareName(int squareIndex)
    {
        return $"{(char)('a' + squareIndex % 8)}{squareIndex / 8 + 1}";
    }

    private static int ParseSquareIndex(string squareName)
    {
        return (squareName[1] - '1') * 8 + squareName[0] - 'a';
    }

    private async void Window_Closed(object? sender, EventArgs e)
    {
        _isClosing = true;
        SaveCurrentGame(showFeedback: false);
        _reviewPrompt.FlushUsage();
        _uiTimer.Stop();
        _shutdownToken.Cancel();
        if (_stockfish is not null)
        {
            await _stockfish.DisposeAsync();
        }

        _shutdownToken.Dispose();
    }
}