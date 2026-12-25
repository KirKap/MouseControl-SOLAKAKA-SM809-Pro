using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

internal partial class Editor
{
    void KeyboardDialog(Action<int> choose, bool mouse)
    {
        Window w = null;
        int mask = 0, held = 0;
        var board = new Canvas { Width = 1110, Height = 306 };
        var extras = new WrapPanel { Width = board.Width, Visibility = Visibility.Collapsed };
        var mods = new Dictionary<int,Button>();
        var alone = Btn(L.Pick("Назначить модификаторы", "Assign modifiers"), () => {}, "edge");
        Action<int> finish = id => {
            w.Close();
            if (mouse) choose(id);
            else Assign("key:" + (mask | held) + ":" + id);
        };
        alone.Click += (s,e) => finish(0);
        alone.IsEnabled = false;
        Action refresh = () => {
            alone.IsEnabled = mask != 0;
            foreach (var m in mods)
            {
                bool active = ((held | mask) & (1 << (m.Key - 224))) != 0;
                m.Value.Background = active ? signal : surface;
                m.Value.Foreground = active ? bg : ink;
            }
        };
        var placed = new HashSet<int>();
        Func<int,double,double,Button> key = (id,width,height) => {
            placed.Add(id);
            string name = L.T(Catalog.KeyNames[id]);
            string label = id == 83 ? "Num" : id == 71 ? "ScrLk" : id == 73 ? "Ins" : id == 76 ? "Del" :
                (id >= 84 && id <= 99 ? name.Substring(3) : name);
            bool mod = !mouse && id >= 224 && id < 232;
            var b = Btn(label, () => {
                if (mod) { mask ^= 1 << (id - 224); refresh(); }
                else finish(id);
            }, "edge", height - 5);
            b.Width = width - 5;
            b.Padding = new Thickness(0);
            b.FontSize = label.Length >= 5 && width < 80 ? 11 : 13;
            b.ToolTip = name;
            if (mod) mods[id] = b;
            return b;
        };
        Action<double,int,int[]> row = (x,y,ids) => {
            foreach (int id in ids)
            {
                double units = id == 42 || id == 98 ? 2 : id == 43 || id == 49 ? 1.5 :
                    id == 57 ? 1.75 : id == 40 || id == 225 ? 2.25 : id == 229 ? 2.75 :
                    id == 44 ? 6.25 : id >= 224 || id == 101 ? 1.25 : 1;
                if (id > 0) Put(board, key(id,units*48,id==87 || id==88 ? 96 : 48),x*48,y*48+(y==0?0:13));
                x += units;
            }
        };
        row(0,0,new[]{41});
        for(int i=0;i<3;i++) row(2+i*4.5,0,Enumerable.Range(58+i*4,4).ToArray());
        row(0,1,new[]{53,30,31,32,33,34,35,36,37,38,39,45,46,42});
        row(0,2,new[]{43,20,26,8,21,23,28,24,12,18,19,47,48,49});
        row(0,3,new[]{57,4,22,7,9,10,11,13,14,15,51,52,40});
        row(0,4,new[]{225,29,27,6,25,5,17,16,54,55,56,229});
        row(0,5,new[]{224,227,226,44,230,231,101,228});
        row(15.5,0,new[]{70,71,72});
        row(15.5,1,new[]{73,74,75});
        row(15.5,2,new[]{76,77,78});
        row(16.5,4,new[]{82});
        row(15.5,5,new[]{80,81,79});
        row(19,1,new[]{83,84,85,86});
        row(19,2,new[]{95,96,97,87});
        row(19,3,new[]{92,93,94});
        row(19,4,new[]{89,90,91,88});
        row(19,5,new[]{98,99});
        foreach(int id in Catalog.KeyNames.Keys.Where(i => !placed.Contains(i) && i < 240 && (!mouse || i!=145)).ToArray())
            extras.Children.Add(Gap(key(id,id<135?59:95,43),0,0,5,5));
        var more = Btn(L.Pick("Другие клавиши", "More keys"), () =>
            extras.Visibility = extras.IsVisible ? Visibility.Collapsed : Visibility.Visible, "edge");
        var tools = Row(more);
        if (!mouse) tools.Children.Add(Gap(alone,12));
        else for(int i=240;i<=244;i++) tools.Children.Add(Gap(key(i,100,46),10));
        var title = Text(L.Pick("Нажмите клавишу или выберите её мышью", "Press a key or click it below"), 19,ink,true);
        var content = Stack(Gap(title,0,0,0,20), board, Gap(tools,0,14,0,12),extras);
        content.Width = board.Width;
        w = Dialog(L.T("Выберите клавишу"),new Viewbox { Child=content }, Math.Min(1180,SystemParameters.WorkArea.Width-32));
        bool used = false;
        w.PreviewKeyDown += (s,e) => {
            int code = Usage(e.Key == Key.System ? e.SystemKey : e.Key);
            if (e.IsRepeat) { e.Handled = true; return; }
            if (code == 0 || code == 41) return;
            e.Handled = true;
            if (!mouse && code>=224) { held |= 1 << (code-224); refresh(); return; }
            used = true;
            finish(code);
        };
        w.PreviewKeyUp += (s,e) => {
            int code=Usage(e.Key == Key.System ? e.SystemKey : e.Key);
            if (!used && code>=224 && (held & (1<<(code-224)))!=0) { used=true; finish(0); }
        };
        w.SourceInitialized += (sender,args) => {
            var source = (System.Windows.Interop.HwndSource)PresentationSource.FromVisual(w);
            source.AddHook(delegate(IntPtr hwnd,int message,IntPtr keyCode,IntPtr bits,ref bool handled) {
                if ((message == 0x100 || message == 0x104) && keyCode.ToInt32() == 13 &&
                    (bits.ToInt64() & 0x01000000) != 0)
                {
                    handled = true;
                    used = true;
                    w.Dispatcher.BeginInvoke(new Action(() => finish(88)));
                }
                return IntPtr.Zero;
            });
        };
        w.ShowDialog();
    }
}
