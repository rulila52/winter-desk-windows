using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Drawing=System.Drawing;
using WinterDesk.Core;

namespace WinterDesk;
internal sealed class OverlayWindow : Window,IOverlayHost
{
    readonly Action<bool> end;
    bool interacting;
    public Native.Monitor Monitor {get;private set;}
    public SceneView Scene {get;}
    ISceneSurface IOverlayHost.Scene=>Scene;
    public OverlayWindow(Native.Monitor monitor,WinterSettings settings,DeskComposition c,Action changed,Action<bool> end){
        Monitor=monitor;this.end=end;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Width=100;Height=100;Title="Winter Desk scene";
        Scene=new(settings,c,changed);Content=Scene;Scene.IsHitTestVisible=false;
        SourceInitialized+=(_,_)=>{Native.SetPassive(this,false);Native.Place(this,Monitor.Work);};
        DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(IsVisible&&!interacting)Native.Place(this,Monitor.Work);}));
        PreviewKeyDown+=(_,e)=>{if(interacting&&e.Key==Key.Escape){e.Handled=true;end(true);}};
        Deactivated+=(_,_)=>{if(interacting)end(false);};
    }
    public void ShowPassive(){
        if(!IsVisible)Show();
        Native.SetPassive(this,false);Native.Place(this,Monitor.Work);
    }
    public void ChangeMonitor(Native.Monitor monitor){Monitor=monitor;if(IsVisible&&!interacting)Native.Place(this,monitor.Work);}
    public bool Begin(DeskMode mode,DeskTool tool,OrnamentColor col,bool multicolor=false){
        if(!IsVisible)ShowPassive();
        interacting=true;Scene.IsHitTestVisible=true;Scene.Configure(mode,tool,col,multicolor);
        Native.SetInteractive(this);bool result=Activate();
        Scene.Focus();Keyboard.Focus(Scene);return result;
    }
    public void Finish(){
        interacting=false;Scene.FinishGesture();Scene.Configure(DeskMode.Atmosphere,DeskTool.Ornament,OrnamentColor.Ruby);
        Scene.IsHitTestVisible=false;Native.SetPassive(this,false);
    }
    public bool OwnsForeground=>new WindowInteropHelper(this).Handle==Native.GetForegroundWindow();
    public void RefreshBottom(){if(!interacting&&IsVisible)Native.BottomIfPassive(this);}
}
internal class FloatingWindow : Window
{
    Drawing.Rectangle target;
    public FloatingWindow(FrameworkElement content,Drawing.Rectangle area){
        target=area;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        IsHitTestVisible=false;Focusable=false;WindowStartupLocation=WindowStartupLocation.Manual;
        Width=100;Height=100;Content=content;Title="Winter Desk passive effect";
        SourceInitialized+=(_,_)=>{Native.SetPassive(this,true);Native.Place(this,target,true);};
        DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(IsVisible)Native.Place(this,target,true);}));
    }
    public void Create(){Show();Native.SetPassive(this,true);Native.Place(this,target,true);}
    public void Place(Drawing.Rectangle area){if(target==area)return;target=area;Native.MoveFloating(this,area);}
}
internal sealed class DeerView:FrameworkElement
{
    public double Phase {get;set;}
    public bool FacingRight {get;set;}=true;
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);double s=Math.Min(ActualWidth/155,ActualHeight/125);
        if(s<=0)return;dc.PushTransform(new TranslateTransform(ActualWidth/2,ActualHeight-5));
        dc.PushTransform(new ScaleTransform(FacingRight?s:-s,-s));Art.Reindeer(dc,Phase);dc.Pop();dc.Pop();
    }
}
internal sealed class AboveDeer
{
    readonly DeerView view=new();
    readonly FloatingWindow window;
    Drawing.Rectangle area;
    double elapsed;
    public AboveDeer(Drawing.Rectangle work,bool reduced){
        area=work;window=new(view,Rect(reduced));window.Create();Tick(0,reduced);
    }
    Drawing.Rectangle Rect(bool reduce){
        int w=Math.Min(area.Width,Math.Clamp(area.Height/6,110,180)),h=Math.Min(area.Height,(int)(w*.80));
        int d=Math.Max(0,area.Width-w),x;
        double travel=Math.Max(1,d/45d),p=elapsed%(2*travel+3);
        bool forward=p<travel+1.5;
        double f=reduce?1:forward?Math.Clamp(p/travel,0,1):1-Math.Clamp((p-travel-1.5)/travel,0,1);
        x=area.Left+(int)(d*f);view.FacingRight=reduce?Art.FacesCenter(x+w/2d,area.Left+area.Width/2d):forward;return new(x,area.Bottom-h-4,w,h);
    }
    public void SetArea(Drawing.Rectangle r){area=r;}
    public void Tick(double dt,bool reduce){
        if(!reduce)elapsed+=dt;double oldPhase=view.Phase;bool oldFacing=view.FacingRight;
        view.Phase=reduce?0:elapsed*8;var rect=Rect(reduce);if(oldPhase!=view.Phase||oldFacing!=view.FacingRight)view.InvalidateVisual();window.Place(rect);
    }
    public void Close()=>window.Close();
}
internal static class GreetingWindow
{
    public static FloatingWindow Open(Drawing.Rectangle work){
        int w=Math.Min(900,Math.Max(1,work.Width-24)),h=Math.Min(190,Math.Max(1,work.Height-8));
        var window=new FloatingWindow(new GreetingView(),new Drawing.Rectangle(work.Left+(work.Width-w)/2,work.Top+(work.Height-h)/2,w,h));
        window.Create();return window;
    }
}
