using System;
using System.IO;
using Microsoft.Win32;

// The Windows entry belongs to this installation, while the display mode
// travels with Config. Opening or copying a config never enables startup.
internal sealed class StartupRegistration
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "SM809 Pro Control";
    internal const string Argument = "--autostart";
    readonly string command;
    readonly Func<string> read;
    readonly Action<string> write;

    internal StartupRegistration(string path, Func<string> read, Action<string> write)
    {
        command = "\"" + path + "\" " + Argument;
        this.read = read;
        this.write = write;
    }

    internal static StartupRegistration ForProgram(bool preview)
    {
        string path = System.Reflection.Assembly.GetExecutingAssembly().Location;
        if (preview)
        {
            string value = null;
            return new StartupRegistration(path, () => value, x => value = x);
        }
        return new StartupRegistration(
            path,
            () =>
            {
                using (var key = Registry.CurrentUser.OpenSubKey(Run))
                {
                    var entry = key == null
                                    ? null
                                    : key.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    return entry == null ? null : entry as string ?? "";
                }
            },
            value =>
            {
                using (var key = Registry.CurrentUser.CreateSubKey(Run))
                {
                    if (value == null)
                        key.DeleteValue(Name, false);
                    else
                        key.SetValue(Name, value, RegistryValueKind.String);
                }
            });
    }

    internal bool Enabled()
    {
        string current = read();
        if (current == null)
            return false;
        if (!string.Equals(current, command, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                L.T("Запись автозапуска занята другой копией. Отключите её перед переносом программы."));
        return true;
    }

    internal void Set(bool enabled)
    {
        if (Enabled() == enabled)
            return;
        if (enabled && command.Length > 260)
            throw new InvalidOperationException(
                L.T("Для автозапуска переместите программу в папку с более коротким путём."));
        write(enabled ? command : null);
        if (Enabled() != enabled)
            throw new IOException(L.T("Windows не сохранила изменение автозапуска."));
    }
}
