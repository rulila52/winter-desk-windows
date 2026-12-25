using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using WinterDesk.Core;
using FeatureLevel=Vortice.Direct3D.FeatureLevel;
using PixelFormat=Vortice.DCommon.PixelFormat;
using D2Alpha=Vortice.DCommon.AlphaMode;

namespace WinterDesk.Gpu;

internal sealed record FrameOptions(bool Visible,double Density,bool Snowfall,bool ReducedMotion,LightMode Lights,bool Deer);

// One independent GPU worker per monitor. Main UI/Win32 window owns the HWND and input;
// no synchronous render calls, waits or WPF rendering on the controller dispatcher.
internal sealed class SceneRenderer : IDisposable
{
    readonly nint hwnd;
    readonly int width,height;
    readonly SceneRequest initial;
    readonly Action<string> failure;
    readonly bool hiddenTest;
    volatile bool ready,completed;
    volatile string? lastError;
    int frames,adoptions;
    public bool Ready=>ready;
    public bool Completed=>completed;
    public string? LastError=>lastError;
    public int Frames=>Volatile.Read(ref frames);
    public int Adoptions=>Volatile.Read(ref adoptions);
    readonly Thread worker;
    readonly CancellationTokenSource stop=new();
    readonly AutoResetEvent changed=new(false);
    readonly ConcurrentQueue<(float X,float Y,bool Gift)> incoming=new();
    volatile FrameOptions options;
    SceneRequest? pending;
    int clearEffects,disposed;
    readonly record struct Effect(float X,float Y,bool Gift,double Start);
    [DllImport("user32.dll")]static extern nint MonitorFromWindow(nint hwnd,uint flags);
    public SceneRenderer(nint hwnd,int width,int height,SceneRequest initial,FrameOptions initialOptions,Action<string> failure,bool hiddenTest=false)
    {
        this.hwnd=hwnd;this.width=Math.Max(1,width);this.height=Math.Max(1,height);
        this.initial=initial;options=initialOptions;this.failure=failure;this.hiddenTest=hiddenTest;
        worker=new Thread(Run){Name="Winter Desk GPU display renderer",IsBackground=true};
        worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }
    void Signal(){if(Volatile.Read(ref disposed)!=0)return;try{changed.Set();}catch(ObjectDisposedException){}}
    public void Publish(SceneRequest request){Interlocked.Exchange(ref pending,request);Signal();}
    public void Update(FrameOptions state){if(options==state)return;options=state;Signal();}
    public void AddEffect(float x,float y,bool gift){if(incoming.Count<28)incoming.Enqueue((x,y,gift));Signal();}
    public void Clear(){Interlocked.Exchange(ref clearEffects,1);Signal();}
    public void Dispose(){
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        try{stop.Cancel();changed.Set();}catch(ObjectDisposedException){}
        // UI must not wait on rendering/driver work. Run's finally releases own resources.
    }
    void Run(){
        try{Render();}
        catch(Exception ex){lastError=ex.ToString();if(Volatile.Read(ref disposed)==0)failure(lastError);}
        finally{Interlocked.Exchange(ref disposed,1);changed.Dispose();stop.Dispose();completed=true;}
    }
    static IDXGIAdapter1? AdapterForWindow(IDXGIFactory2 factory,nint hwnd)
    {
        nint monitor=MonitorFromWindow(hwnd,2);
        for(uint i=0;factory.EnumAdapters1(i,out var adapter).Success;i++){
            if(adapter==null)break;
            if((adapter.Description1.Flags&AdapterFlags.Software)!=0){adapter.Dispose();continue;}
            bool matches=false;
            for(uint j=0;adapter.EnumOutputs(j,out var output).Success;j++){
                if(output==null)break;
                using(output){if(output.Description.Monitor==monitor){matches=true;break;}}
            }
            if(matches)return adapter;
            adapter.Dispose();
        }
        return null;
    }
    void Render()
    {
        using var factory=DXGI.CreateDXGIFactory2<IDXGIFactory2>(false);
        using var targetAdapter=AdapterForWindow(factory,hwnd);
        D3D11.D3D11CreateDevice(targetAdapter,targetAdapter==null?DriverType.Hardware:DriverType.Unknown,DeviceCreationFlags.BgraSupport,
            [FeatureLevel.Level_11_1,FeatureLevel.Level_11_0],out var d3d,out _,out var d3Context).CheckError();
        using var device=d3d!;using var immediate=d3Context!;
        using var dxgi=device.QueryInterface<IDXGIDevice>();
        var desc=new SwapChainDescription1((uint)width,(uint)height,Format.B8G8R8A8_UNorm,false,Usage.RenderTargetOutput,2,Scaling.Stretch,SwapEffect.FlipSequential,AlphaMode.Premultiplied,hiddenTest?SwapChainFlags.None:SwapChainFlags.FrameLatencyWaitableObject);
        using var chain=factory.CreateSwapChainForComposition(device,desc);
        using var chain2=chain.QueryInterface<IDXGISwapChain2>();if(!hiddenTest)chain2.MaximumFrameLatency=1;
        using var pacing=new EventWaitHandle(false,EventResetMode.AutoReset);
        if(!hiddenTest)pacing.SafeWaitHandle=new SafeWaitHandle(chain2.FrameLatencyWaitableObject,true);
        if(!hiddenTest&&pacing.SafeWaitHandle.IsInvalid)throw new InvalidOperationException("GPU frame latency handle unavailable");
        using var comp=DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi);
        comp.CreateTargetForHwnd(hwnd,true,out var target).CheckError();using var rootTarget=target!;
        comp.CreateVisual(out var rv).CheckError();using var root=rv!;
        comp.CreateVisual(out var v).CheckError();using var visual=v!;
        visual.SetContent(chain).CheckError();root.AddVisual(visual,true,null).CheckError();rootTarget.SetRoot(root).CheckError();comp.Commit().CheckError();
        using var d2d=D2D1.D2D1CreateDevice(dxgi);
        using var snow=new RetainedSnow(comp,root,d2d,width,height);
        using var draw=d2d.CreateDeviceContext(DeviceContextOptions.None);
        using var buffer=chain.GetBuffer<IDXGISurface>(0);
        using var bitmap=draw.CreateBitmapFromDxgiSurface(buffer,new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm,D2Alpha.Premultiplied),96,96,BitmapOptions.Target|BitmapOptions.CannotDraw));
        draw.Target=bitmap;
        using var assets=new OriginalSceneAssets(draw,width,height,initial);
        using var baker=new SceneAssetBaker(width,height);ready=true;
        var effects=new List<Effect>();
        var watch=Stopwatch.StartNew();
        WaitHandle[] idle=[stop.Token.WaitHandle,changed],active=[stop.Token.WaitHandle,pacing,changed];
        var previous=options;double last=0,time=0;
        bool dirty=true,awaitingBake=false;
        while(!stop.IsCancellationRequested)
        {
            var o=options;
            double now=watch.Elapsed.TotalSeconds,dt=Math.Clamp(now-last,0,.25);last=now;
            if(o.Visible&&!o.ReducedMotion)time+=dt;
            if(Interlocked.Exchange(ref pending,null) is {} request){baker.Submit(request);awaitingBake=true;}
            if(baker.Take() is {} baked){assets.Adopt(baked);Interlocked.Increment(ref adoptions);dirty=true;awaitingBake=false;}
            if(o!=previous){dirty=true;previous=o;}
            if(Interlocked.Exchange(ref clearEffects,0)!=0){effects.Clear();while(incoming.TryDequeue(out _)){}dirty=true;}
            while(incoming.TryDequeue(out var e)){if(effects.Count>=28)effects.RemoveAt(0);effects.Add(new(e.X,e.Y,e.Gift,now));dirty=true;}
            if(effects.RemoveAll(e=>now-e.Start>(e.Gift?2.3:4.6))>0)dirty=true;
            int density=o.Visible&&o.Snowfall&&!o.ReducedMotion?(int)Math.Clamp(24+o.Density*150*width/1440,24,280):0;
            snow.Update(density,density>0,time);
            if(!o.Visible){
                if(WaitHandle.WaitAny(idle,awaitingBake?30:250)==0)break;
                continue;
            }
            bool animated=(!o.ReducedMotion&&(o.Lights==LightMode.Twinkle||o.Deer))||effects.Count>0;
            if(!dirty&&!animated){
                if(WaitHandle.WaitAny(idle,awaitingBake?30:250)==0)break;
                continue;
            }
            // Never wait on DXGI from the control/UI dispatcher. A slower or occluded display
            // cannot stall the frame workers for other displays.
            int signal=hiddenTest?WaitHandle.WaitTimeout:WaitHandle.WaitAny(active,1000);
            if(hiddenTest){if(stop.Token.WaitHandle.WaitOne(16))break;}else{if(signal==0)break;if(signal==2||signal==WaitHandle.WaitTimeout)continue;}
            draw.BeginDraw();draw.Clear(new Color4(0,0,0,0));
            assets.Draw(time,o.ReducedMotion,o.Lights,o.Deer);
            foreach(var e in effects)assets.DrawEffect(e.X,e.Y,now-e.Start,e.Gift,o.ReducedMotion);
            draw.EndDraw().CheckError();
            chain.Present(hiddenTest?0u:1u,PresentFlags.None).CheckError();Interlocked.Increment(ref frames);dirty=false;
        }
        draw.Target=null;
    }
}
