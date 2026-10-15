using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace PortableChess;

public partial class App : Application
{
	protected override void OnStartup(StartupEventArgs e)
	{
		TraceStartup("OnStartup entered");
		base.OnStartup(e);
		TraceStartup("base.OnStartup completed");
		DispatcherUnhandledException += OnDispatcherUnhandledException;

		try
		{
			MainWindow = new MainWindow();
			TraceStartup("MainWindow constructed");
			MainWindow.Show();
			TraceStartup($"MainWindow.Show completed; visible={MainWindow.IsVisible}; handle={new WindowInteropHelper(MainWindow).Handle}");
			MainWindow.Activate();
			TraceStartup("MainWindow.Activate completed");
		}
		catch (Exception exception)
		{
			LogStartupFailure(exception);
			MessageBox.Show(
				$"Portable Chess non è riuscito ad aprirsi.\n\n{exception.Message}\n\nLog: {GetLogPath()}",
				"Errore di avvio",
				MessageBoxButton.OK,
				MessageBoxImage.Error);
			Shutdown(1);
		}
	}

	private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		LogStartupFailure(e.Exception);
		MessageBox.Show(
			$"Si è verificato un errore nell'app.\n\n{e.Exception.Message}\n\nLog: {GetLogPath()}",
			"Errore Portable Chess",
			MessageBoxButton.OK,
			MessageBoxImage.Error);
		e.Handled = true;
	}

	private static void LogStartupFailure(Exception exception)
	{
		TraceStartup(exception.ToString());
	}

	private static void TraceStartup(string message)
	{
		try
		{
			string logPath = GetLogPath();
			Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
			File.AppendAllText(logPath, $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
		}
		catch
		{
		}
	}

	private static string GetLogPath()
	{
		return Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"PortableChess",
			"startup.log");
	}
}

