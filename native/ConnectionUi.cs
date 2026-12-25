using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;

internal partial class Editor
{
    static string ConnectionGlyph(ConnectionKind kind)
    {
        return kind == ConnectionKind.Bluetooth ? "\uE702" : kind == ConnectionKind.Radio ? "\uE701" : "\uE88E";
    }
    static string ConnectionHelp(ConnectionKind kind)
    {
        return kind == ConnectionKind.Bluetooth ? L.T("Bluetooth через Windows")
               : kind == ConnectionKind.Radio   ? L.T("Приёмник 2.4G, 2,4 ГГц")
                                                : L.T("Проводное подключение USB");
    }
    StackPanel ConnectionLabel(ConnectionKind kind, Brush color)
    {
        return Row(Gap(Icon(ConnectionGlyph(kind), color, 17), 0, 0, 7),
                   Text(DeviceStatus.Name(kind), 14, color, true));
    }
    string LinkMessage()
    {
        var link = activeLink;
        if (link != null)
        {
            if (link.Status.Sensor != 17)
                return L.T("Сенсор не подтверждён");
            return link.Writable ? L.T("Подключена") : L.T("Только чтение");
        }
        if (links.Any(x => x.Linked))
            return L.T("Несколько подключений");
        if (diagnostic != null)
            return L.T("Ошибка обнаружения");
        if (links.Count == 0)
            return L.T("Не подключена");
        if (links.Any(x => x.Pending))
            return L.T("Проверка связи…");
        return links.Any(x => x.Status != null) ? L.T("Нет связи с мышью") : L.T("Связь не подтверждена");
    }
    // Match the visible bounds of the whole caption, including descenders.
    // Remeasure in the current monitor's text metrics on a DPI change.
    sealed class BatterySlot : Decorator
    {
        readonly TextBlock caption;
        double center;
        internal BatterySlot(TextBlock caption, FrameworkElement meter)
        {
            this.caption = caption;
            Child = meter;
            VerticalAlignment = VerticalAlignment.Center;
        }
        protected override Size MeasureOverride(Size available)
        {
            Child.Measure(available);
            var font = new Typeface(caption.FontFamily, caption.FontStyle, caption.FontWeight, caption.FontStretch);
            var text = new FormattedText(caption.Text, CultureInfo.CurrentUICulture, caption.FlowDirection, font,
                                         caption.FontSize, caption.Foreground, null,
                                         TextOptions.GetTextFormattingMode(caption),
                                         VisualTreeHelper.GetDpi(this).PixelsPerDip);
            center = text.Height + text.OverhangAfter - text.Extent / 2;
            return new Size(Child.DesiredSize.Width, text.Height);
        }
        protected override Size ArrangeOverride(Size size)
        {
            Child.Arrange(new Rect(new Point(0, center - Child.DesiredSize.Height / 2), Child.DesiredSize));
            return size;
        }
    }

    // Position the actual ink, not the font's line box or character advance.
    // Keep fractional offsets in the geometry so WPF layout rounding cannot move a mark.
    static Geometry CenterMark(Geometry mark, double x, double y)
    {
        Rect bounds = mark.Bounds;
        var centered = new GeometryGroup { Transform = new TranslateTransform(x - bounds.X - bounds.Width / 2,
                                                                              y - bounds.Y - bounds.Height / 2) };
        centered.Children.Add(mark);
        centered.Freeze();
        return centered;
    }

    FrameworkElement BatteryMeter(DeviceStatus d)
    {
        const int body = 30, height = 10, radius = 3;
        bool online = d != null && d.Linked;
        bool cable = online && d.ExternalPower;
        var fill = !online ? muted : cable ? B("#FFD02E") : accent;
        var meter = new Canvas { Width = body + 4, Height = height, Name = "Battery",
                                 VerticalAlignment = VerticalAlignment.Center };
        Put(meter, Size(Box(null, cfg.Dark ? fill : muted, 0, 1), 2, 4), body + 2, (height - 4) / 2);
        Put(meter, Size(Box(null, online ? line : clear, 0, radius, fill), body, height), 0, 0);
        double centerX = body / 2d, centerY = height / 2d;
        if (!online)
        {
            var cross = CenterMark(Geometry.Parse("M0,0 L5,5 M5,0 L0,5"), centerX, centerY);
            Put(meter,
                new System.Windows.Shapes.Path { Data = cross, Stroke = muted, StrokeThickness = 1.4,
                                                 StrokeStartLineCap = PenLineCap.Round,
                                                 StrokeEndLineCap = PenLineCap.Round },
                0, 0);
            AutomationProperties.SetName(meter, LinkMessage());
            return meter;
        }
        // Clip both the fill and its contrasting foreground to the same level.
        // Unknown level is distinct from 0% and never estimated from charging time.
        Geometry symbol;
        if (d.BatteryPercent.HasValue)
        {
            var font = new Typeface(FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            var digits = new FormattedText(d.BatteryPercent.Value.ToString(CultureInfo.InvariantCulture),
                                           CultureInfo.InvariantCulture, FlowDirection.LeftToRight, font, 10,
                                           Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            symbol = digits.BuildGeometry(new Point());
        }
        else
            symbol = new RectangleGeometry(new Rect(0, 0, 6, 1.4), .7, .7);
        // The bolt ends at x=10, and the inside edge of the rim is at x=29.
        symbol = CenterMark(symbol, cable ? (10 + body - 1) / 2d : centerX, centerY);
        double width = body * (d.BatteryPercent ?? 0) / 100d;
        var chargingInk = B("#171409");
        for (int pass = 0; pass < 2; pass++)
        {
            var layer = new Canvas { Width = body, Height = height };
            Brush fg = pass == 0 ? ink : cable ? chargingInk : onAccent;
            if (pass == 1)
            {
                layer.Clip = new RectangleGeometry(new Rect(0, 0, width, height));
                Put(layer, Size(Box(null, fill, 0, radius), body, height), 0, 0);
            }
            Put(layer, new System.Windows.Shapes.Path { Data = symbol, Fill = fg, Name = "BatteryValue" }, 0, 0);
            Put(meter, layer, 0, 0);
        }
        // Render above the fill so even a full pastel battery has a continuous edge.
        if (!cfg.Dark)
        {
            var rim = Box(null, clear, 0, radius, muted);
            rim.Name = "BatteryOutline";
            Put(meter, Size(rim, body, height), 0, 0);
        }
        if (cable)
        {
            // Keep the tips outside the level clip, including at zero or unknown charge.
            var bolt = Geometry.Parse("M6.3,0 L0,8 H3.3 L1.8,14 L8,5.7 H4.8 Z");
            Put(meter,
                new System.Windows.Shapes.Path { Data = bolt, Stroke = fill, StrokeThickness = 1.5,
                                                 StrokeLineJoin = PenLineJoin.Round },
                2, -2);
            Put(meter, new System.Windows.Shapes.Path { Data = bolt, Fill = chargingInk, Name = "Lightning" }, 2, -2);
        }
        AutomationProperties.SetName(meter, L.T("Заряд") + " " + d.Power);
        return meter;
    }
    Border ConnectionBadge()
    {
        var link = activeLink;
        string hint = LinkMessage();
        StackPanel row;
        if (link != null)
        {
            row = ConnectionLabel(link.Kind, signal);
            hint = ConnectionHelp(link.Kind) + "  •  " + hint + "  •  " + link.Status.Power;
        }
        else if (links.Count == 1)
        {
            row = Row(ConnectionLabel(links[0].Kind, muted),
                      Gap(Text(links[0].Pending ? L.T("Проверка…") : L.T("Нет связи"), 13, muted), 9));
            hint = ConnectionHelp(links[0].Kind) + "  •  " + hint;
        }
        else
            row = Row(Gap(Icon("\uE8CE", muted, 17), 0, 0, 8),
                      Text(links.Count > 1 ? (links.Any(x => x.Linked) ? L.T("Несколько каналов") : L.T("Нет связи"))
                                           : hint,
                           14, muted));
        var caption = row.Children.OfType<TextBlock>().Last();
        row.Children.Add(Gap(new BatterySlot(caption, BatteryMeter(link == null ? null : link.Status)), 10));
        row.VerticalAlignment = VerticalAlignment.Center;
        var badge = Box(row, link != null ? soft : clear, 0, 7);
        badge.Height = 35;
        badge.Padding = new Thickness(9, 0, 9, 0);
        badge.Name = "ConnectionStatus";
        badge.IsHitTestVisible = false;
        AutomationProperties.SetName(badge, L.T("Подключение. ") + hint);
        return badge;
    }
    FrameworkElement ConnectionStrip()
    {
        var row = new UniformGrid { Rows = 1 };
        var active = activeLink;
        foreach (ConnectionKind kind in Enum.GetValues(typeof(ConnectionKind)))
        {
            var items = links.Where(x => x.Kind == kind).ToArray();
            bool current = active != null && active.Kind == kind;
            bool connected = items.Any(x => x.Linked);
            bool detected = items.Length != 0;
            string state = current                            ? L.T("Активно")
                           : connected                        ? L.T("На связи")
                           : !detected                        ? L.T("Не обнаружено")
                           : items.Any(x => x.Status != null) ? L.T("Нет связи")
                           : items.Any(x => x.Pending)        ? L.T("Проверка…")
                                                              : L.T("Видно в Windows");
            var color = current ? signal : detected ? ink : muted;
            var label = ConnectionLabel(kind, color);
            var text = Text(state, 13, current ? signal : muted);
            label.HorizontalAlignment = text.HorizontalAlignment = HorizontalAlignment.Center;
            var tile = Box(Stack(label, Gap(text, 0, 5)), current ? soft : bg, 10, 9, current ? signal : clear);
            string info = ConnectionHelp(kind) + "\n" + state;
            foreach (var item in items)
                info += "\nHID 04F3 : " + item.Id.ToString("X4") +
                        (item.Problem == null ? "" : "\n" + Short(L.LocalizeMessage(item.Problem), 110));
            tile.ToolTip = info;
            AutomationProperties.SetName(tile, info);
            row.Children.Add(Gap(tile, kind == ConnectionKind.Radio ? 0 : 4, 0, kind == ConnectionKind.Usb ? 0 : 4));
        }
        return row;
    }

    string ConnectionAdvice()
    {
        if (diagnostic != null)
            return Short(L.LocalizeMessage(diagnostic), 130);
        if (links.Count == 0)
            return L.T("Подключите кабель USB, вставьте приёмник 2.4G или выполните сопряжение Bluetooth в " +
                       "Windows. Режим определится автоматически.");
        if (links.Any(x => x.Linked))
            return L.T("Отвечает несколько устройств. Оставьте одно активное подключение SM809 Pro, чтобы выбрать " +
                       "мышь для записи.");
        if (links.Any(x => x.Pending))
            return L.T("Windows обнаружила устройство. Ожидаем подтверждение связи от мыши.");
        if (links.Count == 1 && links[0].Kind == ConnectionKind.Radio)
            return L.T("Приёмник 2.4G обнаружен. Проверьте переключатель на мыши и разбудите её движением.");
        if (links.Count == 1 && links[0].Kind == ConnectionKind.Bluetooth)
            return L.T("Windows видит Bluetooth-устройство, но статус мыши недоступен. Разбудите мышь или " +
                       "подключите её по USB для настройки.");
        return L.T(
            "Windows видит устройство, но мышь не подтвердила связь. Разбудите её и проверьте режим подключения.");
    }
    FrameworkElement RateTitle()
    {
        var heading = Explained(Text(L.T("Частота опроса"), 18, ink, true), Hint.Rate);
        var d = device;
        if (d == null)
            return heading;
        var status =
            Row(Gap(Text(L.T("Сейчас"), 13, muted), 0, 0, 8), ConnectionLabel(DeviceStatus.Connection(d.Id), signal),
                d.Rate > 0 ? Gap(Text("·  " + d.Rate + L.T(" Гц"), 14, muted), 7) : null);
        status.ToolTip = L.T("Текущая частота мыши. Ниже выбирается частота профиля.") +
                         (d.MaxRate == 49 ? L.T(" В этом режиме доступно до 250 Гц.") : "");
        return Pair(heading, status);
    }
}
