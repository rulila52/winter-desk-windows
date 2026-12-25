using System;
using System.Linq;
using Microsoft.Win32;
using WinterDesk.Core;

namespace WinterDesk;
internal sealed partial class Controller
{
    void DisplayChanged(object? s,EventArgs e)=>app.Dispatcher.BeginInvoke(new Action(()=>Reconcile(false)));
    void SessionChanged(object? s,SessionSwitchEventArgs e)=>app.Dispatcher.BeginInvoke(new Action(()=>{Stop(false);CloseGreeting();}));
    void PowerChanged(object? s,PowerModeChangedEventArgs e)=>app.Dispatcher.BeginInvoke(new Action(()=>{Stop(false);CloseGreeting();Reconcile(false);}));
    void Reconcile(bool force){
        if(disposed)return;var current=Native.Screens();
        bool changed=force||current.Count!=monitors.Count||!current.SequenceEqual(monitors);
        if(!changed)return;
        Stop(false);CloseGreeting();monitors=current;
        var enabled=EnabledMonitors;var keep=enabled.Select(x=>x.Identity.Key).ToHashSet();
        foreach(var key in layers.Keys.Where(k=>!keep.Contains(k)).ToArray()){layers[key].Close();layers.Remove(key);}
        foreach(var m in enabled){
            var key=m.Identity.Key;
            if(layers.TryGetValue(key,out var existing)){existing.ChangeMonitor(m);continue;}
            var scene=new OverlayWindow(m,Settings,Settings.ForDisplay(key),Persist,Stop);
            layers[key]=scene;
        }
        selected=DisplayRouting.Select(enabled.Select(x=>x.Identity).ToArray(),Settings.PreferredDisplay);
        Apply();panel?.Refresh();
    }
    void ReconcileDeer(){
        var desired=Settings.DecorationsVisible&&Settings.WanderingReindeer&&Settings.ReindeerAboveWindows?EnabledMonitors:Array.Empty<Native.Monitor>();
        var keys=desired.Select(m=>m.Identity.Key).ToHashSet();
        foreach(var key in deer.Keys.Where(k=>!keys.Contains(k)).ToArray()){deer[key].Close();deer.Remove(key);}
        foreach(var m in desired){if(deer.TryGetValue(m.Identity.Key,out var d))d.SetArea(m.Work);else deer[m.Identity.Key]=new AboveDeer(m.Work,Settings.ReducedMotion);}
    }
    void Tick(object? sender,EventArgs e){
        if(disposed)return;
        double now=clock.Elapsed.TotalSeconds,dt=Math.Min(.1,Math.Max(0,now-lastTick));lastTick=now;
        if(interaction!=null&&!interaction.OwnsForeground)Stop(false);
        if(now-lastTopology>2){lastTopology=now;Reconcile(false);foreach(var x in layers.Values)x.RefreshBottom();}
        if(Settings.DecorationsVisible){foreach(var x in layers.Values)x.Scene.Advance(dt);foreach(var d in deer.Values)d.Tick(dt,Settings.ReducedMotion);}
        if(greeting!=null&&now>=greetingEnd)CloseGreeting();
        if(nextGreeting>0&&now>=nextGreeting&&Settings.DecorationsVisible&&Settings.FestiveGreeting){PreviewGreeting();ScheduleGreeting();}
    }
    void ScheduleGreeting()=>nextGreeting=Settings.FestiveGreeting?clock.Elapsed.TotalSeconds+random.Next(240,541):0;
    public void PreviewGreeting(){if(!Settings.DecorationsVisible)return;var m=EnabledMonitors.FirstOrDefault(x=>x.Identity.Key==selected);if(m==null)return;CloseGreeting();greeting=GreetingWindow.Open(m.Work);greetingEnd=clock.Elapsed.TotalSeconds+3.5;}
    public void ClearSnowballs(){foreach(var w in layers.Values)w.Scene.ClearEffects();}
    void CloseGreeting(){greeting?.Close();greeting=null;}
    public void Quit(){Dispose();app.Shutdown();}
    public void Dispose(){
        if(disposed)return;disposed=true;timer.Stop();Stop(false);CloseGreeting();
        SystemEvents.DisplaySettingsChanged-=DisplayChanged;SystemEvents.SessionSwitch-=SessionChanged;SystemEvents.PowerModeChanged-=PowerChanged;
        foreach(var d in deer.Values)d.Close();deer.Clear();foreach(var w in layers.Values)w.Close();layers.Clear();
        tray.Visible=false;tray.Dispose();trayMenu.Dispose();icon.Dispose();Persist();
    }
}
