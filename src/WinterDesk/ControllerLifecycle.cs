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
    void Reconcile(bool force,System.Collections.Generic.IReadOnlyList<Native.Monitor>? snapshot=null){
        if(disposed)return;if(snapshot==null)topologyGeneration++;var current=snapshot??Native.Screens();
        bool changed=force||current.Count!=monitors.Count||!current.SequenceEqual(monitors);
        if(!changed)return;
        Stop(false);CloseGreeting();monitors=current;
        var enabled=EnabledMonitors;var keep=enabled.Select(x=>x.Identity.Key).ToHashSet();
        foreach(var key in layers.Keys.Where(k=>!keep.Contains(k)).ToArray()){layers[key].Close();layers.Remove(key);}
        foreach(var m in enabled){
            var key=m.Identity.Key;
                        if(layers.TryGetValue(key,out var existing)){
                if(existing is GpuOverlayWindow&&existing.Monitor.Work.Size!=m.Work.Size){existing.Close();layers.Remove(key);}
                else{existing.ChangeMonitor(m);continue;}
            }
            IOverlayHost scene=useGpu?new GpuOverlayWindow(m,Settings,Settings.ForDisplay(key),Persist,Stop,error=>GpuFailed(key,error)):new OverlayWindow(m,Settings,Settings.ForDisplay(key),Persist,Stop);
            layers[key]=scene;
        }
        selected=DisplayRouting.Select(enabled.Select(x=>x.Identity).ToArray(),Settings.PreferredDisplay);
        Apply();panel?.Refresh();
    }
    void GpuFailed(string key,string error){
        if(disposed||!layers.TryGetValue(key,out var current)||current is not GpuOverlayWindow)return;
        // Never leave an invisible input-capturing window after renderer/device failure.
        Stop(false);var monitor=current.Monitor;current.Close();
        layers[key]=new OverlayWindow(monitor,Settings,Settings.ForDisplay(key),Persist,Stop);
        if(Settings.DecorationsVisible)layers[key].ShowPassive();
        panel?.ShowNotice("GPU renderer unavailable on "+monitor.Identity.Candidate.Label+". Using the stable renderer on that display.");
        try{System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"winter-desk-gpu-error.txt"),error+Environment.NewLine);}catch{}
    }
    void ReconcileDeer(){
        var desired=Settings.DecorationsVisible&&Settings.WanderingReindeer&&Settings.ReindeerAboveWindows?EnabledMonitors:Array.Empty<Native.Monitor>();
        var keys=desired.Select(m=>m.Identity.Key).ToHashSet();
        foreach(var key in deer.Keys.Where(k=>!keys.Contains(k)).ToArray()){deer[key].Close();deer.Remove(key);}
        foreach(var m in desired){if(deer.TryGetValue(m.Identity.Key,out var d))d.SetArea(m.Work);else deer[m.Identity.Key]=new AboveDeer(m.Work,Settings.ReducedMotion);}
    }
    void QueueTopologyCheck(){
        if(disposed||topologyPending)return;
        topologyPending=true;long generation=topologyGeneration;
        _=System.Threading.Tasks.Task.Run(Native.Screens).ContinueWith(t=>{
            if(t.IsFaulted){_ = t.Exception;}
            if(app.Dispatcher.HasShutdownStarted||app.Dispatcher.HasShutdownFinished)return;
            app.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
                topologyPending=false;
                if(disposed||generation!=topologyGeneration||!t.IsCompletedSuccessfully)return;
                Reconcile(false,t.Result);
                foreach(var x in layers.Values)x.RefreshBottom();
            }));
        },System.Threading.Tasks.TaskScheduler.Default);
    }
    void Tick(object? sender,EventArgs e){
        if(disposed)return;
        double now=clock.Elapsed.TotalSeconds,dt=Math.Min(.25,Math.Max(0,now-lastTick));lastTick=now;
        if(interaction!=null&&!interaction.OwnsForeground)Stop(false);
        if(now-lastTopology>5){lastTopology=now;QueueTopologyCheck();}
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
