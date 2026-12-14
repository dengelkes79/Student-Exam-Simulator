using Alternet.UI;
using System;
using System.IO;

namespace Student_Exam_Simulator;

internal static class Program
{
    [STAThread]
    public static int Main()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception error) Log(error);
        };
        try
        {
            using var installerMutex = OperatingSystem.IsWindows()
                ? new System.Threading.Mutex(false, "StudentExamSimulator.Running")
                : null;
            using var application = new Application();
            App.SetUnhandledExceptionModes(UnhandledExceptionMode.CatchWithDialog);
            if (OperatingSystem.IsWindows())
                WebBrowser.IsEdgeBackendEnabled = true;
            WebBrowser.SetLatestBackend();
            using var window = new MainWindow();
            application.Run(window);
            return 0;
        }
        catch (Exception error)
        {
            Log(error);
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    internal static void Log(Exception error)
    {
        try
        {
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CertExamStudio", "Student");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "errors.log"), $"{DateTimeOffset.UtcNow:O} {error}\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

