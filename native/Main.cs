using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Markup;
using Path = System.IO.Path;
using Shape = System.Windows.Shapes.Path;
using Color = System.Windows.Media.Color;
using Microsoft.Win32;

internal partial class Editor : Window
{

    readonly Grid root = new Grid();
    readonly bool test;
    int tab, selected, group, category, macroIndex, stepIndex = -1;
    string saveMessage;
    TextBlock saveText;
    bool busy, checking, loading;
    Func<string> firmwareStatus;
    bool? checkedFull;
    readonly Protocol protocol = new Protocol();
    DispatcherTimer timer;
    public Editor(Settings data, bool preview = false)
    {
        test = preview;
        startup = StartupRegistration.ForProgram(preview);
        cfg = data;
        L.English = cfg.English;
        saveMessage = L.T("Сохранено на диске");
        cfg.Sync();
        prior = Store.Copy(P);
        category = CategoryOf(P.Assignment(0));
        Title = Program.Title;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 15;
        InitializePlacement();
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        root.Focusable = true;
        Content = new Workspace(root);
        SourceInitialized += (s, e) => DarkTitle(this);
        InitFeedback();
        PreviewKeyDown += KeyPressed;
        PreviewKeyUp += KeyReleased;
        PreviewMouseUp += FinishRecordedClick;
        Deactivated += (s, e) =>
        {
            if (recording)
                StopRecord();
            if (listening)
            {
                listening = false;
                Draw();
            }
        };
        Closing += OnEditorClosing;
        Closed += (s, e) =>
        {
            closed = true;
            if (tray != null)
                tray.Dispose();
            CancelTurn();
            if (timer != null)
                timer.Stop();
            foreach (var link in links)
                link.Dispose();
        };
        Draw();
        if (!test)
        {
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (s, e) => Poll();
            IsVisibleChanged += (s, e) =>
            {
                if (IsVisible && !closed)
                {
                    timer.Start();
                    Poll();
                }
                else
                    timer.Stop();
            };
        }
    }
    bool Save(bool hardwareEdit = false)
    {
        if (test)
            return true;
        try
        {
            Store.Save(Store.FileName, cfg, true);
            saveMessage = L.T("Сохранено на диске");
            if (saveText != null)
            {
                saveText.Text = saveMessage;
                saveText.Foreground = muted;
            }
            var changed = hardwareEdit ? Protocol.Changes(prior, P) : 0;
            prior = Store.Copy(P);
            if (changed != 0 && !sessionEnding)
            {
                if (CanWrite && device.Full == P.Full && !busy)
                    Apply(false, changed);
                else
                    saveText.Text = saveMessage = L.Pick("Только на диске • нет связи с нужной ревизией", "Local only • matching mouse unavailable");
            }
            return true;
        }
        catch (Exception ex)
        {
            if (sessionEnding)
                return false;
            if (saveMessage != L.T("Ошибка записи"))
                Error(L.T("Не удалось записать настройки в ") + Store.FileName + "\n\n" + ex.Message +
                      L.T("\nПереместите программу в папку с правами записи."));
            saveMessage = L.T("Ошибка записи");
            if (saveText != null)
            {
                saveText.Text = saveMessage;
                saveText.Foreground = danger;
            }
            return false;
        }
    }
    void Update()
    {
        cfg.Sync();
        Save(true);
        Draw();
    }
    static T Put<T>(Panel target, T item, double left, double top)
        where T : FrameworkElement
    {
        if (target is Canvas)
        {
            Canvas.SetLeft(item, left);
            Canvas.SetTop(item, top);
        }
        else
        {
            item.HorizontalAlignment = HorizontalAlignment.Left;
            item.VerticalAlignment = VerticalAlignment.Top;
            item.Margin = new Thickness(left, top, 0, 0);
        }
        target.Children.Add(item);
        return item;
    }
    void Go(int index)
    {
        leftUnlocked = false;
        choosingPanel = false;
        if (recording)
            StopRecord();
        listening = false;
        tab = index;
        Draw();
    }
    void Switch(int index)
    {
        leftUnlocked = false;
        choosingPanel = false;
        if (recording)
            StopRecord();
        cfg.Active = index;
        selected = group = 0;
        category = CategoryOf(P.Assignment(0));
        listening = false;
        Update();
    }
    void Draw()
    {
        CancelTurn();
        pressLayers.Clear();
        pressPins = null;
        SyncFeedback();
        lastConnection = ConnectionSignature();
        Palette();
        root.Children.Clear();
        root.Background = bg;
        var header = new Grid { Height = 78, Background = surface, VerticalAlignment = VerticalAlignment.Top,
                                Name = "Header" };
        root.Children.Add(header);
        var tools = Row();
        tools.Children.Add(ConnectionBadge());
        tools.Children.Add(Gap(Size(new Border { Background = line }, 1, 24), 11, 7, 10, 7));
        tools.Children.Add(Glyph(cfg.Dark ? "\uE706" : "\uE708", cfg.Dark ? L.T("Светлая тема") : L.T("Тёмная тема"),
                                 () =>
                                 {
                                     cfg.Dark = !cfg.Dark;
                                     Update();
                                 }));
        var pick = Btn(Row(AccentDot(), Gap(Icon("\uE70D", muted, 11), 8)), PickAccent, "flat");
        pick.ToolTip = L.T("Цвет интерфейса") + "  ·  " + ColorDescription(cfg.Accent);
        System.Windows.Automation.AutomationProperties.SetName(pick, pick.ToolTip.ToString());
        tools.Children.Add(pick);
        var toolbar = new DockPanel { Margin = new Thickness(22, 0, 27, 0) };
        DockPanel.SetDock(tools, Dock.Right);
        tools.VerticalAlignment = VerticalAlignment.Center;
        toolbar.Children.Add(tools);
        header.Children.Add(toolbar);
        string[] nav = { L.T("Кнопки"),  L.T("DPI и сенсор"), L.T("Подсветка"), L.T("Макросы"),
                         L.T("Профили"), L.T("Устройство"),   L.T("Настройки") };
        string[] glyphs = { "\uE962", "\uE9D9", "\uE793", "\uE765", "\uE8B7", "\uE7F4", "\uE713" };
        var tabs = Row();
        for (int j = 0; j < nav.Length; j++)
        {
            int k = j;
            bool active = tab == k;
            var color = active ? signal : muted;
            var button = Btn(Row(Gap(Icon(glyphs[j], color, 17), 0, 0, 8), Text(nav[j], 15, color, true)),
                             () => Go(k), "flat", 48);
            button.Padding = new Thickness(9, 0, 9, 0);
            tabs.Children.Add(Gap(
                Stack(button, Size(new Border { Background = active ? signal : clear }, double.NaN, 2)), 0, 0, 4));
        }
        header.Children.Add(
            Gap(new Border { Background = line, Height = 1, VerticalAlignment = VerticalAlignment.Bottom }, 30, 0, 30,
                1));
        var navBox = new Viewbox { Child = tabs, StretchDirection = StretchDirection.DownOnly, Height = 50,
                                   HorizontalAlignment = HorizontalAlignment.Left };
        toolbar.Children.Add(Gap(navBox, 0, 4, 15));
        var body = new Grid { Margin = new Thickness(30, 94, 30, 104), Name = "Page" };
        root.Children.Add(body);
        switch (tab)
        {
        case 0:
            if (choosingPanel)
                PanelScene(body);
            else
                ButtonsPage(body);
            break;
        case 1:
            SensorPage(body);
            break;
        case 2:
            LightingPage(body);
            break;
        case 3:
            MacroPage(body);
            break;
        case 4:
            ProfilesPage(body);
            break;
        case 5:
            DevicePage(body);
            break;
        case SettingsTab:
            SettingsPage(body);
            break;
        }
        var footer = new Grid { Height = 82, Background = surface, VerticalAlignment = VerticalAlignment.Bottom,
                                Name = "Footer" };
        root.Children.Add(footer);
        footer.Children.Add(new Border { Background = line, Height = 1, VerticalAlignment = VerticalAlignment.Top });
        var profile = Btn(Row(Gap(Icon("\uE8B7", signal, 17), 0, 0, 11),
                              Size(Text(P.DisplayName, 15, ink, true), 164), Icon("\uE70D", muted, 12)),
                          ChooseProfile, "edge", 42);
        profile.ToolTip = L.T("Сменить профиль");
        Put(footer, profile, 30, 20);
        Put(footer, Glyph("\uE710", L.T("Новый профиль"), NewProfile), 277, 22);
        Put(footer, Size(new Border { Background = line }, 1, 26), 335, 28);
        Put(footer, Text(P.Dpi[P.Level] + " DPI", 14, ink, true), 357, 31);
        Put(footer, Text(P.Hz + L.T(" Гц"), 14, muted), 458, 31);
        saveText = Size(Text(saveMessage, 14, saveMessage == L.T("Ошибка записи") ? danger : muted), 323);
        saveText.TextAlignment = TextAlignment.Right;
        var autosave = Text(L.Pick("Автозапись", "Auto-save"), 14, signal, true);
        saveText.Width = 405;
        var actions = Row(saveText, Gap(autosave, 20));
        saveText.ToolTip = L.Pick("Изменения записываются автоматически. Назначение кнопки заменяет всю таблицу кнопок и связанные макросы.",
            "Changes are applied automatically. Assigning a button replaces the whole button map and bound macros.");
        autosave.ToolTip = saveText.ToolTip;
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        actions.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(Gap(actions, 0, 0, 30));
        root.IsEnabled = !busy;
        if (recording || listening)
            root.Focus();
        RefreshMotion();
    }
    Profile prior;
    async void Apply(bool reset, Part parts = 0)
    {
        if (recording)
            StopRecord();
        if (!CanWrite || P.Full != device.Full)
        {
            Go(5);
            return;
        }
        if (reset && !Save())
            return;
        try
        {
            var confirmed = activeLink;
            var bridge = confirmed.Client;
            if (reset)
            {
                if (!Confirm(
                        L.T("Сбросить встроенные настройки мыши (") + device.Transport +
                        L.T(")? Текущие назначения в памяти устройства будут потеряны. Файлы на диске останутся.")))
                    return;
            }
            var packets = reset ? protocol.Reset() : protocol.Build(P, parts);
            var target = VerifyConnection(confirmed, bridge);
            var current = Store.Copy(P);
            busy = true;
            root.IsEnabled = false;
            saveText.Text = L.T("Подготовка записи…");
            await Task.Run(
                () => Protocol.Transmit(
                    target, current, packets, bridge.Send,
                    (i, n) => Dispatcher.Invoke(() =>
                                                { saveText.Text = L.T("Записано пакетов  ") + i + " / " + n; }),
                    refresh: bridge.FreshStatus));
            saveMessage = reset ? L.T("Мышь сброшена") : L.T("Мышь подтвердила запись");
            if (!reset && target.Full && parts.HasFlag(Part.Light))
            {
                await confirmed.Refresh();
                saveMessage = current.Mode == 15
                    ? L.Pick("Режим принят. Цвет RGB не проверен.", "Mode received. RGB color not verified.")
                    : L.Pick("Мышь сообщает «", "Mouse reports “") + L.T(Catalog.Lighting[current.Mode]) +
                      L.Pick("»", "”");
            }
        }
        catch (Exception ex)
        {
            saveMessage = L.T("Запись не завершена");
            Error(ex.Message + (busy ? L.T("\nЗапись остановлена. Часть настроек могла измениться.") : ""));
        }
        finally
        {
            busy = false;
            Draw();
        }
    }
}
