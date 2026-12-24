using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using WinterDesk.Core;

namespace WinterDesk;
internal sealed partial class ControlPanel : Window
{
    readonly Controller c;
    TabControl? tabs;
    TextBlock? notice;
    DeskTool decorateTool=DeskTool.Ornament,playTool=DeskTool.Snowball;
    OrnamentColor color=OrnamentColor.Ruby;
    int tabIndex;
    static readonly Brush Navy=Art.Ink(.045,.15,.23),Teal=Art.Ink(.10,.43,.45),Ink=Art.Ink(.11,.19,.25),Muted=Art.Ink(.35,.42,.45);
    public ControlPanel(Controller controller){
        c=controller;Title="Winter Desk";Width=460;Height=690;MinWidth=380;MinHeight=450;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Art.Ink(.96,.98,.98);
        FontFamily=new FontFamily("Segoe UI");FontSize=14;ShowInTaskbar=true;ResizeMode=ResizeMode.CanResize;
        Closing+=(_,e)=>{if(!c.IsShuttingDown){e.Cancel=true;Hide();}};
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;Hide();}};
        Refresh();
    }
    static TextBlock Text(string text,double size=14,Brush? foreground=null)=>new(){Text=text,FontSize=size,Foreground=foreground??Ink,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,7)};
    static StackPanel Stack()=>new(){Margin=new Thickness(12)};
    static Button Button(string label,Action action,bool primary=false){
        var b=new Button{Content=label,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,4,8,4),MinHeight=33};
        if(primary){b.Background=Teal;b.Foreground=Brushes.White;b.FontWeight=FontWeights.SemiBold;}
        b.Click+=(_,_)=>action();return b;
    }
    static CheckBox Check(string label,bool value,Action<bool> changed){
        var cb=new CheckBox{Content=label,IsChecked=value,Margin=new Thickness(0,5,0,7),Foreground=Ink};
        cb.Checked+=(_,_)=>changed(true);cb.Unchecked+=(_,_)=>changed(false);return cb;
    }
    static ComboBox Combo<T>(IEnumerable<T> values,T selected,Action<T> change,Func<T,string>? name=null){
        var combo=new ComboBox{Margin=new Thickness(0,0,0,10),MinHeight=32,Padding=new Thickness(8,3,8,3)};
        var items=values.ToArray();foreach(var v in items)combo.Items.Add(new ComboBoxItem{Content=name==null?v?.ToString():name(v),Tag=v});
        combo.SelectedIndex=Array.IndexOf(items,selected);
        combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is ComboBoxItem item&&item.Tag is T v)change(v);};return combo;
    }
    static void Label(StackPanel p,string text){var t=Text(text,14);t.FontWeight=FontWeights.SemiBold;p.Children.Add(t);}
    static void Rule(StackPanel p)=>p.Children.Add(new Border{Height=1,Background=Art.Ink(.86,.90,.91),Margin=new Thickness(0,9,0,9)});
    static ScrollViewer Scroll(StackPanel p)=>new(){Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    public void ShowNotice(string message){if(notice!=null){notice.Text=message;notice.Visibility=Visibility.Visible;}}
    public void Refresh(){
        if(tabs!=null&&tabs.SelectedIndex>=0)tabIndex=tabs.SelectedIndex;
        var root=new DockPanel{LastChildFill=true};
        var head=new StackPanel{Margin=new Thickness(18,16,18,14)};
        head.Children.Add(new TextBlock{Text="WINTER DESK",Foreground=Art.Ink(.72,.93,.97),FontSize=12,FontWeight=FontWeights.SemiBold});
        head.Children.Add(new TextBlock{Text="Make your desktop merry",Foreground=Brushes.White,FontSize=24,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,4)});
        head.Children.Add(Text("Windows  ·  0.1.0",12,Art.Ink(.75,.87,.91)));
        var header=new Border{Background=Navy,Child=head};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var common=new StackPanel{Margin=new Thickness(16,12,16,6)};
        common.Children.Add(Check("Show decorations",c.Settings.DecorationsVisible,v=>{c.Settings.DecorationsVisible=v;c.Apply();Refresh();}));
        Label(common,"Display");
        var displays=c.EnabledMonitors.Select(m=>m.Identity.Key).ToArray();
        common.Children.Add(Combo(displays,c.Selected??"",key=>c.SelectDisplay(key),key=>c.EnabledMonitors.First(m=>m.Identity.Key==key).Identity.Candidate.Label));
        if(c.EnabledMonitors.Count==0)common.Children.Add(Text("No display available.",12,Muted));
        notice=Text(c.Error??"",12,Art.Ink(.63,.24,.14));notice.Visibility=string.IsNullOrEmpty(c.Error)?Visibility.Collapsed:Visibility.Visible;common.Children.Add(notice);
        DockPanel.SetDock(common,Dock.Top);root.Children.Add(common);
        var bottom=new DockPanel{Margin=new Thickness(16,6,16,10)};
        var quit=Button("Quit",c.Quit);DockPanel.SetDock(quit,Dock.Right);bottom.Children.Add(quit);
        var login=Check("Start with Windows",AutoStart.Enabled,v=>{if(!AutoStart.Set(v)){ShowNotice("Could not update startup settings.");Refresh();}});
        bottom.Children.Add(login);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        tabs=new TabControl{Margin=new Thickness(12,0,12,0),BorderBrush=Art.Ink(.84,.9,.91),Background=Brushes.White};
        tabs.Items.Add(new TabItem{Header="Atmosphere",Content=Scroll(Atmosphere())});
        tabs.Items.Add(new TabItem{Header="Decorate",Content=Scroll(Decorate())});
        tabs.Items.Add(new TabItem{Header="Play",Content=Scroll(Play())});
        tabs.SelectedIndex=Math.Clamp(tabIndex,0,2);root.Children.Add(tabs);Content=root;
    }
}
internal static class AutoStart
{
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Enabled{get{try{using var k=Registry.CurrentUser.OpenSubKey(Key);return k?.GetValue("WinterDesk") is string;}catch{return false;}}}
    public static bool Set(bool enabled){
        try{using var k=Registry.CurrentUser.CreateSubKey(Key);if(enabled){
            var exe=Environment.ProcessPath;
            if(exe==null||!System.IO.Path.GetFileName(exe).Equals("WinterDesk.exe",StringComparison.OrdinalIgnoreCase))return false;
            k.SetValue("WinterDesk","\""+exe+"\" --background");
        }else k.DeleteValue("WinterDesk",false);return true;}catch{return false;}
    }
}
