using System;
using System.Collections.Generic;
using System.Windows.Threading;
using WinterDesk.Core;
using WinterDesk.Gpu;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace WinterDesk;

// Explicit native no-redirection HWND. The experimental renderer never uses a layered WPF
// surface. Passive input is fail-closed on GPU failure; physical cross-process click-through
// is an acceptance gate before this opt-in backend becomes the default.
internal sealed class GpuOverlayWindow : IOverlayHost
{
    readonly PassiveForm window;
    readonly GpuSceneSurface scene;
    readonly Action<bool> end;
    readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
    bool interacting,closing,finishing,failed;
    public Native.Monitor Monitor {get;private set;}
    public ISceneSurface Scene=>scene;
    public bool IsVisible=>window.Visible;
    public bool OwnsForeground=>!closing&&window.IsHandleCreated&&window.Handle==Native.GetForegroundWindow();
    public GpuOverlayWindow(Native.Monitor monitor,WinterSettings settings,DeskComposition c,Action changed,Action<bool> end,Action<string> failure)
    {
        Monitor=monitor;this.end=end;
        window=new PassiveForm{StartPosition=Forms.FormStartPosition.Manual,Bounds=monitor.Work};
        scene=new GpuSceneSurface(settings,c,changed,()=>window.DeviceDpi/96d,()=>Monitor.Work.Size,
            error=>dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(()=>{
                if(closing)return;
                failed=true;Finish();window.Hide();failure(error);
            })));
        window.MouseDown+=(_,e)=>{
            if(!interacting||e.Button!=Forms.MouseButtons.Left)return;
            var result=scene.Press(e.X,e.Y);
            if(result.Capture)window.Capture=true;
        };
        window.MouseMove+=(_,e)=>{if(interacting&&e.Button==Forms.MouseButtons.Left)scene.Drag(e.X,e.Y);};
        window.MouseUp+=(_,e)=>{if(interacting&&e.Button==Forms.MouseButtons.Left)FinishGesture();};
        window.MouseCaptureChanged+=(_,_)=>{if(interacting&&!window.Capture&&!finishing)FinishGesture();};
        window.KeyDown+=(_,e)=>{if(interacting&&e.KeyCode==Forms.Keys.Escape){e.Handled=true;e.SuppressKeyPress=true;end(true);}};
        window.Deactivate+=(_,_)=>{if(interacting&&!closing)end(false);};
        window.DpiChanged+=(_,_)=>{if(!closing){scene.InvalidateVisual();if(window.Visible&&!interacting)Native.Place(window.Handle,Monitor.Work);}};
    }
    void FinishGesture(){
        if(finishing)return;finishing=true;
        try{scene.FinishGesture();if(window.Capture)window.Capture=false;}finally{finishing=false;}
    }
    // Test the actual native renderer/host on a hidden HWND, never show a desktop overlay.
    internal SceneRenderer StartHiddenForTest(){
        var h=window.Handle;scene.Show(h,true);return scene.RendererForTest!;
    }
    public void ShowPassive(){
        if(closing||failed)return;
        window.Interactive=false;
        var handle=window.Handle;
        Native.SetPassive(handle,false);Native.Place(handle,Monitor.Work);
        if(!window.Visible)window.Show();
        Native.SetPassive(handle,false);Native.Place(handle,Monitor.Work);
        scene.Show(handle);
    }
    public void Hide(){if(closing)return;Finish();scene.Hide();window.Hide();}
    public void ChangeMonitor(Native.Monitor monitor){
        Monitor=monitor;if(window.Visible&&!interacting)Native.Place(window.Handle,monitor.Work);
        scene.InvalidateVisual();
    }
    public bool Begin(DeskMode mode,DeskTool tool,OrnamentColor col,bool multicolor=false){
        if(closing||failed)return false;
        if(!window.Visible)ShowPassive();
        interacting=true;window.Interactive=true;scene.Configure(mode,tool,col,multicolor);
        Native.SetInteractive(window.Handle);window.Activate();window.Focus();
        return OwnsForeground;
    }
    public void Finish(){
        interacting=false;FinishGesture();scene.Configure(DeskMode.Atmosphere,DeskTool.Ornament,OrnamentColor.Ruby,false);
        window.Interactive=false;
        if(window.IsHandleCreated)Native.SetPassive(window.Handle,false);
    }
    public void RefreshBottom(){if(!interacting&&window.Visible)Native.BottomIfPassive(window.Handle);}
    public void Close(){
        if(closing)return;closing=true;interacting=false;
        FinishGesture();scene.Dispose();window.Hide();window.Dispose();
    }
    sealed class PassiveForm:Forms.Form
    {
        public bool Interactive;
        public PassiveForm(){
            FormBorderStyle=Forms.FormBorderStyle.None;ShowInTaskbar=false;
            KeyPreview=true;AutoScaleMode=Forms.AutoScaleMode.None;
            Text="Winter Desk GPU scene";
        }
        protected override Forms.CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x200000|0x80|0x08000000|0x20;return p;}
        }
        protected override bool ShowWithoutActivation=>!Interactive;
        protected override void OnPaintBackground(Forms.PaintEventArgs e){}
        protected override void OnPaint(Forms.PaintEventArgs e){}
        protected override void WndProc(ref Forms.Message m){
            if(!Interactive){
                if(m.Msg==0x84){m.Result=new IntPtr(-1);return;} // HTTRANSPARENT
                if(m.Msg==0x21){m.Result=new IntPtr(3);return;} // MA_NOACTIVATE
            }
            base.WndProc(ref m);
        }
    }
}

internal sealed class GpuSceneSurface:ISceneSurface,IDisposable
{
    readonly WinterSettings settings;
    readonly Action changed;
    readonly Func<double> dpi;
    readonly Func<Drawing.Size> size;
    readonly Action<string> failure;
    readonly SceneInteraction interaction=new();
    SceneRenderer? renderer;
    DeskComposition composition;
    DeskMode mode=DeskMode.Atmosphere;
    DeskTool tool=DeskTool.Ornament;
    OrnamentColor color;
    bool multicolor,visible,disposed;
    int? lastFingerprint;
    public DeskComposition Composition{get=>composition;set{composition=value;lastFingerprint=null;}}
    public GpuSceneSurface(WinterSettings settings,DeskComposition c,Action changed,Func<double> dpi,Func<Drawing.Size> size,Action<string> failure){
        this.settings=settings;composition=c;this.changed=changed;this.dpi=dpi;this.size=size;this.failure=failure;
    }
    SceneLayout Layout(){var s=size();return SceneLayout.CalculateScaled(s.Width,s.Height,dpi(),composition.Tree,composition.Scale);}
    FrameOptions Options()=>new(visible&&settings.DecorationsVisible,settings.SnowfallDensity,settings.Snowfall,settings.ReducedMotion,settings.Lights,settings.WanderingReindeer&&!settings.ReindeerAboveWindows);
    SceneRequest Snapshot(){
        var clone=composition.Copy();
        if(interaction.Stroke.Count>1)clone.Garlands.Add(new Garland([..interaction.Stroke],color,tool==DeskTool.Tinsel,multicolor));
        return new SceneRequest(clone,settings.Presents,settings.WinterBackdrop,dpi(),mode,tool);
    }
    int Fingerprint(){
        var hash=new HashCode();hash.Add(composition.Tree);hash.Add(composition.Scale);hash.Add(settings.Presents);hash.Add(settings.WinterBackdrop);hash.Add(dpi());hash.Add(mode);hash.Add(tool);
        foreach(var o in composition.Ornaments)hash.Add(o);
        foreach(var g in composition.Garlands){hash.Add(g.Color);hash.Add(g.Tinsel);hash.Add(g.Multicolor);foreach(var p in g.Points)hash.Add(p);}
        foreach(var s in composition.Snowmen)hash.Add(s);
        if(interaction.Stroke.Count>1){hash.Add(color);hash.Add(multicolor);foreach(var p in interaction.Stroke)hash.Add(p);}
        return hash.ToHashCode();
    }
    internal SceneRenderer? RendererForTest=>renderer;public void Show(nint hwnd,bool hiddenTest=false){
        if(disposed)return;visible=true;
        if(renderer==null){var s=size();renderer=new SceneRenderer(hwnd,s.Width,s.Height,Snapshot(),Options(),failure,hiddenTest);lastFingerprint=Fingerprint();}
        InvalidateVisual();
    }
    public void Hide(){visible=false;renderer?.Update(Options());}
    public void Configure(DeskMode mode,DeskTool tool,OrnamentColor color,bool multicolor){
        this.mode=mode;this.tool=tool;this.color=color;this.multicolor=tool==DeskTool.Lights&&multicolor;InvalidateVisual();
    }
    void Save(){composition.Sanitize();changed();InvalidateVisual();}
    public SceneGesture Press(double x,double y){
        var result=interaction.Press(composition,Layout(),mode,tool,color,settings.Presents,x,y);
        if(result.Persist)Save();
        if(result.Effect!=SceneEffectKind.None)renderer?.AddEffect((float)x,(float)y,result.Effect==SceneEffectKind.Gift);
        return result;
    }
    public void Drag(double x,double y){if(mode==DeskMode.Decorate&&interaction.Drag(composition,Layout(),x,y))InvalidateVisual();}
    public void FinishGesture(){
        bool active=interaction.Active;
        if(interaction.Finish(composition,tool,color,multicolor))Save();else if(active)InvalidateVisual();
    }
    public void InvalidateVisual(){
        if(renderer==null||disposed)return;renderer.Update(Options());
        int fp=Fingerprint();if(lastFingerprint==fp)return;lastFingerprint=fp;renderer.Publish(Snapshot());
    }
    public bool Advance(double dt)=>false; // native renderer owns animation pacing
    public void ClearEffects()=>renderer?.Clear();
    public void Dispose(){if(disposed)return;disposed=true;renderer?.Dispose();renderer=null;}
}
