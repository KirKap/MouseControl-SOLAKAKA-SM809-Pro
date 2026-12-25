using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

public sealed class MacroArchive
{
    public string Format;
    public List<Macro> Items;
    internal const string Schema = "SM809-Macros-1";

    internal void AppendTo(Settings settings)
    {
        Store.Require(Format == Schema && Items != null && Items.Count > 0 &&
                      Items.Count + settings.Library.Count <= 500,
                      L.Pick("Проверьте формат библиотеки и лимит в 500 макросов.",
                             "Check the library format and the 500 macro limit."));
        var additions = new List<Macro>();
        foreach (var macro in Items)
        {
            macro.Validate();
            var copy = Store.Copy(macro);
            copy.Id = Guid.NewGuid().ToString("N");
            additions.Add(copy);
        }
        settings.Library.AddRange(additions);
    }
}

internal partial class Editor
{
    void TimingDialog()
    {
        var macro = Current;
        int ms = 20;
        Window dialog = null;
        Action<int?> apply = delay =>
        {
            macro.SetTiming(delay);
            dialog.Close();
            Update();
        };
        var restore = Btn(L.Pick("Вернуть исходные паузы", "Restore original timing"), () => apply(null), "flat");
        restore.IsEnabled = macro.Steps.Any(s => s.OriginalDelay.HasValue);
        var body = Stack(Pair(Text(L.Pick("Интервал, мс", "Interval, ms")), Number(ms, 0, 4095, v => ms = v)),
            Gap(Note(L.Pick("Паузы между действиями этого макроса станут одинаковыми. Исходные значения сохранятся для восстановления.",
                            "Set the same gap between actions in this macro. Original delays are saved for restoration."), 360), 0, 12),
            Gap(Btn(L.Pick("Применить", "Apply"), () => apply(ms), "main"), 0, 15), Gap(restore, 0, 5));
        dialog = Dialog(L.Pick("Паузы макроса", "Macro timing"), body, 418);
        dialog.ShowDialog();
    }

    // Dragging stays inside the editor. No external drag data is accepted.
    int draggingStep = -1;
    void AllowStepDrag(Button row, int index)
    {
        Point? start = null;
        row.PreviewMouseLeftButtonDown += (s, e) => start = e.GetPosition(row);
        row.PreviewMouseLeftButtonUp += (s, e) => start = null;
        row.PreviewMouseMove += (s, e) =>
        {
            if (!start.HasValue || e.LeftButton != MouseButtonState.Pressed || recording ||
                Math.Abs(e.GetPosition(row).Y - start.Value.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            start = null;
            row.ReleaseMouseCapture();
            draggingStep = index;
            try { DragDrop.DoDragDrop(row, new DataObject("MouseControl.Step", index), DragDropEffects.Move); }
            finally { draggingStep = -1; }
        };
        row.AllowDrop = true;
        row.DragOver += (s, e) =>
        {
            e.Effects = draggingStep < 0 ? DragDropEffects.None : DragDropEffects.Move;
            e.Handled = true;
        };
        row.Drop += (s, e) =>
        {
            if (draggingStep >= 0 && draggingStep != index && !recording)
                MoveStep(draggingStep, index);
            e.Handled = true;
        };
    }

    // Capture mouse-down and wheel only over the dedicated pad, and release
    // inside this window. Deactivation completes any unfinished presses.
    internal static int MouseUsage(MouseButton button)
    {
        return button == MouseButton.Left ? 240 : button == MouseButton.Right ? 241 :
               button == MouseButton.Middle ? 242 : button == MouseButton.XButton1 ? 243 : 244;
    }
    void FinishRecordedClick(object sender, MouseButtonEventArgs e)
    {
        int key = MouseUsage(e.ChangedButton);
        if (!recording || !held.Contains(key)) return;
        e.Handled = true;
        CaptureStep(key, false, KeyDelay(e.Timestamp));
    }
    void RecordWheel(int delta, int elapsed)
    {
        if (!recording || !P.Full || delta == 0) return;
        if (Current.Steps.Count + held.Count + 1 > 125)
        {
            StopRecord();
            return;
        }
        if (Current.Steps.Count > recordedFrom)
            Current.Steps.Last().Delay = cfg.MacroDelays ? elapsed : 0;
        Current.Steps.Add(new Step { Kind = "wheel", Code = Math.Sign(delta) });
        stepIndex = Current.Steps.Count - 1;
        Draw();
    }
    FrameworkElement RecordingArea()
    {
        var pad = Box(Text(P.Full ? L.Pick("Клики и прокрутка записываются здесь. Esc — стоп",
                                           "Click or scroll here to record. Esc stops recording")
                                  : L.Pick("Клики записываются здесь. Esc — стоп",
                                           "Click here to record. Esc stops recording"), 14, signal, true),
                      layer, 14, 9, signal);
        pad.PreviewMouseDown += (s, e) =>
        {
            e.Handled = true;
            CaptureStep(MouseUsage(e.ChangedButton), true, KeyDelay(e.Timestamp));
        };
        pad.PreviewMouseWheel += (s, e) =>
        {
            e.Handled = true;
            if (P.Full) RecordWheel(e.Delta, KeyDelay(e.Timestamp));
        };
        return pad;
    }
    void LibraryOptions()
    {
        Window dialog = null;
        var list = Stack();
        Action<string, Action> option = (label, command) =>
            list.Children.Add(Gap(Btn(label, () => { dialog.Close(); command(); }, "edge"), 0, 7));
        option(L.Pick("Импорт библиотеки", "Import library"), () =>
        {
            var file = Import<MacroArchive>();
            if (file == null) return;
            int start = cfg.Library.Count;
            file.AppendTo(cfg);
            macroIndex = start;
            stepIndex = -1;
            search = "";
            Update();
        });
        if (cfg.Library.Count != 0)
        {
            option(L.Pick("Экспорт всех макросов", "Export all macros"),
                   () => Export("SM809-macros", new MacroArchive { Format = MacroArchive.Schema, Items = cfg.Library }));
            list.Children.Add(Rule());
            list.Children.Add(Text(Current.Name, 16, ink, true));
            option(L.Pick("Переместить в новую папку", "Move to a new folder"), () =>
                Ask(L.Pick("Имя папки", "Folder name"), Current.Folder, name =>
                {
                    Current.Folder = name;
                    search = "";
                    Update();
                }));
            if (Current.Folder != "")
                option(L.Pick("Убрать из папки", "Remove from folder"), () =>
                {
                    Current.Folder = "";
                    search = "";
                    Update();
                });
            var groups = Stack();
            foreach (var group in cfg.Library.Where(m => m.Folder != "").GroupBy(m => m.Folder).OrderBy(g => g.Key))
            {
                string folder = group.Key;
                var select = Btn(folder, () =>
                {
                    dialog.Close();
                    search = folder + " /";
                    macroIndex = cfg.Library.FindIndex(m => m.Folder == folder);
                    stepIndex = -1;
                    Draw();
                }, "flat");
                groups.Children.Add(Pair(select, Row(
                    Glyph("\uE8DE", L.Pick("Переместить сюда", "Move here"), () =>
                    {
                        dialog.Close();
                        Current.Folder = folder;
                        search = "";
                        Update();
                    }),
                    Glyph("\uE70F", L.Pick("Переименовать папку", "Rename folder"), () =>
                    {
                        dialog.Close();
                        Ask(L.Pick("Имя папки", "Folder name"), folder, name =>
                        {
                            foreach (var m in group) m.Folder = name;
                            search = "";
                            Update();
                        });
                    }),
                    Glyph("\uE74E", L.Pick("Экспорт папки", "Export folder"), () =>
                    {
                        dialog.Close();
                        Export("SM809-folder", new MacroArchive { Format = MacroArchive.Schema, Items = group.ToList() });
                    }))));
            }
            if (groups.Children.Count > 0)
                list.Children.Add(Gap(Scroll(groups, Math.Min(182, groups.Children.Count * 40)), 0, 12));
        }
        dialog = Dialog(L.Pick("Папки и перенос библиотеки", "Folders and library transfer"), list, 438);
        dialog.ShowDialog();
    }
}
