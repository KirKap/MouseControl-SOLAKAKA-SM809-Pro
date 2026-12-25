using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Text;

[assembly:AssemblyTitle("Настройка мыши")]
[assembly:AssemblyProduct("SM809 Pro Control")]
[assembly:AssemblyDescription("Локальные профили SM809 Pro")]
[assembly:AssemblyVersion("1.5.2.0")]
public static class Program
{
    internal static string Title
    {
        get {
            return L.T("Настройка мыши");
        }
    }
    internal static Settings Read()
    {
        if (!File.Exists(Store.FileName))
            return new Settings();
        try
        {
            return Store.Load<Settings>(Store.FileName);
        }
        catch
        {
            string damaged = Store.FileName + ".invalid-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            var copy = Store.FileName + ".bak";
            Settings data;
            try
            {
                data = Store.Load<Settings>(copy);
            }
            catch
            {
                data = new Settings();
            }
            L.English = data.English;
            File.Move(Store.FileName, damaged);
            MessageBox.Show(L.T("Файл настроек повреждён. Он сохранён отдельно в ") + damaged +
                                L.T(".\nПроверьте восстановленные профили перед записью в мышь."),
                            L.T("Настройка мыши"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return data;
        }
    }
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            bool login = args.Contains(StartupRegistration.Argument);
            bool first;
            string key;
            using (var hash = System.Security.Cryptography.SHA256.Create()) key =
                Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(Store.Dir.ToUpperInvariant())))
                    .Replace('/', '_');
            using (var wake =
                       new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\SM809-wake-" + key, out first))
            {
                if (!first)
                {
                    if (!login)
                        wake.Set();
                    return 0;
                }
                var app = new Application();
                var settings = Read();
                var window = new Editor(settings);
                app.MainWindow = window;
                if (args.Contains("--demo"))
                    window.Loaded += (s, e) => window.ShowTurn();
                app.Startup += (s, e) => window.Start(login);
                app.SessionEnding += (s, e) => window.EndSession();
                var listener = ThreadPool.RegisterWaitForSingleObject(wake,
                                                                      (s, timeout) =>
                                                                      {
                                                                          if (!app.Dispatcher.HasShutdownStarted)
                                                                              app.Dispatcher.BeginInvoke(
                                                                                  new Action(window.Restore));
                                                                      },
                                                                      null, Timeout.Infinite, false);
                try
                {
                    return app.Run();
                }
                finally
                {
                    listener.Unregister(null);
                }
            }
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message + L.T("\n\nПапка настроек\n") + Store.Dir,
                            L.T("Не удалось запустить настройку мыши"), MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }
    }
}
internal partial class Editor
{
    TrayIcon tray;
    bool exiting, sessionEnding;

    internal void Start(bool login)
    {
        tray = new TrayIcon(this, TrayCommand, CanAct);
        bool ready = tray.Ensure();
        if (!Save() || !login || !cfg.StartInTray || !ready)
            Show();
    }

    internal void EndSession()
    {
        sessionEnding = true;
        RememberPlacement();
        Save();
    }
    bool CanAct() { return !closed && !busy && IsEnabled && !OwnedWindows.Cast<Window>().Any(w => w.IsVisible); }
    internal void Restore()
    {
        if (closed)
            return;
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            WindowState = lastMaximized ? WindowState.Maximized : WindowState.Normal;
        var dialog = OwnedWindows.Cast<Window>().LastOrDefault(w => w.IsVisible);
        (dialog ?? this).Activate();
    }
    void TrayCommand(TrayIcon.Command action)
    {
        if (closed)
            return;
        if (action == TrayIcon.Command.Exit && CanAct())
        {
            exiting = true;
            try
            {
                Close();
            }
            finally
            {
                exiting = false;
            }
            return;
        }
        if (action == TrayIcon.Command.Preferences && CanAct())
            Go(SettingsTab);
        Restore();
    }
    void OnEditorClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (busy && !sessionEnding)
        {
            e.Cancel = true;
            return;
        }
        if (recording)
            StopRecord();
        if (sessionEnding)
            return;
        RememberPlacement();
        bool saved = Save();
        if (!exiting && cfg.CloseToTray && tray != null)
        {
            e.Cancel = true;
            if (!tray.Ensure())
            {
                Error(L.T("Значок в трее недоступен. Чтобы завершить работу, отключите сворачивание в настройках."));
                return;
            }
            if (frame != null)
                frame(1);
            Hide();
            return;
        }
        if (!saved &&
            !Confirm(L.T("Не удалось записать Config рядом с программой. Закрыть с потерей последних изменений?")))
            e.Cancel = true;
    }
}
