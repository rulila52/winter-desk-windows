using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;
using WinterDesk.Core;

namespace WinterDesk;
internal sealed partial class Controller : IDisposable
{
    readonly Application app;
    readonly SettingsStore store;
    readonly Forms.NotifyIcon tray;
    readonly Forms.ContextMenuStrip trayMenu;
    readonly Drawing.Icon icon;
    readonly DispatcherTimer timer;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Random random=new();
    readonly Dictionary<string,IOverlayHost> layers=[];
    readonly bool useGpu,gpuPreview;
    readonly Dictionary<string,AboveDeer> deer=[];
    readonly Dictionary<string,DeskComposition> undo=[];
    IReadOnlyList<Native.Monitor> monitors=[];
    string? selected;
    IOverlayHost? interaction;
    ControlPanel? panel;
    FloatingWindow? greeting;
    double nextGreeting, greetingEnd,lastTick,lastTopology;
    bool disposed,topologyPending;
    long topologyGeneration;
    public WinterSettings Settings {get;}
    public bool IsGpuPreview=>gpuPreview;
    public string? Error=>store.LastError;
    public string? Selected => selected;
    public DeskComposition? Composition=>selected is null?null:Settings.ForDisplay(selected);
    public IReadOnlyList<Native.Monitor> Monitors => monitors;
    public IReadOnlyList<Native.Monitor> EnabledMonitors => Settings.Scope==DisplayScope.MainDisplay?monitors.Take(1).ToArray():monitors;
    public bool CanUndo=>selected!=null&&undo.ContainsKey(selected);
    public bool IsInteracting=>interaction!=null; public bool IsShuttingDown=>disposed;
    public Controller(Application app,string? settingsPath=null,bool useGpu=false,bool gpuPreview=false){
        this.app=app;this.useGpu=useGpu;this.gpuPreview=gpuPreview;store=new(settingsPath??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WinterDesk","settings.json"));Settings=store.Load();
        var resource=Application.GetResourceStream(new Uri("pack://application:,,,/WinterDesk.ico",UriKind.Absolute));
        icon=resource is null?(Drawing.Icon)Drawing.SystemIcons.Application.Clone():new Drawing.Icon(resource.Stream);
        tray=new Forms.NotifyIcon{Icon=icon,Text="Winter Desk",Visible=false};
        trayMenu=new Forms.ContextMenuStrip();
        var open=new Forms.ToolStripMenuItem("Open settings",null,(_,_)=>TogglePanel());
        var finish=new Forms.ToolStripMenuItem("Finish interaction",null,(_,_)=>Stop(true));
        var visibility=new Forms.ToolStripMenuItem("Show decorations",null,(_,_)=>{Settings.DecorationsVisible=!Settings.DecorationsVisible;Apply();});
        trayMenu.Items.Add(open);trayMenu.Items.Add(finish);trayMenu.Items.Add(new Forms.ToolStripSeparator());
        trayMenu.Items.Add(visibility);trayMenu.Items.Add(new Forms.ToolStripSeparator());
        trayMenu.Items.Add("Quit Winter Desk",null,(_,_)=>Quit());
        trayMenu.Opening+=(_,_)=>{
            open.Text=panel?.IsVisible==true?"Hide settings":"Open settings";
            finish.Enabled=IsInteracting;
            visibility.Checked=Settings.DecorationsVisible;
        };
        tray.ContextMenuStrip=trayMenu;
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)TogglePanel();};
        // Scene animation is lower priority than input; a late tick never queues catch-up frames.
        timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(40)};timer.Tick+=Tick;
        SystemEvents.DisplaySettingsChanged+=DisplayChanged;SystemEvents.SessionSwitch+=SessionChanged;SystemEvents.PowerModeChanged+=PowerChanged;
    }
    public void Start(bool showPanel){Reconcile(true);tray.Visible=true;ScheduleGreeting();timer.Start();if(showPanel)ShowPanel();}
    void TogglePanel(){if(disposed)return;if(panel?.IsVisible==true&&Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(panel).Handle).DeviceName==Forms.Screen.FromPoint(Forms.Cursor.Position).DeviceName)panel.Hide();else ShowPanel();}
    internal ControlPanel EnsurePanel(){if(panel==null){panel=new(this);panel.Closed+=(_,_)=>panel=null;}return panel;}
    public void ShowPanel()=>ShowPanel(true);
    void ShowPanel(bool fromPointer){
        if(disposed)return;Stop(false);var settings=EnsurePanel();
        Native.Monitor? target=null;
        if(fromPointer){
            var point=Forms.Cursor.Position;
            target=monitors.FirstOrDefault(m=>m.Bounds.Contains(point))??monitors.FirstOrDefault();
            if(target!=null&&EnabledMonitors.Any(m=>m.Identity.Key==target.Identity.Key))SelectDisplay(target.Identity.Key);
        }
        settings.Refresh();if(settings.WindowState==WindowState.Minimized)settings.WindowState=WindowState.Normal;
        if(target!=null)Native.CenterPanel(settings,target.Work);
        if(!settings.IsVisible)settings.Show();settings.Activate();
        if(target!=null){var work=target.Work;app.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{if(settings.IsVisible&&!disposed)Native.CenterPanel(settings,work);}));}
    }
    public void SelectDisplay(string key){if(!EnabledMonitors.Any(m=>m.Identity.Key==key))return;Stop(false);selected=key;Settings.PreferredDisplay=key;Persist();panel?.Refresh();}
    public void SetScope(DisplayScope scope){if(Settings.Scope==scope)return;Settings.Scope=scope;Reconcile(true);Persist();}
    public void Apply(){
        if(!Settings.DecorationsVisible)Stop(false);
        foreach(var layer in layers.Values){
            layer.Scene.InvalidateVisual();
            if(Settings.DecorationsVisible){if(!layer.IsVisible)layer.ShowPassive();}else layer.Hide();
        }
        ReconcileDeer();
        if(!Settings.DecorationsVisible||!Settings.FestiveGreeting){CloseGreeting();nextGreeting=0;}
        else if(nextGreeting==0)ScheduleGreeting();
        Persist();panel?.Refresh();
    }
    public void Persist()=>store.Save(Settings);
    public void ResetComposition(){if(selected is null)return;Stop(false);undo[selected]=Settings.ForDisplay(selected).Copy();Replace(DeskComposition.Festive());}
    public void Undress(){if(selected is null||Composition is null)return;Stop(false);undo[selected]=Composition.Copy();Composition.Ornaments.Clear();Composition.Garlands.Clear();Apply();panel?.Refresh();}
    public void Surprise(){if(selected is null||Composition is null)return;Stop(false);undo[selected]=Composition.Copy();Composition.Surprise(random);Apply();panel?.Refresh();}
    public void Undo(){if(selected!=null&&undo.Remove(selected,out var c))Replace(c);}
    void Replace(DeskComposition c){if(selected is null)return;Settings.Displays[selected]=c;if(layers.TryGetValue(selected,out var layer))layer.Scene.Composition=c;Apply();panel?.Refresh();}
    public void Begin(DeskMode mode,DeskTool tool,OrnamentColor col,bool multicolor=false){
        if(!Settings.DecorationsVisible||selected is null||!layers.TryGetValue(selected,out var window)||mode==DeskMode.Atmosphere)return;
        if(tool==DeskTool.Gifts&&!Settings.Presents)return;
        Stop(false);interaction=window;bool focused=window.Begin(mode,tool,col,multicolor);panel?.Hide();tray.Text="Winter Desk - interaction active";
        app.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{
            if(interaction!=window)return;
            if(!focused&&!window.OwnsForeground){Stop(false);ShowPanel();panel?.ShowNotice("Could not focus the selected screen. Try again.");}
        }));
    }
    public void Stop(bool showPanel){
        var old=interaction;interaction=null;if(old!=null){old.Finish();tray.Text="Winter Desk";}
        if(showPanel&&!disposed)ShowPanel(false);
    }
}
