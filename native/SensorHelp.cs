using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

internal partial class Editor
{
    enum Hint
    {
        Dpi,
        Rate,
        Lift,
        Snap,
        Sync,
        Ripple,
        Power,
        Sleep,
        Wake,
        DimOnSensorPage,
        DimOnLightingPage,
        InfiniteClicks,
        Fire
    }

    string Explain(Hint hint)
    {
        switch (hint)
        {
        case Hint.Fire:
            return L.Pick("В режиме Fire выбранная кнопка запускает серию кликов левой кнопкой мыши (ЛКМ). " +
                              "Можно задать интервал и число кликов. После записи нажмите «Проверить», чтобы увидеть, " +
                              "какие клики получает Windows. Для повтора правого клика или клавиши создайте макрос «При удержании».",
                          "In Fire mode, the selected button triggers a burst of left clicks. " +
                              "Set the interval and click count. After writing, select Test clicks to see which " +
                              "clicks Windows receives. To repeat a right click or a key, create a While held macro.");
        case Hint.InfiniteClicks:
            return L.Pick("Удерживайте назначенную кнопку, чтобы мышь повторяла левые клики с заданным интервалом. " +
                              "Отпустите кнопку, чтобы остановить серию. Чтобы задать число кликов, снимите галочку.",
                          "Hold the assigned button to repeat left clicks at the selected interval. Release the button " +
                              "to stop. Clear the checkbox to set a fixed click count.");
        case Hint.Dpi:
            return L.Pick(
                "Чем выше DPI, тем дальше сдвигается указатель при том же движении руки. Оставьте несколько " +
                    "уровней, чтобы переключаться между точным прицеливанием и быстрым перемещением. Нажмите " +
                    "номер, " +
                    "чтобы выбрать начальный уровень.",
                "Higher DPI moves the pointer farther for the same hand movement. Keep several stages to switch " +
                    "between fine aiming and fast movement. Select a stage number to make it the starting " +
                    "sensitivity.");
        case Hint.Rate:
            return L.Pick(
                       "Как часто мышь передаёт данные компьютеру. При 125 Гц интервал составляет 8 мс, при 500 " +
                           "Гц — 2 мс, при 1000 Гц — 1 мс. Частые обновления помогают отслеживать быстрые " +
                           "движения, " +
                           "но могут быстрее расходовать заряд. Здесь выбирается частота профиля.",
                       "How often the mouse reports to the computer. The interval is 8 ms at 125 Hz, 2 ms at " +
                           "500 Hz and 1 ms at 1000 Hz. More frequent reports can help with fast movements but may " +
                           "use more battery. The buttons set the profile rate.") +
                   (device != null && device.MaxRate == 49 ? L.T(" В этом режиме доступно до 250 Гц.") : "");
        case Hint.Lift:
            return L.Pick(
                "На какой высоте над ковриком сенсор перестаёт отслеживать движение. Выберите 1 мм, если курсор " +
                    "сдвигается, когда вы переставляете мышь. Попробуйте 2 мм, если на вашем коврике сенсор " +
                    "слишком " +
                    "рано теряет поверхность.",
                "How far you can lift the mouse before the sensor stops tracking. Choose 1 mm if the cursor drifts " +
                    "when you reposition the mouse. Try 2 mm if the sensor loses track of your pad too easily.");
        case Hint.Snap:
            return L.Pick(
                "Исправляет небольшие отклонения руки, когда вы ведёте мышь по прямой. Удобно для рисования ровных " +
                    "линий. При точном прицеливании лучше отключить, чтобы сохранить мелкие поправки и движения по " +
                    "дуге.",
                "Corrects small deviations when you move the mouse in a straight line. Useful for drawing straight " +
                    "strokes. Turn it off for precise aiming to preserve small adjustments and curves.");
        case Hint.Sync:
            return L.Pick(
                "Согласует момент считывания движения сенсором с отправкой данных компьютеру. Это может " +
                    "сделать движение курсора более равномерным. Если важен самый быстрый отклик, сравните " +
                    "ощущения с включённой и выключенной синхронизацией.",
                "Aligns sensor readings with the reports sent to the computer. This can make pointer " +
                    "movement feel more consistent. If response time matters most, compare how tracking " +
                    "feels with this option on and off.");
        case Hint.Ripple:
            return L.Pick(
                "Фильтрует мелкие колебания сигнала сенсора, особенно заметные при высоком DPI. Включите, если при " +
                    "медленном движении курсор дрожит. Если пропадают мелкие движения руки, попробуйте отключить " +
                    "фильтр.",
                "Filters tiny fluctuations in sensor readings, especially at high DPI. Turn it on if the cursor " +
                    "jitters during slow movement. Switch it off if very small intentional movements get lost.");
        case Hint.Power:
            return L.Pick(
                "В этом разделе задаются время перехода в сон, способ пробуждения и поведение подсветки при " +
                "движении. Изменения автоматически записываются в мышь вместе с остальными параметрами питания.",
                "These settings control when the mouse sleeps, how it wakes up and what the lighting does during " +
                "movement. Changes automatically apply the entire power section.");
        case Hint.Sleep:
            return L.Pick(
                "Через сколько минут бездействия мышь переходит в режим экономии заряда. Можно выбрать от 1 до 20 " +
                    "минут. Короткий интервал экономит заряд, а длинный удобен, если вы часто делаете паузы.",
                "How long the mouse can sit idle before entering low-power mode. Choose 1 to 20 minutes. A shorter " +
                    "interval saves battery. A longer one avoids frequent wake-ups if you often pause.");
        case Hint.Wake:
            return L.Pick("Позволяет разбудить спящую мышь движением. Отключите, если мышь часто просыпается в " +
                              "сумке или от вибраций стола. Для пробуждения в этом случае нажмите кнопку мыши.",
                          "Lets movement wake the sleeping mouse. Turn this off if the mouse wakes up in your bag " +
                              "or when the desk shakes. Press a mouse button to wake it instead.");
        case Hint.DimOnSensorPage:
        case Hint.DimOnLightingPage:
            var effect = L.Pick("Во время движения мыши подсветка гаснет для экономии заряда. После остановки " +
                                    "выбранный эффект возвращается. ",
                                "The lights turn off while the mouse is moving to save battery. The selected " +
                                    "effect returns when you stop. ");
            return effect + (hint == Hint.DimOnLightingPage
                                 ? L.Pick("Переключатель на вкладке «DPI и сенсор» в разделе «Питание» обновляется " +
                                          "автоматически.",
                                          "The switch under “DPI & sensor” → “Power” updates automatically.")
                : L.Pick("Переключатель на вкладке «Подсветка» обновляется автоматически вместе с разделом «Питание».",
                         "The switch on the Lighting tab updates automatically along with Power settings."));
        default:
            throw new ArgumentOutOfRangeException("hint");
        }
    }

    static readonly ControlTemplate HintTemplate = (ControlTemplate)XamlReader.Parse(@"
        <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
            xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ToolTip}'>
            <ContentPresenter/>
        </ControlTemplate>");

    Border HelpCard(string title, string body)
    {
        var description = Note(body, 314);
        description.Foreground = ink;
        var card = Box(Stack(Text(title, 15, signal, true), Gap(description, 0, 6)), surface, 15, 10, line);
        card.Effect =
            new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Direction = 270,
                                                                Opacity = cfg.Dark ? .48 : .17 };
        card.Margin = new Thickness(10);
        TextElement.SetFontFamily(card, FontFamily);
        TextElement.SetFontWeight(card, FontWeights.Normal);
        return card;
    }

    FrameworkElement Explained(TextBlock label, Hint hint)
    {
        return Row(label, Gap(HelpMark(label, hint), 5));
    }
    FrameworkElement HelpMark(TextBlock label, Hint hint, UIElement anchor = null)
    {
        string body = Explain(hint);
        var mark = new Grid { Width = 22,         Height = 22,
                              Background = clear, Cursor = Cursors.Help,
                              Tag = hint,         VerticalAlignment = VerticalAlignment.Center };
        var circle = new Ellipse { Width = 16, Height = 16, Stroke = muted, StrokeThickness = 1.15 };
        var dot = new Ellipse { Width = 2, Height = 2, Fill = muted, Margin = new Thickness(0, 0, 0, 7) };
        var stem = new Rectangle { Width = 2,     Height = 6,   RadiusX = .65,
                                   RadiusY = .65, Fill = muted, Margin = new Thickness(0, 5, 0, 0) };
        mark.Children.Add(circle);
        mark.Children.Add(dot);
        mark.Children.Add(stem);
        mark.MouseEnter += (s, e) =>
        {
            circle.Stroke = dot.Fill = stem.Fill = signal;
            circle.Fill = soft;
        };
        mark.MouseLeave += (s, e) =>
        {
            circle.Stroke = dot.Fill = stem.Fill = muted;
            circle.Fill = clear;
        };
        // The mark can be inside a toggle. Do not change the setting when reading help.
        mark.PreviewMouseDown += (s, e) => e.Handled = true;
        bool leftColumn = hint == Hint.Dpi;
        mark.ToolTip = new ToolTip { Template = HintTemplate,
                                     Content = HelpCard(label.Text, body),
                                     PlacementTarget = anchor ?? (leftColumn ? (UIElement)mark : label),
                                     Placement = leftColumn ? PlacementMode.Right : PlacementMode.Left,
                                     HorizontalOffset = leftColumn ? 2 : hint == Hint.Fire ? -42 : -4,
                                     VerticalOffset = -17 };
        ToolTipService.SetInitialShowDelay(mark, 220);
        ToolTipService.SetBetweenShowDelay(mark, 450);
        ToolTipService.SetShowDuration(mark, 60000);
        AutomationProperties.SetName(mark, label.Text);
        AutomationProperties.SetHelpText(mark, body);
        return mark;
    }
}
