using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;

internal partial class Editor
{
    const int SettingsTab = 6;
    readonly StartupRegistration startup;

    Ellipse AccentDot()
    {
        return new Ellipse { Width = 18, Height = 18, Stroke = SwatchBorder(Hex(cfg.Accent)), StrokeThickness = 1, Fill = accent };
    }
    void SetAccent(string value)
    {
        cfg.Accent = value;
        Update();
    }
    void PickAccent() { PickColor(cfg.Accent, SetAccent); }
    void SetLanguage(bool english)
    {
        if (cfg.English == english)
            return;
        cfg.English = L.English = english;
        Title = Program.Title;
        saveMessage = L.T("Сохранено на диске");
        if (tray != null)
            tray.Ensure();
        Update();
    }

    FrameworkElement Options(string icon1, string text1, string icon2, string text2, bool second, Action<bool> set)
    {
        var row = new UniformGrid { Rows = 1 };
        row.Children.Add(WithIcon(icon1, text1, () => set(false), second ? "flat" : "sel"));
        row.Children.Add(WithIcon(icon2, text2, () => set(true), second ? "sel" : "flat"));
        return Box(row, bg, 3, 9);
    }

    FrameworkElement AccentChoices()
    {
        var swatches = Row();
        foreach (string color in new[] { "#67EDAC", "#4ADADB", "#659BFF", "#B499FF", "#F891CC", "#FF5252",
                                         "#FFB457" })
        {
            var swatch = new Ellipse { Width = 22, Height = 22, Fill = B(color) };
            var ring = Box(swatch, clear, 3, 17, color == cfg.Accent ? signal : clear);
            var button = Size(Btn(ring, () => SetAccent(color), "flat"), 40);
            button.Padding = new Thickness(0);
            button.ToolTip = ColorDescription(color);
            System.Windows.Automation.AutomationProperties.SetName(button, button.ToolTip.ToString());
            swatches.Children.Add(button);
        }
        var custom = Btn(Row(AccentDot(), Gap(Text(cfg.Accent, 14, ink, true), 10, 0, 14), Icon("\uE70D", muted, 12)),
                         PickAccent, "edge");
        custom.ToolTip = L.T("Выбрать свой цвет") + "  ·  " + ColorDescription(cfg.Accent);
        System.Windows.Automation.AutomationProperties.SetName(custom, custom.ToolTip.ToString());
        return Pair(swatches, custom);
    }

    void SettingsPage(Grid target)
    {
        bool enabled = false;
        string issue = null;
        try
        {
            enabled = startup.Enabled();
        }
        catch (Exception ex)
        {
            issue = ex.Message;
        }
        var auto = Toggle(L.T("Запускать вместе с Windows"), enabled,
                          value =>
                          {
                              try
                              {
                                  startup.Set(value);
                              }
                              catch (Exception ex)
                              {
                                  Error(L.T("Не удалось изменить автозапуск.\n\n") + ex.Message);
                              }
                              Draw();
                          },
                          L.T("Только для текущего пользователя"));
        auto.IsEnabled = issue == null;
        var launch = Options("\uE737", L.T("Открыть окно"), "\uE971", L.T("В трей"), cfg.StartInTray,
                             value =>
                             {
                                 cfg.StartInTray = value;
                                 Update();
                             });
        var close = Toggle(L.T("Сворачивать в трей при закрытии"), cfg.CloseToTray,
                           value =>
                           {
                               cfg.CloseToTray = value;
                               Update();
                           },
                           cfg.CloseToTray ? L.T("Крестик скроет окно, программа продолжит работать.")
                                           : L.T("Крестик завершит работу программы."));
        var symbol = new Image { Source = TrayIcon.Artwork(((System.Windows.Media.SolidColorBrush)ink).Color),
                                 Width = 30, Height = 30, ToolTip = Program.Title };
        var hint = Note(L.T("Двойной щелчок по значку в трее открывает окно. Правый щелчок открывает меню с пунктом «Выход»."));
        var trayHint = Box(Pair(hint, Gap(symbol, 12, 0, 7)), layer, 6);
        var left = Form(
            Text(L.T("Запуск и закрытие"), 21, ink, true), Gap(auto, 0, 12),
            Gap(Text(L.T("При автозапуске"), 15, ink, true), 0, 12, 0, 8), launch,
            Gap(Note(issue == null ? L.T("При запуске вручную всегда открывается окно.") : Short(issue, 115), 490), 0,
                8),
            Rule(10), close, Gap(trayHint, 0, 8), Rule(10),
            Gap(Text(L.Pick("Правая панель", "Right side panel"), 17, ink, true), 0, 0, 0, 10), GripSelector());

        var theme = Options("\uE706", L.T("Светлая"), "\uE708", L.T("Тёмная"), cfg.Dark,
                            dark =>
                            {
                                cfg.Dark = dark;
                                Update();
                            });
        var speed = Choice(new[] { L.T("Выкл."), L.T("Быстро"), L.T("Обычно"), L.T("Медленно") }, cfg.Rotation,
                           n =>
                           {
                               cfg.Rotation = n;
                               Update();
                           });
        string help = !SystemParameters.ClientAreaAnimation
                          ? L.T("В Windows отключены эффекты анимации. Ракурсы сменяются мгновенно.")
                      : cfg.Rotation == 0 ? L.T("В разделе «Кнопки» ракурсы сменяются мгновенно.")
                                          : L.T("В разделе «Кнопки» мышь поворачивается при переходе между " +
                                                "вкладками «Боковые», «Верхние» и «Прокрутка».");
        var languages = Choice(new[] { "Русский", "English" }, cfg.English ? 1 : 0, i => SetLanguage(i == 1));
        var mouseSettings = WithIcon("\uE962", L.Pick("Параметры мыши Windows", "Windows mouse settings"), () =>
        {
            System.Diagnostics.Process.Start(System.IO.Path.Combine(Environment.SystemDirectory, "control.exe"),
                                             "main.cpl");
        }, "flat");
        var right =
            Form(Pair(Text(L.T("Оформление"), 21, ink, true), mouseSettings),
                 Gap(Pair(Text(L.Pick("Язык", "Language"), 15, ink, true), Size(languages, 262)), 0, 9),
                 Gap(Text(L.T("Тема"), 15, ink, true), 0, 14, 0, 10), theme,
                 Gap(Text(L.T("Цвет акцента"), 15, ink, true), 0, 18, 0, 10), AccentChoices(), Rule(19),
                 Text(L.T("Скорость поворота мыши"), 17, ink, true), Gap(speed, 0, 15, 0, 14), Note(help, 493));
        Columns(target, left, right, 561);
    }
}
