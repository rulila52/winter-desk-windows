using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Windows.Forms;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using Vortice;
using WinterDesk.Core;
using PixelFormat=Vortice.DCommon.PixelFormat;
using D2Alpha=Vortice.DCommon.AlphaMode;
using FeatureLevel=Vortice.Direct3D.FeatureLevel;

namespace WinterDesk.GpuProbe;

// Deliberately separate proof-of-concept, not the production Winter Desk app.
// No window is shown without --preview.
internal static class Program
{
    [STAThread] static int Main(string[] args)
    {
        bool preview=args.Contains("--preview"),dual=args.Contains("--dual");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using var cancel=new CancellationTokenSource();
        var state=new ProbeState{Retained=!args.Contains("--draw-snow"),RetainedOnly=args.Contains("--retained-only"),Scenario=args.Contains("--scenario"),WinterScene=args.Contains("--winter-scene")};
        using var ui=new ProbeContext(preview,dual,state,cancel);
        Application.Run(ui);
        cancel.Cancel();
        ui.Join();
        string report=ui.Report();
        Console.WriteLine(report);
        string log=Path.Combine(Path.GetTempPath(),"winter-desk-gpu-probe.txt");
        File.WriteAllText(log,report);
        return ui.Failed?1:0;
    }
}
internal sealed class ProbeState
{
    public volatile int Density=180;
    public volatile bool Moving=true;
        public bool Retained,RetainedOnly,Scenario,WinterScene;
    public volatile bool Presents=true,Backdrop,ReducedMotion,Reindeer=true;
    public volatile LightMode Lights=LightMode.Twinkle;
    public DeskMode Mode=DeskMode.Play;
    public DeskTool Tool=DeskTool.Snowball;
    public OrnamentColor Color=OrnamentColor.Ruby;
    public bool Multicolor;
}
internal sealed class SurfaceForm : Form
{
    public SurfaceForm(Rectangle bounds)
    {
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;Bounds=bounds;
    }
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;p.ExStyle|=0x200000|0x80|0x08000000;return p;}
    } // WS_EX_NOREDIRECTIONBITMAP, TOOLWINDOW, NOACTIVATE (not WS_EX_LAYERED)
    protected override bool ShowWithoutActivation=>true;
    protected override void OnPaintBackground(PaintEventArgs e){} // Native compositor owns the client pixels
    protected override void OnPaint(PaintEventArgs e){}
}
internal sealed class ProbeContext : ApplicationContext
{
    readonly List<SurfaceForm> surfaces=[];
    readonly List<RenderWorker> workers=[];
    readonly List<ProbeSceneHost> sceneHosts=[];
    ProbeSceneHost? selectedHost;
    readonly System.Windows.Forms.Timer heartbeat=new(){Interval=16};
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly List<double> uiGaps=[],queueDelays=[];
    readonly System.Threading.Timer queueProbe;
    int probePending;
    readonly bool preview;
    readonly CancellationTokenSource cancel;
    readonly Form? panel;
    double last;
    int scenarioStep;
    public ProbeContext(bool preview,bool dual,ProbeState settings,CancellationTokenSource c)
    {
        this.preview=preview;cancel=c;
        var screens=Screen.AllScreens;
        var pointer=Screen.FromPoint(Cursor.Position);
        // Hidden tests exercise 1920x1080 and 1080x1920 surfaces even on one physical monitor;
        // preview uses real work-area locations and is deliberately only a small test window.
        var bounds=preview
            ? (dual?screens: new[]{pointer}).Select(s=>new Rectangle(s.WorkingArea.X+30,s.WorkingArea.Y+80,Math.Min(900,s.WorkingArea.Width-60),Math.Min(600,s.WorkingArea.Height-120))).ToArray()
            : dual?new[]{new Rectangle(0,0,1920,1080),new Rectangle(0,0,1080,1920)}:new[]{new Rectangle(0,0,1920,1080)};
        foreach(var b in bounds){
            var surface=new SurfaceForm(b);surfaces.Add(surface);
            var worker=new RenderWorker(surface.Handle,b.Width,b.Height,preview,settings,c.Token);workers.Add(worker);
                        if(settings.WinterScene){
                var host=new ProbeSceneHost(surface,worker,settings);sceneHosts.Add(host);
                host.Selected=()=>selectedHost=host;selectedHost??=host;
            }
            if(preview)surface.Show();
        }
        if(preview){
            panel=new Form{Text="Winter Desk GPU probe — not production",Width=480,Height=settings.WinterScene?630:245,StartPosition=FormStartPosition.CenterScreen};
            var lay=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(12)};
            var label=new Label{AutoSize=true,Text="Independent UI + GPU worker | move, resize and open menus"};
            var density=new TrackBar{Minimum=24,Maximum=280,Value=settings.Density,Width=360};
            density.ValueChanged+=(_,_)=>settings.Density=density.Value;
            var moving=new CheckBox{Text="Animate",Checked=true,AutoSize=true};moving.CheckedChanged+=(_,_)=>settings.Moving=moving.Checked;
            var menu=new ContextMenuStrip();menu.Items.Add("Test context menu");menu.Items.Add("Pause rendering",null,(_,_)=>moving.Checked=false);
            var button=new Button{Text="Open test menu",AutoSize=true};button.Click+=(_,_)=>menu.Show(button,new Point(0,button.Height));
            var quit=new Button{Text="Finish and save diagnostics",AutoSize=true};quit.Click+=(_,_)=>ExitThread();
            lay.Controls.Add(label);lay.Controls.Add(density);lay.Controls.Add(moving);lay.Controls.Add(button);
            if(settings.WinterScene){
                ComboBox Choices(string caption,Array values,object selected){
                    lay.Controls.Add(new Label{Text=caption,AutoSize=true});
                    var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=340};
                    foreach(var item in values)box.Items.Add(item);
                    box.SelectedItem=selected;lay.Controls.Add(box);return box;
                }
                var mode=Choices("Mode",Enum.GetValues<DeskMode>(),settings.Mode);
                var tool=Choices("Tool",new[]{DeskTool.Snowball,DeskTool.Snowman,DeskTool.Gifts},settings.Tool);
                var colors=Choices("Color",Enum.GetValues<OrnamentColor>(),settings.Color);
                var lights=Choices("Lights",Enum.GetValues<LightMode>(),settings.Lights);
                mode.SelectedValueChanged+=(_,_)=>{
                    foreach(var h in sceneHosts)h.Finish();
                    settings.Mode=(DeskMode)mode.SelectedItem!;
                    tool.Items.Clear();
                    var tools=settings.Mode==DeskMode.Decorate?new[]{DeskTool.Ornament,DeskTool.Lights,DeskTool.Tinsel,DeskTool.Star,DeskTool.MoveTree,DeskTool.Erase}:new[]{DeskTool.Snowball,DeskTool.Snowman,DeskTool.Gifts};
                    foreach(var item in tools)tool.Items.Add(item);tool.SelectedIndex=0;
                };
                tool.SelectedValueChanged+=(_,_)=>{if(tool.SelectedItem is DeskTool chosen){foreach(var h in sceneHosts)h.Finish();settings.Tool=chosen;}};
                colors.SelectedValueChanged+=(_,_)=>{foreach(var h in sceneHosts)h.Finish();settings.Color=(OrnamentColor)colors.SelectedItem!;};
                lights.SelectedValueChanged+=(_,_)=>settings.Lights=(LightMode)lights.SelectedItem!;
                void Check(string title,bool initial,Action<bool> apply){
                    var cb=new CheckBox{Text=title,Checked=initial,AutoSize=true};cb.CheckedChanged+=(_,_)=>apply(cb.Checked);lay.Controls.Add(cb);
                }
                Check("Multicolor lights",false,v=>{foreach(var h in sceneHosts)h.Finish();settings.Multicolor=v;});
                Check("Presents",settings.Presents,v=>{settings.Presents=v;foreach(var h in sceneHosts)h.Publish();});
                Check("Winter backdrop",settings.Backdrop,v=>{settings.Backdrop=v;foreach(var h in sceneHosts)h.Publish();});
                Check("Reindeer",settings.Reindeer,v=>settings.Reindeer=v);
                Check("Reduce motion",settings.ReducedMotion,v=>settings.ReducedMotion=v);
                var actions=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Width=395};
                void ActionButton(string title,Action<ProbeSceneHost> action){var b=new Button{Text=title,AutoSize=true};b.Click+=(_,_)=>{if(selectedHost is {} h)action(h);};actions.Controls.Add(b);}
                ActionButton("Surprise",h=>h.Surprise());ActionButton("Undress",h=>h.Undress());
                ActionButton("Reset",h=>h.Reset());ActionButton("Undo",h=>h.Undo());ActionButton("Clear effects",h=>h.ClearEffects());
                lay.Controls.Add(actions);
            }
            lay.Controls.Add(quit);
            panel.Controls.Add(lay);panel.FormClosed+=(_,_)=>ExitThread();panel.Show();
        }
        heartbeat.Tick+=(_,_)=>{
            double now=clock.Elapsed.TotalMilliseconds;
            if(last>0&&uiGaps.Count<30000)uiGaps.Add(now-last);
            last=now;
            if(!preview&&settings.Scenario){
                if(scenarioStep==0&&now>=1000){settings.Density=280;if(settings.WinterScene)sceneHosts[0].Surprise();scenarioStep++;}
                else if(scenarioStep==1&&now>=2000){settings.Moving=false;scenarioStep++;}
                else if(scenarioStep==2&&now>=3000){settings.Density=180;settings.Moving=true;scenarioStep++;}
            }
            if(workers.Any(x=>x.Failed)||(!preview&&now>=(settings.WinterScene?10000:4500)))ExitThread();
        };
        // A WM_TIMER interval is quantized by the OS timer. Measure actual UI queue
        // responsiveness separately by posting one timestamped callback at a time.
        queueProbe=new System.Threading.Timer(_=>{
            if(cancel.IsCancellationRequested||Interlocked.Exchange(ref probePending,1)!=0)return;
            long stamp=Stopwatch.GetTimestamp();
            try{surfaces[0].BeginInvoke(new Action(()=>{
                if(queueDelays.Count<30000)queueDelays.Add(Stopwatch.GetElapsedTime(stamp).TotalMilliseconds);
                Interlocked.Exchange(ref probePending,0);
            }));}catch(InvalidOperationException){Interlocked.Exchange(ref probePending,0);}
        },null,20,20);
        heartbeat.Start();
        foreach(var w in workers)w.Start();
    }
    protected override void ExitThreadCore()
    {
        heartbeat.Stop();cancel.Cancel();queueProbe.Dispose();base.ExitThreadCore();
    }
    public void Join(){foreach(var w in workers)w.Join();foreach(var s in surfaces)s.Dispose();panel?.Dispose();heartbeat.Dispose();}
    public bool Failed=>workers.Any(x=>x.Failed);
    public string Report()=>$"Winter Desk hardware compositor POC | {(preview?"VISIBLE":"HIDDEN (not display presentation)")}\nUI WM_TIMER intervals: {Stats.Summary(uiGaps)} | posted queue delay: {Stats.Summary(queueDelays)}\n"+string.Join("\n",workers.Select(w=>w.Report()));
}
internal static class Stats
{
    public static string Summary(List<double> values){
        if(values.Count==0)return "no samples";
        var a=values.Order().ToArray();
        return $"n={a.Length}, mean={a.Average():F2}ms, p95={a[(int)Math.Ceiling(.95*a.Length)-1]:F2}ms, max={a[^1]:F2}ms";
    }
}
internal sealed class RenderWorker
{
    readonly nint hwnd;readonly int width,height;readonly bool visible;readonly ProbeState state;readonly CancellationToken cancel;
    readonly ConcurrentQueue<(float X,float Y,bool Gift)> incoming=new();
    readonly List<(float X,float Y,bool Gift,double Start)> effects=[];
    SceneRequest? pendingScene;
    int clearEffects,sceneSubmissions,sceneAdoptions;
    readonly Thread thread;readonly List<double> intervals=[],costs=[],presentCosts=[];
    volatile bool failed;string? error;
    string adapter="not initialized";bool readbackPassed;int frames,occluded,statsSamples,retainedVisuals,retainedCommits,assetUploads;uint firstPresent,lastPresent,firstRefresh,lastRefresh;
    public bool Failed=>failed;
    public RenderWorker(nint hwnd,int width,int height,bool visible,ProbeState state,CancellationToken cancel)
    {
        this.hwnd=hwnd;this.width=width;this.height=height;this.visible=visible;this.state=state;this.cancel=cancel;
        thread=new Thread(Run){Name="Winter Desk GPU render worker",IsBackground=true};
        thread.SetApartmentState(state.WinterScene?ApartmentState.STA:ApartmentState.MTA);
    }
    public void Publish(SceneRequest request)=>Interlocked.Exchange(ref pendingScene,request);public void ClearEffects()=>Interlocked.Exchange(ref clearEffects,1); public void AddEffect(float x,float y,bool gift){if(incoming.Count<28)incoming.Enqueue((x,y,gift));} public void Start()=>thread.Start();
    public void Join(){if(!thread.Join(TimeSpan.FromSeconds(8))){error="Render worker did not stop in 8 seconds";failed=true;}}
    public string Report()=> $"{width}x{height} | adapter {adapter} | GPU pixel readback={readbackPassed}, accepted Present calls={frames}, retained snow visuals={retainedVisuals}, retained scene updates={retainedCommits}, original assets uploaded={assetUploads}, static requests/adopted={sceneSubmissions}/{sceneAdoptions}, occluded={occluded}, statistics samples={statsSamples}, present counter delta={lastPresent-firstPresent}, refresh delta={lastRefresh-firstRefresh}\n  frame intervals {Stats.Summary(intervals)} | draw+submit {Stats.Summary(costs)} | Present wait {Stats.Summary(presentCosts)}"+(error==null?"":"\n  ERROR: "+error);
    void Run()
    {
        try{
            Render();
            if(!visible){
                if(!readbackPassed)throw new Exception("GPU pixel readback was not verified");
                if(state.RetainedOnly&&frames!=1)throw new Exception("Retained-only mode must not submit per-frame swap chain draws");
                if(!state.RetainedOnly&&frames<120)throw new Exception("Unexpectedly low number of GPU submissions");
                if(state.WinterScene&&sceneSubmissions>0&&sceneAdoptions==0)throw new Exception("No completed static edits adopted");if(state.Retained&&state.Scenario&&(retainedCommits<4||retainedVisuals!=180))throw new Exception("Retained density/pause/resume scenario failed");
            }
        }catch(Exception e){error=e.ToString();failed=true;}
    }
    sealed class NativeWait : WaitHandle
    {
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
        static extern nint CreateWaitableTimerEx(nint attributes,string? name,uint flags,uint access);
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]static extern bool SetWaitableTimer(nint handle,ref long due,int period,nint callback,nint arg,bool resume);
        public NativeWait(nint handle){if(handle==0)throw new InvalidOperationException("Native waitable handle unavailable");SafeWaitHandle=new SafeWaitHandle(handle,true);}
        public static NativeWait HighResolution(){
            nint handle=CreateWaitableTimerEx(0,null,2,0x1F0003);
            if(handle==0)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return new NativeWait(handle);
        }
        public void SetRelative(double seconds){
            long due=-Math.Max(1,(long)(seconds*10000000));
            if(!SetWaitableTimer(SafeWaitHandle.DangerousGetHandle(),ref due,0,0,0,false))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
    }
    void Render()
    {
        // Explicit genuine hardware driver; do not silently substitute WARP.
        D3D11.D3D11CreateDevice(null,DriverType.Hardware,DeviceCreationFlags.BgraSupport,[FeatureLevel.Level_11_1,FeatureLevel.Level_11_0],out var d3d,out var feature,out var d3Context).CheckError();
        using var device=d3d!;using var immediate=d3Context!;
        using var dxgi=device.QueryInterface<IDXGIDevice>();dxgi.GetAdapter(out var a).CheckError();using var gpu=a!;adapter=gpu.Description.Description+" "+feature;
        using var factory=DXGI.CreateDXGIFactory2<IDXGIFactory2>(false);
        var desc=new SwapChainDescription1((uint)width,(uint)height,Format.B8G8R8A8_UNorm,false,Usage.RenderTargetOutput,2,Scaling.Stretch,SwapEffect.FlipSequential,AlphaMode.Premultiplied,visible?SwapChainFlags.FrameLatencyWaitableObject:SwapChainFlags.None);
                using var chain=factory.CreateSwapChainForComposition(device,desc);
        using var chain2=chain.QueryInterface<IDXGISwapChain2>();
        using var pacing=visible?new NativeWait(chain2.FrameLatencyWaitableObject):NativeWait.HighResolution();
        if(visible)chain2.MaximumFrameLatency=1;
        WaitHandle[] waitHandles=[cancel.WaitHandle,pacing];
        using var comp=DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi);
        comp.CreateTargetForHwnd(hwnd,true,out var target).CheckError();using var rootTarget=target!;
        comp.CreateVisual(out var v).CheckError();using var visual=v!;
                visual.SetContent(chain).CheckError();
        comp.CreateVisual(out var rv).CheckError();using var root=rv!;
        root.AddVisual(visual,true,null).CheckError();rootTarget.SetRoot(root).CheckError();comp.Commit().CheckError();
                using var d2d=D2D1.D2D1CreateDevice(dxgi);
        using var retained=state.Retained?new RetainedSnow(comp,root,d2d,width,height,state.WinterScene?visual:null):null;
        using var draw=d2d.CreateDeviceContext(DeviceContextOptions.None);
        using var buffer=chain.GetBuffer<IDXGISurface>(0);
        using var bitmap=draw.CreateBitmapFromDxgiSurface(buffer,new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm,D2Alpha.Premultiplied),96,96,BitmapOptions.Target|BitmapOptions.CannotDraw));
        draw.Target=bitmap;
                using var assets=state.WinterScene?new OriginalSceneAssets(draw,width,height,new SceneRequest(OriginalSceneAssets.Sample(),state.Presents,state.Backdrop)):null;
        using var baker=state.WinterScene?new SceneAssetBaker(width,height):null;assetUploads=assets?.AssetUploads??0;
        using var snow=draw.CreateSolidColorBrush(new Color4(.94f,.99f,1,.75f));
        using var gold=draw.CreateSolidColorBrush(new Color4(1,.75f,.2f,.9f));
        using var green=draw.CreateSolidColorBrush(new Color4(.06f,.34f,.18f,.9f));
        var rng=new Random(425);
        var particles=Enumerable.Range(0,280).Select(_=>(X:rng.NextSingle(),Y:rng.NextSingle(),Speed:.035f+rng.NextSingle()*.09f,Radius:.7f+rng.NextSingle()*2.2f,Drift:rng.NextSingle()*.02f-.01f)).ToArray();
        var watch=Stopwatch.StartNew();double previous=0,next=0,sceneTime=0;
        while(!cancel.IsCancellationRequested)
        {
            if(state.RetainedOnly&&frames>0){
                if(cancel.WaitHandle.WaitOne(50))break;
                double stamp=watch.Elapsed.TotalSeconds;
                if(state.Moving)sceneTime+=Math.Max(0,stamp-previous);previous=stamp;
                if(retained?.Update(state.ReducedMotion?0:state.Density,state.Moving&&!state.ReducedMotion,sceneTime)==true)retainedCommits++;
                retainedVisuals=retained?.Count??0;
                continue;
            }
            if(visible){
                int result=WaitHandle.WaitAny(waitHandles,1000);
                if(result==0)break;if(result==WaitHandle.WaitTimeout)continue; // Occluded/minimized; don't busy-loop.
            }else{
                double wait=next-watch.Elapsed.TotalSeconds;
                if(wait>0){pacing.SetRelative(wait);if(WaitHandle.WaitAny(waitHandles)==0)break;}
                next+=1d/60;if(next<watch.Elapsed.TotalSeconds)next=watch.Elapsed.TotalSeconds+1d/60;
            }
            double now=watch.Elapsed.TotalSeconds;
            if(frames>0&&intervals.Count<30000)intervals.Add((now-previous)*1000);
            if(state.Moving)sceneTime+=Math.Clamp(now-previous,0,.25);previous=now;
            if(retained?.Update(state.ReducedMotion?0:state.Density,state.Moving&&!state.ReducedMotion,sceneTime)==true)retainedCommits++;
            retainedVisuals=retained?.Count??0;
            long start=Stopwatch.GetTimestamp();
            if(baker!=null){
                if(Interlocked.Exchange(ref pendingScene,null) is {} request){baker.Submit(request);sceneSubmissions++;}
                if(baker.Take() is {} baked){assets!.Adopt(baked);assetUploads=assets.AssetUploads;sceneAdoptions++;}
            }
            draw.BeginDraw();draw.Clear(state.WinterScene?new Color4(0,0,0,0):new Color4(.04f,.10f,.20f,.30f));
            int count=state.Retained||state.ReducedMotion?0:state.Density;
            for(int i=0;i<count;i++){
                var f=particles[i];float x=(float)((f.X+f.Drift*sceneTime%1+1)%1*width),y=(float)((f.Y+f.Speed*sceneTime)%1*height);
                draw.FillEllipse(new Ellipse(new Vector2(x,y),f.Radius,f.Radius),snow);
            }
            // Representative foreground motion, not the final Winter Desk assets.
            float cx=width*.6f,cy=height*.5f;
            if(assets!=null){
                assets.Draw(sceneTime,!state.Moving||state.ReducedMotion,state.Lights,state.Reindeer);if(Interlocked.Exchange(ref clearEffects,0)!=0){effects.Clear();while(incoming.TryDequeue(out _)){} }
                while(incoming.TryDequeue(out var e)){if(effects.Count>=28)effects.RemoveAt(0);effects.Add((e.X,e.Y,e.Gift,now));}
                if(!visible&&frames%40==0){if(effects.Count>=28)effects.RemoveAt(0);effects.Add((width*.5f,height*.5f,frames%80==0,now));}
                effects.RemoveAll(e=>now-e.Start>(e.Gift?2.3:4.6));
                foreach(var e in effects)assets.DrawEffect(e.X,e.Y,now-e.Start,e.Gift,!state.Moving||state.ReducedMotion);
            }else if(!state.RetainedOnly)for(int i=0;i<36;i++){float phase=(float)(i*Math.PI/18+sceneTime*1.6);float r=25+i%5*11;draw.FillEllipse(new Ellipse(new Vector2(cx+MathF.Cos(phase)*r,cy+MathF.Sin(phase)*r),3,3),gold);}
            if(assets==null&&!state.RetainedOnly)draw.FillEllipse(new Ellipse(new Vector2(30+(float)(sceneTime*80%Math.Max(1,width-60)),height-30),24,14),green);
            draw.EndDraw().CheckError();
            if(!visible&&frames==0){
                // Validate actual GPU pixels for the premultiplied-alpha surface, not just commands.
                using var texture=buffer.QueryInterface<ID3D11Texture2D>();
                var stagingDesc=texture.Description;
                stagingDesc.Usage=ResourceUsage.Staging;stagingDesc.BindFlags=BindFlags.None;
                stagingDesc.CPUAccessFlags=CpuAccessFlags.Read;stagingDesc.MiscFlags=ResourceOptionFlags.None;
                using var staging=device.CreateTexture2D(stagingDesc);
                immediate.CopyResource(staging,texture);
                immediate.Map(staging,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None,out var mapped).CheckError();
                try{
                    int x=0,y=0;uint row=mapped.RowPitch;
                    int alpha=Marshal.ReadByte(mapped.DataPointer,y*(int)row+x*4+3);
                    int blue=Marshal.ReadByte(mapped.DataPointer,y*(int)row+x*4);
                    if((state.WinterScene?alpha!=0:alpha<65||alpha>90)||blue>alpha)throw new Exception($"Unexpected premultiplied GPU BGRA: alpha={alpha} blue={blue}");
                    if(assets!=null){
                        var sample=assets.TreeSample;
                        int treeAlpha=Marshal.ReadByte(mapped.DataPointer,(int)sample.Y*(int)row+(int)sample.X*4+3);
                        if(treeAlpha<180)throw new Exception($"Original tree GPU pixel missing: alpha={treeAlpha}");
                    }else if(!state.RetainedOnly){
                        int sx=(int)(cx+25*Math.Cos(sceneTime*1.6)),sy=(int)(cy+25*Math.Sin(sceneTime*1.6));
                        int starAlpha=Marshal.ReadByte(mapped.DataPointer,sy*(int)row+sx*4+3);
                        if(starAlpha<180)throw new Exception($"GPU foreground pixel missing: alpha={starAlpha}");
                    }
                    readbackPassed=true;
                }finally{immediate.Unmap(staging,0);}
            }
            if(costs.Count<30000)costs.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            start=Stopwatch.GetTimestamp();
            var present=chain.Present(visible?1u:0u,PresentFlags.None);present.CheckError();
            if(present.Code==0x087A0001)occluded++; // DXGI_STATUS_OCCLUDED
            frames++;
            if(presentCosts.Count<30000)presentCosts.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            if(chain.GetFrameStatistics(out var stats).Success&&stats.PresentCount>0&&stats.PresentRefreshCount>0){
                if(statsSamples==0){firstPresent=stats.PresentCount;firstRefresh=stats.PresentRefreshCount;}
                lastPresent=stats.PresentCount;lastRefresh=stats.PresentRefreshCount;statsSamples++;
            }
        }
        draw.Target=null;
    }
}

internal sealed class RetainedSnow : IDisposable
{
    const int SpriteSize=8,Max=280;
    readonly IDCompositionDevice comp;
    readonly IDCompositionVisual parent;
    readonly IDCompositionVisual? before;
    readonly IDCompositionSurface sprite;
    readonly IDCompositionVisual[] visuals=new IDCompositionVisual[Max];
    readonly (float x,float y,float speed)[] flakes=new (float,float,float)[Max];
    readonly int height;
    bool? moving;
    public int Count{get;private set;}
    public RetainedSnow(IDCompositionDevice comp,IDCompositionVisual parent,ID2D1Device d2d,int width,int height,IDCompositionVisual? before=null)
    {
        this.comp=comp;this.parent=parent;this.height=height;this.before=before;
        comp.CreateSurface(SpriteSize,SpriteSize,Format.B8G8R8A8_UNorm,AlphaMode.Premultiplied,out var surface).CheckError();
        sprite=surface!;
        try{
            // The returned allocation may be an atlas; draw only inside the returned offset.
            using var dxgi=sprite.BeginDraw<IDXGISurface>(null,out var offset);
            try{

                using var dc=d2d.CreateDeviceContext(DeviceContextOptions.None);
                using var bitmap=dc.CreateBitmapFromDxgiSurface(dxgi,new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm,D2Alpha.Premultiplied),96,96,BitmapOptions.Target|BitmapOptions.CannotDraw));
                using var brush=dc.CreateSolidColorBrush(new Color4(.94f,.99f,1,.75f));
                dc.Target=bitmap;dc.BeginDraw();
                dc.PushAxisAlignedClip(new RawRectF(offset.X,offset.Y,offset.X+SpriteSize,offset.Y+SpriteSize),AntialiasMode.Aliased);
                dc.Clear(new Color4(0,0,0,0));
                dc.FillEllipse(new Ellipse(new Vector2(offset.X+4,offset.Y+4),2.3f,2.3f),brush);
                dc.PopAxisAlignedClip();dc.EndDraw().CheckError();dc.Target=null;
            }finally{sprite.EndDraw().CheckError();}
            var rng=new Random(425);
            // Every visual shares one 8x8 premultiplied sprite. DWM advances each animation.
            for(int i=0;i<Max;i++){
                comp.CreateVisual(out var v).CheckError();visuals[i]=v!;
                flakes[i]=(rng.NextSingle()*width,rng.NextSingle()*height,35+rng.NextSingle()*90);
                visuals[i].SetContent(sprite).CheckError();visuals[i].SetOffsetX(flakes[i].x).CheckError();
            }
        }catch{Dispose();throw;}
    }
    void Configure(int index,bool animate,double elapsed)
    {
        var f=flakes[index];var v=visuals[index];
        float y=(float)((f.y+elapsed*f.speed+SpriteSize)%(height+SpriteSize*2)-SpriteSize);
        if(!animate){v.SetOffsetY(y).CheckError();return;}
        double duration=(height+SpriteSize*2)/f.speed,first=Math.Max(.000001,(height+SpriteSize-y)/f.speed);
        comp.CreateAnimation(out var animation).CheckError();using var a=animation!;
        a.AddCubic(0,y,f.speed,0,0).CheckError();
        a.AddCubic(first,-SpriteSize,f.speed,0,0).CheckError();
        a.AddRepeat(first+duration,duration).CheckError();
        v.SetOffsetY(a).CheckError();
    }
    public bool Update(int density,bool animate,double elapsed)
    {
        density=Math.Clamp(density,0,Max);
        if(density==Count&&moving==animate)return false;
        int previous=Count;
        for(int i=density;i<previous;i++)parent.RemoveVisual(visuals[i]).CheckError();
        for(int i=previous;i<density;i++){parent.AddVisual(visuals[i],before==null,before).CheckError();Configure(i,animate,elapsed);}
        if(moving!=animate)for(int i=0;i<Math.Min(previous,density);i++)Configure(i,animate,elapsed);
        Count=density;moving=animate;comp.Commit().CheckError();return true;
    }
    public void Dispose()
    {
        for(int i=0;i<Count;i++)parent.RemoveVisual(visuals[i]);
        foreach(var v in visuals)v?.Dispose();sprite.Dispose();
    }
}
