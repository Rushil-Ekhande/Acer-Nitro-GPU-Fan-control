using System.Windows;
using System.Windows.Threading;

namespace NitroFanControl.App;

public partial class App : Application
{
	protected override void OnStartup(StartupEventArgs e)
	{
		DispatcherUnhandledException += OnDispatcherUnhandledException;
		AppDomain.CurrentDomain.UnhandledException += OnCurrentDomainUnhandledException;
		base.OnStartup(e);
	}

	protected override void OnExit(ExitEventArgs e)
	{
		if (Current.MainWindow is MainWindow window)
		{
			window.Dispose();
		}

		base.OnExit(e);
	}

	private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		if (Current.MainWindow is MainWindow window)
		{
			window.TryEmergencyRollback("Unhandled UI exception");
		}
	}

	private void OnCurrentDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
	{
		if (Current.MainWindow is MainWindow window)
		{
			window.TryEmergencyRollback("Unhandled process exception");
		}
	}
}

