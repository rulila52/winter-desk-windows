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
    readonly List<Action> refreshers=[];
    bool refreshing;
    bool startupEnabled;
    TextBlock? notice;
    string? noticeOverride;
    DeskTool decorateTool=DeskTool.Ornament,playTool=DeskTool.Snowball;
    OrnamentColor color=OrnamentColor.Ruby;
    static readonly Brush Navy=Art.Ink(.045,.15,.23),Teal=Art.Ink(.10,.43,.45),Ink=Art.Ink(.11,.19,.25),Muted=Art.Ink(.35,.42,.45);
    public ControlPanel(Controller controller){
        c=controller;Title=c.IsGpuPreview?"Winter Desk - GPU preview":"Winter Desk";Width=460;Height=690;MinWidth=380;MinHeight=450;
        WindowStartupLocation=WindowStartupLocation.Manual;Background=Art.Ink(.96,.98,.98);
        FontFamily=new FontFamily("Segoe UI");FontSize=14;ShowInTaskbar=true;ResizeMode=ResizeMode.CanResize;
        Closing+=(_,e)=>{if(!c.IsShuttingDown){e.Cancel=true;Hide();}};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized&&!c.IsShuttingDown){Hide();WindowState=WindowState.Normal;}};
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;Hide();}};
        startupEnabled=AutoStart.Enabled;
        BuildPanel();
        Refresh();
    }
    static TextBlock Text(string text,double size=14,Brush? foreground=null)=>new(){Text=text,FontSize=size,Foreground=foreground??Ink,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,7)};
    static StackPanel Stack()=>new(){Margin=new Thickness(12)};
    Button Button(string label,Action action,bool primary=false,Func<bool>? enabled=null){
        var b=new Button{Content=label,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,4,8,4),MinHeight=33};
        if(primary){b.Background=Teal;b.Foreground=Brushes.White;b.FontWeight=FontWeights.SemiBold;}
        b.Click+=(_,_)=>action();if(enabled!=null)refreshers.Add(()=>b.IsEnabled=enabled());return b;
    }
    CheckBox Check(string label,Func<bool> value,Action<bool> changed,Func<bool>? enabled=null){
        var cb=new CheckBox{Content=label,IsChecked=value(),Margin=new Thickness(0,5,0,7),Foreground=Ink};
        cb.Checked+=(_,_)=>{if(!refreshing)changed(true);};cb.Unchecked+=(_,_)=>{if(!refreshing)changed(false);};
        refreshers.Add(()=>{if(cb.IsChecked!=value())cb.IsChecked=value();if(enabled!=null)cb.IsEnabled=enabled();});return cb;
    }
    ComboBox Combo<T>(IEnumerable<T> values,Func<T> selected,Action<T> change,Func<T,string>? name=null){
        var combo=new ComboBox{Margin=new Thickness(0,0,0,10),MinHeight=32,Padding=new Thickness(8,3,8,3)};
        var items=values.ToArray();foreach(var v in items)combo.Items.Add(new ComboBoxItem{Content=name==null?v?.ToString():name(v),Tag=v});
        combo.SelectedIndex=Array.IndexOf(items,selected());
        combo.SelectionChanged+=(_,_)=>{if(!refreshing&&combo.SelectedItem is ComboBoxItem item&&item.Tag is T v)change(v);};
        refreshers.Add(()=>{int index=Array.IndexOf(items,selected());if(combo.SelectedIndex!=index)combo.SelectedIndex=index;});return combo;
    }
    ComboBox DisplayCombo(){
        var combo=new ComboBox{Margin=new Thickness(0,0,0,10),MinHeight=32,Padding=new Thickness(8,3,8,3)};
        (string Key,string Label)[] displayed=[];
        combo.SelectionChanged+=(_,_)=>{if(!refreshing&&combo.SelectedItem is ComboBoxItem item&&item.Tag is string key)c.SelectDisplay(key);};
        refreshers.Add(()=>{
            var available=c.EnabledMonitors.Select(m=>(m.Identity.Key,m.Identity.Candidate.Label)).ToArray();
            if(!available.SequenceEqual(displayed)){
                displayed=available;combo.Items.Clear();
                foreach(var (key,label) in displayed)combo.Items.Add(new ComboBoxItem{Content=label,Tag=key});
            }
            int index=Array.FindIndex(displayed,m=>m.Key==c.Selected);
            if(combo.SelectedIndex!=index)combo.SelectedIndex=index;
            combo.IsEnabled=displayed.Length>0;
        });
        return combo;
    }
    Slider Slider(double min,double max,Func<double> value,Action<double> changed,Func<bool> enabled){
        var slider=new Slider{Minimum=min,Maximum=max,Value=value(),Margin=new Thickness(0,0,0,10)};
        slider.ValueChanged+=(_,e)=>{if(!refreshing)changed(e.NewValue);};
        refreshers.Add(()=>{if(slider.Value!=value())slider.Value=value();slider.IsEnabled=enabled();});return slider;
    }
    static void Label(StackPanel p,string text){var t=Text(text,14);t.FontWeight=FontWeights.SemiBold;p.Children.Add(t);}
    static void Rule(StackPanel p)=>p.Children.Add(new Border{Height=1,Background=Art.Ink(.86,.90,.91),Margin=new Thickness(0,9,0,9)});
    static ScrollViewer Scroll(StackPanel p)=>new(){Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    public void ShowNotice(string message){noticeOverride=message;SyncNotice();}
    void SyncNotice(){
        if(notice==null)return;
        var message=noticeOverride??c.Error??(c.EnabledMonitors.Count==0?"No display available.":"");
        notice.Text=message;notice.ToolTip=string.IsNullOrEmpty(message)?null:message;
    }
    public void Refresh(){
        if(refreshing)return;
        refreshing=true;
        try{foreach(var refresh in refreshers)refresh();SyncNotice();}
        finally{refreshing=false;}
    }
    void BuildPanel(){
        var root=new DockPanel{LastChildFill=true};
        var head=new StackPanel{Margin=new Thickness(18,16,18,14)};
        head.Children.Add(new TextBlock{Text="WINTER DESK",Foreground=Art.Ink(.72,.93,.97),FontSize=12,FontWeight=FontWeights.SemiBold});
        head.Children.Add(new TextBlock{Text="Make your desktop merry",Foreground=Brushes.White,FontSize=24,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,4)});
        var version=typeof(ControlPanel).Assembly.GetName().Version?.ToString(3)??"";
        head.Children.Add(Text("Windows  ·  "+version,12,Art.Ink(.75,.87,.91)));
        if(c.IsGpuPreview)head.Children.Add(Text("GPU preview - separate settings, stable fallback",12,Art.Ink(.75,.87,.91)));
        var header=new Border{Background=Navy,Child=head};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var common=new StackPanel{Margin=new Thickness(16,12,16,6)};
        common.Children.Add(Check("Show decorations",()=>c.Settings.DecorationsVisible,v=>{c.Settings.DecorationsVisible=v;c.Apply();}));
        Label(common,"Display");common.Children.Add(DisplayCombo());
        notice=Text("",12,Art.Ink(.63,.24,.14));notice.Height=18;notice.TextWrapping=TextWrapping.NoWrap;notice.TextTrimming=TextTrimming.CharacterEllipsis;common.Children.Add(notice);
        DockPanel.SetDock(common,Dock.Top);root.Children.Add(common);
        var bottom=new StackPanel{Margin=new Thickness(16,6,16,10)};
        var actions=new DockPanel{LastChildFill=false};
        var quit=Button("Quit",c.Quit);quit.Margin=new Thickness(0,4,0,4);DockPanel.SetDock(quit,Dock.Right);actions.Children.Add(quit);
        var hide=Button("Hide to tray",Hide);DockPanel.SetDock(hide,Dock.Right);actions.Children.Add(hide);
        bottom.Children.Add(Check("Start with Windows",()=>startupEnabled,v=>{
            if(c.IsGpuPreview)return;if(AutoStart.Set(v)){startupEnabled=v;noticeOverride=null;}else ShowNotice("Could not update startup settings.");
            Refresh();
        },()=>!c.IsGpuPreview));
        bottom.Children.Add(actions);
        DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var tabs=new TabControl{Margin=new Thickness(12,0,12,0),BorderBrush=Art.Ink(.84,.9,.91),Background=Brushes.White};
        tabs.Items.Add(new TabItem{Header="Atmosphere",Content=Scroll(Atmosphere())});
        tabs.Items.Add(new TabItem{Header="Decorate",Content=Scroll(Decorate())});
        tabs.Items.Add(new TabItem{Header="Play",Content=Scroll(Play())});
        tabs.SelectedIndex=0;root.Children.Add(tabs);Content=root;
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
