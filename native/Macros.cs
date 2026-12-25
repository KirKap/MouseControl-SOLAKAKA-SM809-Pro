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

    bool recording, listening;
    Macro pendingChord;
    readonly HashSet<int> chordHeld = new HashSet<int>();
    void StartShortcut()
    {
        if (listening)
        {
            listening = false;
            Draw();
            return;
        }
        if (P.Buttons[11] != "Левый клик" && selected != 11 && !P.HasAlternateClick(selected))
        {
            Error(Profile.ClickRequired);
            return;
        }
        if (cfg.TimedShortcut && selected < 16 && P.MacroConflict(selected))
        {
            Error(Profile.SlotConflict);
            return;
        }
        if (cfg.TimedShortcut && selected < 16 && cfg.Library.Count >= 500)
        {
            Error(L.T("Освободите место для макроса в библиотеке."));
            return;
        }
        chordHeld.Clear();
        pendingChord = cfg.TimedShortcut && selected < 16 ? new Macro() : null;
        interval.Restart();
        listening = true;
        Draw();
    }
    void TimedKey(int code, bool down, int elapsed)
    {
        if (code == 0 || chordHeld.Contains(code) == down)
            return;
        if (down && pendingChord.Steps.Count + chordHeld.Count + 2 > 125)
        {
            listening = false;
            Draw();
            Error(L.T("Сочетание слишком длинное. Запись отменена."));
            return;
        }
        if (down)
            chordHeld.Add(code);
        else
            chordHeld.Remove(code);
        var events = pendingChord.Steps;
        if (events.Count > 0)
            events.Last().Delay = Math.Min(4095, Math.Max(0, elapsed));
        events.Add(new Step { Kind = down ? "down" : "up", Code = code });
        if (chordHeld.Count == 0)
        {
            listening = false;
            string name =
                string.Join(" + ", events.Where(x => x.Kind == "down").Select(x => L.T(Catalog.KeyNames[x.Code])));
            pendingChord.Name = Short(name, 37) + " (" + pendingChord.Steps.Sum(x => x.Delay) + L.T(" мс)");
            cfg.Library.Add(pendingChord);
            search = "";
            macroIndex = cfg.Library.Count - 1;
            stepIndex = -1;
            Assign("macro:" + pendingChord.Id);
            pendingChord = null;
        }
    }
    int eventTime;
    int KeyDelay(int time)
    {
        int difference = unchecked(time - eventTime);
        eventTime = time;
        return Math.Min(4095, Math.Max(0, difference));
    }
    int Elapsed()
    {
        int ms = (int)Math.Min(interval.ElapsedMilliseconds, 4095L);
        interval.Restart();
        return ms;
    }

    readonly HashSet<int> held = new HashSet<int>();
    readonly System.Diagnostics.Stopwatch interval = new System.Diagnostics.Stopwatch();
    int recordedFrom;
    Macro Current
    {
        get {
            return cfg.Library[macroIndex];
        }
    }
    static int Usage(Key k)
    {
        int a = (int)k;
        if (k >= Key.A && k <= Key.Z)
            return a - (int)Key.A + 4;
        if (k >= Key.D1 && k <= Key.D9)
            return a - (int)Key.D1 + 30;
        if (k >= Key.F1 && k <= Key.F12)
            return a - (int)Key.F1 + 58;
        if (k >= Key.F13 && k <= Key.F24)
            return a - (int)Key.F13 + 104;
        if (k >= Key.NumPad1 && k <= Key.NumPad9)
            return a - (int)Key.NumPad1 + 89;
        Key[] row = { Key.D0,
                      Key.Enter,
                      Key.Escape,
                      Key.Back,
                      Key.Tab,
                      Key.Space,
                      Key.OemMinus,
                      Key.OemPlus,
                      Key.OemOpenBrackets,
                      Key.OemCloseBrackets,
                      Key.OemPipe,
                      Key.None,
                      Key.OemSemicolon,
                      Key.OemQuotes,
                      Key.OemTilde,
                      Key.OemComma,
                      Key.OemPeriod,
                      Key.OemQuestion,
                      Key.CapsLock };
        Key[] ext = { Key.PrintScreen, Key.Scroll,  Key.Pause,    Key.Insert,   Key.Home,     Key.PageUp,
                      Key.Delete,      Key.End,     Key.PageDown, Key.Right,    Key.Left,     Key.Down,
                      Key.Up,          Key.NumLock, Key.Divide,   Key.Multiply, Key.Subtract, Key.Add };
        Key[] mod = { Key.LeftCtrl,  Key.LeftShift,  Key.LeftAlt,  Key.LWin,
                      Key.RightCtrl, Key.RightShift, Key.RightAlt, Key.RWin };
        if (k == Key.None)
            return 0;
        if (row.Contains(k))
            return 39 + Array.IndexOf(row, k);
        if (ext.Contains(k))
            return 70 + Array.IndexOf(ext, k);
        if (mod.Contains(k))
            return 224 + Array.IndexOf(mod, k);
        return k == Key.NumPad0 ? 98 : k == Key.Decimal ? 99 : k == Key.Oem102 ? 100 : k == Key.Apps ? 101 : 0;
    }
    void KeyPressed(object s, KeyEventArgs e)
    {
        if (choosingPanel && e.Key == Key.Escape)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                FinishPanelChoice(P.SmallPanel);
            return;
        }
        if (!recording && !listening)
            return;
        e.Handled = true;
        if (e.IsRepeat)
            return;
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k == Key.Escape)
        {
            if (recording)
                StopRecord();
            listening = false;
            Draw();
            return;
        }
        int code = Usage(k);
        if (code == 0)
            return;
        if (recording)
        {
            CaptureStep(code, true, KeyDelay(e.Timestamp));
            return;
        }
        if (pendingChord != null)
        {
            TimedKey(code, true, KeyDelay(e.Timestamp));
            return;
        }
        if (code >= 224)
            return;
        int mask = 0;
        foreach (var mod in new[] { Key.LeftCtrl, Key.LeftShift, Key.LeftAlt, Key.LWin,
                                    Key.RightCtrl, Key.RightShift, Key.RightAlt, Key.RWin })
            if (Keyboard.IsKeyDown(mod))
                mask |= 1 << (Usage(mod) - 224);
        Assign("key:" + mask + ":" + code);
    }
    void KeyReleased(object s, KeyEventArgs e)
    {
        if (!recording && !listening)
            return;
        e.Handled = true;
        int code = Usage(e.Key == Key.System ? e.SystemKey : e.Key);
        if (recording && code != 0)
            CaptureStep(code, false, KeyDelay(e.Timestamp));
        else if (listening && pendingChord != null && chordHeld.Contains(code))
            TimedKey(code, false, KeyDelay(e.Timestamp));
    }
    void CaptureStep(int code, bool down, int? measured = null)
    {
        if (down == held.Contains(code))
            return;
        if (down && Current.Steps.Count + held.Count + 2 > 125)
        {
            StopRecord();
            return;
        }
        if (down)
            held.Add(code);
        else
            held.Remove(code);
        int ms = measured ?? Elapsed();
        if (Current.Steps.Count > recordedFrom)
            Current.Steps.Last().Delay = cfg.MacroDelays ? ms : 0;
        Current.Steps.Add(new Step { Kind = down ? "down" : "up", Code = code });
        stepIndex = Current.Steps.Count - 1;
        Draw();
    }
    void StopRecord()
    {
        if (!recording)
            return;
        foreach (int k in held)
            Current.Steps.Add(new Step { Kind = "up", Code = k });
        held.Clear();
        interval.Stop();
        recording = false;
        stepIndex = Current.Steps.Count - 1;
        Update();
    }
    void AddMacro(Macro macro)
    {
        if (macro == null)
            return;
        Store.Require(cfg.Library.Count < 500, L.T("В библиотеке уже 500 макросов."));
        macro.Id = Guid.NewGuid().ToString("N");
        macro.Validate();
        cfg.Library.Add(macro);
        search = "";
        macroIndex = cfg.Library.Count - 1;
        stepIndex = -1;
        Update();
    }
    void Insert(params Step[] events)
    {
        var seq = Current.Steps;
        Store.Require(seq.Count + events.Length <= 125, L.T("Не больше 125 событий на одну кнопку."));
        int at = stepIndex < 0 ? seq.Count : stepIndex + 1;
        seq.InsertRange(at, events);
        stepIndex = at + events.Length - 1;
        Update();
    }
    void MoveStep(int from, int to)
    {
        var seq = Current.Steps;
        if (to < 0 || to >= seq.Count)
            return;
        var e = seq[from];
        seq.RemoveAt(from);
        seq.Insert(to, e);
        stepIndex = to;
        Update();
    }
    void ManualKey()
    {
        var panel = Stack(Text(L.T("Добавить действие"), 19, ink, true));
        Window w = null;
        foreach (string kind in new[] { L.T("Пара нажатие и отпускание"), L.T("Только нажатие"),
                                        L.T("Только отпускание") })
        {
            panel.Children.Add(Gap(Btn(kind,
                                       () =>
                                       {
                                           w.Close();
                                           ChooseKey(
                                               k =>
                                               {
                                                   Step down = new Step { Code = k, Delay = 50 },
                                                        up = new Step { Kind = "up", Code = k };
                                                   if (kind == L.T("Только отпускание"))
                                                       Insert(up);
                                                   else if (kind == L.T("Только нажатие"))
                                                       Insert(down);
                                                   else
                                                       Insert(down, up);
                                               },
                                               true);
                                       },
                                       "edge"),
                                   0, 9));
        }
        if (P.Full)
        {
            var wheel = new UniformGrid { Columns = 2 };
            foreach (int direction in new[] { 1, -1 })
                wheel.Children.Add(Btn(L.T(direction > 0 ? "Прокрутка вверх" : "Прокрутка вниз"), () =>
                {
                    w.Close();
                    Insert(new Step { Kind = "wheel", Code = direction });
                }, "flat"));
            panel.Children.Add(Gap(wheel, 0, 9));
        }
        w = Dialog(L.T("Клавиши и кнопки"), panel, 425);
        w.ShowDialog();
    }
    void InsertMove()
    {
        Window w = null;
        int amount = 10;
        var n = Number(amount, 1, 127, v => amount = v);
        var buttons = new UniformGrid { Rows = 1 };
        foreach (string s in new[] { L.T("Влево"), L.T("Вправо"), L.T("Вверх"), L.T("Вниз") })
        {
            buttons.Children.Add(
                Btn(s,
                    () =>
                    {
                        w.Close();
                        Insert(new Step { Kind = s == L.T("Влево") || s == L.T("Вправо") ? "x" : "y",
                                          Code = s == L.T("Влево") || s == L.T("Вверх") ? -amount : amount });
                    },
                    "flat"));
        }
        w = Dialog(L.T("Перемещение"), Stack(Pair(Text(L.T("Величина сдвига")), n), Gap(buttons, 0, 17)), 445);
        w.ShowDialog();
    }
    string search = "";
    void MacroPage(Grid target)
    {
        var left = Form(Pair(Text(L.T("Библиотека"), 21, ink, true), Row(
                             Glyph("\uE8B7", L.Pick("Папки и перенос библиотеки", "Folders and library transfer"), LibraryOptions),
                             Glyph("\uE710", L.T("Создать макрос"),
                                   () => Ask(L.T("Новый макрос"), L.T("Макрос ") + (cfg.Library.Count + 1),
                                             s => AddMacro(new Macro { Name = s })),
                                   "edge"))));
        var list = Stack();
        var searchBox = Field(search);
        searchBox.ToolTip = L.Pick("Поиск по названию макроса или папки", "Search by macro or folder name");
        var searchField = Pair(searchBox, Glyph("\uE711", L.T("Сбросить поиск"), () => searchBox.Text = ""));
        var searchLine = new DockPanel();
        searchLine.Children.Add(Gap(Icon("\uE721", muted), 0, 0, 8));
        searchLine.Children.Add(searchField);
        left.Children.Add(Gap(searchLine, 0, 11));
        left.Children.Add(
            Gap(Text(L.T("Все профили     /     ") + cfg.Library.Count + L.T(" из 500"), 13, muted), 0, 9));
        var none = Note(L.T("Ничего не найдено."), 235);
        Action filter = () =>
        {
            search = searchBox.Text;
            int visible = 0;
            foreach (var row in list.Children.OfType<Button>())
            {
                var hit = ((string)row.Tag).IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
                row.Visibility = hit ? Visibility.Visible : Visibility.Collapsed;
                if (hit)
                    visible++;
            }
            none.Visibility = visible == 0 && cfg.Library.Count != 0 ? Visibility.Visible : Visibility.Collapsed;
        };
        searchBox.TextChanged += (s, e) => filter();
        for (int j = 0; j < cfg.Library.Count; j++)
        {
            int i = j;
            var m = cfg.Library[j];
            string caption = m.Folder == "" ? m.Name : m.Folder + " / " + m.Name;
            var b = Btn(Pair(Text(caption, 15, i == macroIndex ? signal : ink, true),
                             Text(m.Steps.Count.ToString(), 13, muted)),
                        () =>
                        {
                            macroIndex = i;
                            stepIndex = -1;
                            Draw();
                        },
                        i == macroIndex ? "sel" : "flat", 41);
            b.Tag = caption;
            b.ToolTip = caption;
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            list.Children.Add(Gap(b, 0, 2));
        }
        if (cfg.Library.Count == 0)
            list.Children.Add(Note(L.T("Создайте макрос или загрузите файл JSON."), 235));
        list.Children.Add(none);
        filter();
        var view = Scroll(list);
        view.ScrollToVerticalOffset(Math.Max(
            0, 44 * cfg.Library.Take(macroIndex)
                           .Count(x => (x.Folder + " / " + x.Name).IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) -
                   132));
        left.Children.Add(Gap(view, 0, 9));
        left.Children.Add(Rule(11));
        var export = Btn(L.T("Экспорт"), () => Export("SM809-macro", Current), "flat");
        export.IsEnabled = cfg.Library.Count > 0;
        left.Children.Add(Row(Btn(L.T("Импорт"), () => AddMacro(Import<Macro>()), "flat"), export));
        left.IsEnabled = !recording;
        if (cfg.Library.Count == 0)
        {
            var empty = Form(
                Text(L.T("Редактор макросов"), 21, ink, true),
                Gap(Note(L.T("Запишите клавиши или соберите последовательность по шагам. Можно добавить клики " +
                             "мыши, перемещения и паузы. Для запуска назначьте макрос кнопке."),
                         576),
                    0, 14, 0, 22),
                Row(WithIcon("\uE710", L.T("Создать макрос"),
                             () => Ask(L.T("Новый макрос"), L.T("Макрос 1"), s => AddMacro(new Macro { Name = s })),
                             "edge")));
            Columns(target, left, empty, 322);
            return;
        }
        var macro = Current;
        var seq = macro.Steps;
        var right = Form();
        var edit = Row(Glyph("\uE70F", L.T("Переименовать"),
                             () => Ask(L.T("Имя макроса"), macro.Name,
                                       s =>
                                       {
                                           macro.Name = s;
                                           Update();
                                       })),
                       Glyph("\uE8C8", L.T("Дублировать"),
                             () =>
                             {
                                 var clone = Store.Copy(macro);
                                 clone.Name = Short(macro.Name, 38) + L.T(" (копия)");
                                 AddMacro(clone);
                             }),
                       Glyph("\uE74D", L.T("Удалить макрос"),
                             () =>
                             {
                                 var used = cfg.Uses(macro).ToList();
                                 var hint = used.Count == 0
                                                ? ""
                                                : L.T(" Назначения вернутся к стандартным.\n\n") +
                                                      string.Join("\n", used.Take(9)) +
                                                      (used.Count > 9 ? L.T("\nИ ещё ") + (used.Count - 9) : "");
                                 if (!Confirm(L.T("Удалить «") + macro.Name + L.T("» из библиотеки?") + hint))
                                     return;
                                 cfg.Remove(macro);
                                 macroIndex = Math.Max(0, macroIndex - 1);
                                 stepIndex = -1;
                                 Update();
                             }),
                       Gap(Btn(L.T("Назначить кнопке"),
                               () =>
                               {
                                   macro.Pack(P.Full);
                                   ChooseMacroButton(macro);
                               },
                               "edge"),
                           8));
        edit.IsEnabled = !recording;
        var links = cfg.Uses(macro).ToList();
        var uses = Text(links.Count == 0 ? L.T("Не назначен") : string.Join("   /   ", links), 13, muted);
        uses.ToolTip = links.Count == 0
                           ? L.T("Выберите кнопку в активном профиле.")
                           : L.T("Общий макрос изменится во всех указанных профилях.\n") + string.Join("\n", links);
        right.Children.Add(Pair(Stack(Text(macro.Name, 19, ink, true), uses), edit));
        var mode = Choice(new[] { L.T("При удержании"), L.T("Повторить"), L.T("До нажатия клавиши") },
                          Array.IndexOf(new[] { 1, 2, 4 }, macro.Mode),
                          i =>
                          {
                              macro.Mode = new[] { 1, 2, 4 }[i];
                              Update();
                          });
        var count = Number(macro.Count, 1, 255,
                           v =>
                           {
                               macro.Count = v;
                               Save(true);
                           });
        var run = Pair(mode, Gap(Row(count, Gap(Text(L.T("раз"), 14, muted), 9)), 15));
        count.IsEnabled = macro.Mode == 2;
        run.IsEnabled = !recording;
        right.Children.Add(Gap(run, 0, 11, 0, 12));
        var tools = Row(Btn(L.T("+ Клавиша / клик"), ManualKey, "flat"),
                        Btn(L.T("+ Пауза"), () => Insert(new Step { Kind = "wait", Delay = 100 }), "flat"),
                        Btn(L.T("+ Сдвиг"), InsertMove, "flat"),
                        Glyph("\uE894", L.T("Очистить"),
                              () =>
                              {
                                  if (Confirm(L.T("Очистить последовательность?")))
                                  {
                                      seq.Clear();
                                      stepIndex = -1;
                                      Update();
                                  }
                              }));
        tools.IsEnabled = !recording;
        var rec = WithIcon(recording ? "\uE71A" : "\uE7C8", recording ? L.T("Стоп  (Esc)") : L.T("Записать"),
                           () =>
                           {
                               if (recording)
                               {
                                   StopRecord();
                                   return;
                               }
                               if (seq.Count > 123)
                               {
                                   Error(L.T("Не осталось места для пары нажатие и отпускание."));
                                   return;
                               }
                               held.Clear();
                               recordedFrom = seq.Count;
                               recording = true;
                               Keyboard.ClearFocus();
                               Draw();
                           },
                           recording ? "warn" : "sel");
        var delays = Size(Toggle(L.T("Записывать задержки"), cfg.MacroDelays,
                                 v =>
                                 {
                                     cfg.MacroDelays = v;
                                     Update();
                                 }),
                          220);
        delays.IsEnabled = !recording;
        right.Children.Add(Pair(tools, Row(Gap(delays, 0, 0, 15), rec)));
        right.Children.Add(Rule(10));
        var timing = Glyph("\uE823", L.Pick("Одинаковые паузы или восстановление исходных", "Set uniform delays or restore originals"), TimingDialog);
        timing.IsEnabled = !recording && seq.Count != 0;
        right.Children.Add(
            Pair(Row(Text(L.T("Событие"), 13, muted), timing),
                 Row(Size(Text(L.T("Пауза после, мс"), 13, muted), 172), Text(seq.Count + " / 125", 13, muted))));
        var rows = Stack();
        for (int j = 0; j < seq.Count; j++)
        {
            int i = j;
            var e = seq[i];
            var label = Btn(Row(Size(Text((i + 1).ToString("00"), 13, muted), 41),
                                Text(e.Describe(), 15, stepIndex == i ? signal : ink, true)),
                            () =>
                            {
                                stepIndex = i;
                                Draw();
                            },
                            stepIndex == i ? "sel" : "flat", 38);
            label.HorizontalContentAlignment = HorizontalAlignment.Left;
            AllowStepDrag(label, i);
            var delay = Number(e.Delay, 0, 4095,
                               v =>
                               {
                                   e.Delay = v;
                                   Save(true);
                               },
                               1, 86);
            if (e.Kind == "x" || e.Kind == "y")
                delay.Visibility = Visibility.Hidden;
            var editStep = Glyph("\uE70F", L.T("Изменить шаг"),
                                 () =>
                                 {
                                     if (e.Kind == "wheel")
                                     {
                                         e.Code = -e.Code;
                                         Update();
                                         return;
                                     }
                                     if (e.Kind == "wait")
                                     {
                                         delay.Focus();
                                         return;
                                     }
                                     if (e.Kind == "x" || e.Kind == "y")
                                     {
                                         Window w = null;
                                         int v = e.Code;
                                         var field = Number(v, -127, 127, n => v = n);
                                         w = Dialog(L.T("Сдвиг по ") + e.Kind.ToUpper(),
                                                    Pair(field, Btn(L.T("Изменить"),
                                                                    () =>
                                                                    {
                                                                        if (v != 0)
                                                                        {
                                                                            w.Close();
                                                                            e.Code = v;
                                                                            Update();
                                                                        }
                                                                    },
                                                                    "main")),
                                                    312);
                                         w.ShowDialog();
                                     }
                                     else
                                         ChooseKey(
                                             v =>
                                             {
                                                 e.Code = v;
                                                 stepIndex = i;
                                                 Update();
                                             },
                                             true);
                                 });
            var controls =
                Row(editStep, Gap(delay, 8, 0, 20), Glyph("\uE74A", L.T("Вверх"), () => MoveStep(i, i - 1)),
                    Glyph("\uE74B", L.T("Вниз"), () => MoveStep(i, i + 1)),
                    Glyph("\uE711", L.T("Убрать шаг"),
                          () =>
                          {
                              seq.RemoveAt(i);
                              stepIndex = Math.Min(i, seq.Count - 1);
                              Update();
                          }));
            rows.Children.Add(Gap(Pair(label, controls), 0, 3));
        }
        var scroller = Scroll(rows);
        scroller.IsEnabled = !recording;
        if (stepIndex >= 0)
            scroller.ScrollToVerticalOffset(Math.Max(0, stepIndex * 41 - 135));
        right.Children.Add(Gap(scroller, 0, 4, 0, 6));
        if (recording)
            right.Children.Add(RecordingArea());
        else
            right.Children.Add(Note(L.T("Выберите строку для вставки после неё. Пауза настраивается от 0 до 4095 мс.")));
        Columns(target, left, right, 322);
    }
    void ChooseMacroButton(Macro m)
    {
        var choices = new UniformGrid { Columns = 3 };
        Window w = null;
        for (int j = 0; j < 16; j++)
        {
            if (j >= P.SideCount && j < 9)
                continue;
            int i = j;
            var b = Btn(L.T(ButtonNames[i]),
                        () =>
                        {
                            w.Close();
                            selected = i;
                            group = i < 9 ? 0 : 1;
                            tab = 0;
                            Assign("macro:" + m.Id);
                        },
                        P.Assignment(i) == "macro:" + m.Id ? "sel" : "flat");
            b.IsEnabled = i != 11 && !P.MacroConflict(i) &&
                          (P.Buttons[11] == "Левый клик" || P.HasAlternateClick(i));
            choices.Children.Add(b);
        }
        w = Dialog(L.T("Назначить макрос • ") + P.PanelName, choices, 493);
        w.ShowDialog();
    }
}
