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

    static string Revision(bool full) { return full ? "New Version" : "Classic"; }
    void Export(string file, object value)
    {
        var dialog = new SaveFileDialog { Title = L.T("Экспорт"),       FileName = file + ".json",
                                          DefaultExt = ".json",         Filter = "JSON (*.json)|*.json",
                                          InitialDirectory = Store.Dir, OverwritePrompt = true };
        if (dialog.ShowDialog(this) != true)
            return;
        Store.Require(!string.Equals(dialog.FileName, Store.FileName, StringComparison.OrdinalIgnoreCase),
                      L.T("Выберите другое имя. Это основной файл настроек."));
        Store.Save(dialog.FileName, value);
    }
    T Import<T>()
        where T : class
    {
        var dialog = new OpenFileDialog { Title = L.T("Импорт"), Filter = "JSON (*.json)|*.json",
                                          InitialDirectory = Store.Dir };
        return dialog.ShowDialog(this) == true ? Store.Load<T>(dialog.FileName) : null;
    }
    void ChooseProfile()
    {
        var list = Stack();
        Window w = null;
        for (int j = 0; j < cfg.Profiles.Count; j++)
        {
            int i = j;
            var p = cfg.Profiles[i];
            var b = Btn(Pair(Text(p.DisplayName, 15, i == cfg.Active ? signal : ink, true),
                             Text(Revision(p.Full), 13, muted)),
                        () =>
                        {
                            w.Close();
                            Switch(i);
                        },
                        i == cfg.Active ? "sel" : "flat", 44);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            list.Children.Add(b);
        }
        list.Children.Add(Gap(Btn(L.T("Все профили"),
                                  () =>
                                  {
                                      w.Close();
                                      Go(4);
                                  },
                                  "edge"),
                              0, 10));
        w = Dialog(L.T("Выбор профиля"), Scroll(list, Math.Min(425, cfg.Profiles.Count * 44 + 52)), 476);
        w.ShowDialog();
    }
    void AddProfile(Profile p)
    {
        if (p == null)
            return;
        Store.Require(cfg.Profiles.Count < 100, L.T("Достигнут предел в 100 локальных профилей."));
        p.Validate();
        cfg.Attach(p);
        cfg.Profiles.Add(p);
        Switch(cfg.Profiles.Count - 1);
    }
    void NewProfile()
    {
        Ask(L.T("Новый профиль"), L.T("Профиль ") + (cfg.Profiles.Count + 1),
            s =>
            {
                var p = Profile.Defaults(device != null ? device.Full : P.Full);
                p.SmallSlots = (int[])P.SmallSlots.Clone();
                p.SelectPanel(P.SmallPanel);
                p.Name = s;
                AddProfile(p);
            });
    }
    void Adapt(bool full)
    {
        if (full == P.Full)
            return;
        if (!Confirm(L.T("Создать копию профиля для ") + Revision(full) +
                     L.Pick("? Исходный профиль сохранится. В копии будут заменены несовместимые эффекты.",
                            "? The original profile will be kept. Incompatible effects will be replaced in the copy.") +
                     (full ? "" : L.Pick(" Для левой кнопки, прокрутки и кнопок с макросами прокрутки вернутся стандартные действия. Макросы останутся в библиотеке.",
                                        " Left click, scrolling and buttons with wheel macros will return to their defaults. Macros will stay in the library."))))
            return;
        var p = Store.Copy(P);
        p.Name = Short(p.DisplayName, 32) + " (" + Revision(full) + ")";
        p.Full = full;
        if (full && p.Mode >= 8)
        {
            p.RGB = new[] { "#FF0000", "#00FF00", "#0000FF" }[p.Mode - 8];
            p.Mode = 15;
        }
        if (!full)
        {
            foreach (var m in p.Macros.Where(x => x.RequiresNewVersion))
                p.ResetMacroBindings(m);
            p.Macros.RemoveAll(x => x.RequiresNewVersion);
            p.Buttons[11] = "Левый клик";
            p.Buttons[16] = Catalog.DefaultButtons[16];
            p.Buttons[17] = Catalog.DefaultButtons[17];
            if (p.Mode == 15)
            {
                var c = Hex(p.RGB);
                p.Mode = c.R >= c.G && c.R >= c.B ? 8 : c.G >= c.B ? 9 : 10;
            }
        }
        AddProfile(p);
    }
    void ProfilesPage(Grid target)
    {
        var list = Stack();
        for (int j = 0; j < cfg.Profiles.Count; j++)
        {
            var p = cfg.Profiles[j];
            int i = j;
            bool active = cfg.Active == j;
            var b = Btn(Pair(Stack(Text(p.DisplayName, 16, active ? signal : ink, true),
                                   Gap(Text(Revision(p.Full) + "     " + p.PanelName + "     " + p.Dpi[p.Level] +
                                                " DPI     " + p.Hz + L.T(" Гц"),
                                            13, muted),
                                       0, 3)),
                             Icon(active ? "\uE73E" : "\uE76C", active ? signal : muted, 16)),
                        () => Switch(i), active ? "sel" : "flat", 62);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            list.Children.Add(Gap(b, 0, 3));
        }
        var left = Form(
            Pair(Text(L.T("Мои профили"), 21, ink, true), WithIcon("\uE710", L.T("Создать"), NewProfile, "edge")),
            Gap(Scroll(list), 0, 14), Rule(12),
            Row(WithIcon("\uE8E5", L.T("Импорт"), () => AddProfile(Import<Profile>()), "flat"),
                WithIcon("\uE8DE", L.T("Экспорт"), () => Export("SM809-profile", P), "flat"),
                WithIcon("\uE774", L.Pick("Для веб-драйвера", "Export for web driver"), ExportVendor, "flat")));
        var right =
            Form(Pair(Text(P.DisplayName, 21, ink, true),
                      Row(Glyph("\uE70F", L.T("Переименовать"),
                                () => Ask(L.T("Имя профиля"), P.DisplayName,
                                          s =>
                                          {
                                              if (s != P.DisplayName)
                                                  P.Name = s;
                                              Update();
                                          })),
                          Glyph("\uE8C8", L.T("Создать копию"),
                                () => Ask(L.T("Создать копию"), Short(P.DisplayName, 39) + L.T(" (копия)"),
                                          s =>
                                          {
                                              var p = Store.Copy(P);
                                              p.Name = s;
                                              AddProfile(p);
                                          })))),
                 Gap(Note(L.T("Выберите ревизию мыши. При смене ревизии создаётся копия.")), 0, 12, 0, 12),
                 Choice(new[] { "Classic", "New Version" }, P.Full ? 1 : 0, i => Adapt(i == 1)), Rule(),
                 Info(L.T("Настроено уровней DPI"), P.Dpi.Length.ToString()),
                 Info(L.T("Макросов в профиле"), P.Macros.Count.ToString()),
                 Info(L.T("Подсветка"), L.T(Catalog.Lighting[P.Mode])), Rule(),
                 Text(L.T("Локальное хранение"), 16, ink, true),
                 Gap(Note(L.Pick("Профили хранятся в Config рядом с EXE. При смене профиля отличающиеся настройки сразу записываются в подключённую мышь.",
                      "Profiles are stored in Config beside the EXE. Switching profiles immediately applies changed settings to the connected mouse.")),
                     0, 8, 0, 17));
        var del = Btn(L.T("Удалить профиль"),
                      () =>
                      {
                          if (Confirm(L.T("Удалить «") + P.DisplayName + L.T("» с диска?")))
                          {
                              cfg.Profiles.RemoveAt(cfg.Active);
                              Switch(Math.Max(0, cfg.Active - 1));
                          }
                      },
                      "warn");
        del.IsEnabled = cfg.Profiles.Count > 1;
        right.Children.Add(
            Pair(Btn(L.T("Вернуть стандартные настройки"),
                     () =>
                     {
                         if (Confirm(L.T("Сбросить настройки этого профиля? Библиотека макросов сохранится.")))
                         {
                             var p = Profile.Defaults(P.Full);
                             p.SelectPanel(P.SmallPanel);
                             p.Name = P.Name;
                             cfg.Profiles[cfg.Active] = p;
                             Switch(cfg.Active);
                         }
                     },
                     "flat"),
                 del));
        Columns(target, left, right, 537);
    }
    void ExportVendor()
    {
        Action legacy = () => Export("SM809-" + Revision(P.Full), DriverExport.Create(P));
        if (!P.Full)
        {
            legacy();
            return;
        }
        Window dialog = null;
        var panel = Stack(Btn("SM809 Pro New Version", () => { dialog.Close(); legacy(); }, "edge"),
            Gap(Btn("SOLAKAKA Hub", () =>
            {
                dialog.Close();
                Export("SM809-Hub", HubProfile.Create(P));
            }, "edge"), 0, 10),
            Gap(Note(L.Pick("Hub переносит одну раскладку и назначенные макросы. Цвета ступеней DPI и сдвиги курсора в этом формате недоступны.",
                            "Hub transfers one layout and its assigned macros. This format does not include DPI colors or cursor movements."), 373), 0, 12));
        dialog = Dialog(L.Pick("Формат профиля", "Profile format"), panel, 430);
        dialog.ShowDialog();
    }
    FrameworkElement Info(string s, string v)
    {
        return Size(Pair(Text(s, 15, muted), Text(v, 15, ink, true)), double.NaN, 35);
    }
    void DevicePage(Grid target)
    {
        bool present = device != null;
        bool full = present ? device.Full : P.Full;
        var left =
            Form(Pair(Text("SM809 Pro", 21, ink, true), Text(LinkMessage(), 15, present ? signal : muted, true)),
                 Gap(ConnectionStrip(), 0, 14, 0, 9));
        if (!present)
        {
            left.Children.Add(Gap(Note(ConnectionAdvice()), 0, 2, 0, 10));
            left.Children.Add(Info(L.T("Ревизия профиля"), Revision(P.Full)));
            left.Children.Add(
                Gap(Choice(new[] { "Classic", "New Version" }, P.Full ? 1 : 0, i => Adapt(i == 1)), 0, 4, 0, 6));
            left.Children.Add(Rule());
            left.Children.Add(Text(L.T("Встроенная память"), 18, ink, true));
            left.Children.Add(Gap(Note(L.Pick("Изменения записываются автоматически. Без подключения они сохраняются только в профиле.",
                  "Changes apply automatically. Offline edits are saved only in the profile.")),
                                  0, 9));
            string issue = links.Select(x => x.Problem).FirstOrDefault(s => s != null);
            left.Children.Add(Gap(Note(issue == null ? L.T("Для настройки по Bluetooth нужен доступ к интерфейсу " +
                                                           "HID мыши. Если он недоступен, используйте USB.")
                                                     : Short(L.LocalizeMessage(issue), 128)),
                                  0, 10));
        }
        else
        {
            left.Children.Add(Info(L.T("Ревизия мыши"), Revision(full)));
            left.Children.Add(Info(L.T("Идентификатор HID"), "04F3 : " + device.Id.ToString("X4")));
            left.Children.Add(Info(L.T("Версия устройства HID"), device.Version));
            left.Children.Add(Info(L.T("Сенсор"), device.Sensor == 17 ? "PAW3311" : L.T("Не подтверждён")));
            left.Children.Add(Info(L.T("Заряд"), device.Power));
            left.Children.Add(Info(L.T("Уровень DPI"), device.Level.ToString()));
            left.Children.Add(
                Info(L.T("Частота опроса"), device.Rate > 0 ? device.Rate + L.T(" Гц") : L.T("Нет данных")));
            left.Children.Add(
                Info(L.T("Подсветка"), device.EffectName));
            left.Children.Add(Rule(9));
            if (!CanWrite)
                left.Children.Add(Note(L.T("Запись недоступна. Проверьте модель и подключите мышь кабелем USB.")));
            else if (P.Full != full)
                left.Children.Add(Btn(L.T("Создать копию профиля для ") + Revision(full), () => Adapt(full), "sel"));
            else
                left.Children.Add(Btn(L.T("Сбросить мышь до заводских настроек"), () => Apply(true), "warn"));
        }
        var fw = WithIcon("\uE72C", checking ? L.T("Проверяем…") : L.T("Проверить обновления"),
                          () => CheckFirmware(full), "edge");
        fw.IsEnabled = !checking;
        var right = Form(
            Pair(Text(L.T("Прошивка"), 21, ink, true), Text(Revision(full), 14, muted)),
            Gap(Note(L.T("Программа проверит каталог SOLAKAKA для выбранной ревизии. Сервер не участвует в " +
                         "настройке мыши.")),
                0, 15, 0, 15),
            fw,
            Gap(Note(checkedFull == full ? firmwareStatus() : L.T("Проверка запускается только по кнопке.")), 0, 12),
            Rule(), Text(L.T("Как читать результат"), 17, ink, true),
            Gap(Note(L.T("HID не сообщает установленную версию прошивки. Проверка отслеживает изменения файла в " +
                         "каталоге. Версия HID и версия прошивки могут отличаться.")),
                0, 8, 0, 9),
            Note(L.T("Для Classic программа сравнивает контрольную сумму архива в памяти. Установка прошивки и " +
                     "запуск файлов исключены.")),
            Gap(Btn(L.T("Открыть сайт производителя"), () => System.Diagnostics.Process.Start(Firmware.Catalogue),
                    "flat"),
                0, 9));
        Columns(target, Scroll(left), Scroll(right), 571);
    }
    async void CheckFirmware(bool full)
    {
        if (checking)
            return;
        checking = true;
        checkedFull = full;
        firmwareStatus = () => L.T("Запрос каталога…");
        Draw();
        try
        {
            var r = await Task.Run(() => Firmware.Check(full));
            var stamp = DateTime.Now;
            firmwareStatus = () =>
                (r.state == "absent" ? L.T("Отдельной прошивки для этой ревизии в каталоге нет.")
                 : r.state == "same" ? L.T("Пакет не изменился со дня сборки программы.")
                 : r.state == "shared"
                     ? L.T("В каталоге указан общий пакет. Уточните совместимость у производителя.")
                     : L.T("В каталоге изменился пакет. Сверьте ревизию и описание перед установкой.")) +
                "  " + stamp.ToString(L.English ? "yyyy-MM-dd HH:mm" : "dd.MM.yyyy HH:mm");
        }
        catch (Exception ex)
        {
            string reason = ex.Message;
            firmwareStatus = () => L.T("Сбой проверки. ") + Short(L.LocalizeMessage(reason), 122);
        }
        finally
        {
            checking = false;
            if (!closed && tab == 5 && !busy)
                Draw();
        }
    }
}
