using System.Windows;

namespace PortableChess;

public enum ReviewPromptChoice
{
    Later,
    Review,
    Never
}

public partial class ReviewPromptWindow : Window
{
    public ReviewPromptWindow()
    {
        InitializeComponent();
    }

    public ReviewPromptChoice Choice { get; private set; } = ReviewPromptChoice.Later;

    private void ReviewButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = ReviewPromptChoice.Review;
        Close();
    }

    private void LaterButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = ReviewPromptChoice.Later;
        Close();
    }

    private void NeverButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = ReviewPromptChoice.Never;
        Close();
    }
}
