using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;
using WinterDesk.Core;
using DPixelFormat=Vortice.DCommon.PixelFormat;
using DAlpha=Vortice.DCommon.AlphaMode;

namespace WinterDesk.Gpu;

internal sealed record BakedScene(byte[] Tree,byte[] Decor,SceneLayout Layout,(float X,float Y,OrnamentColor Color,int Index)[] Bulbs,double DpiScale);
internal sealed record SceneRequest(DeskComposition Composition,bool Presents,bool Backdrop,double DpiScale=1,DeskMode Mode=DeskMode.Atmosphere,DeskTool Tool=DeskTool.Ornament);

// WPF is used as an offscreen asset rasterizer for existing artwork only. It never owns
// a desktop window or submits animation frames. Static edits are baked on a separate STA
// worker and GPU textures swapped only when the latest full result is ready.
internal sealed class OriginalSceneAssets : IDisposable
{
    static readonly object AssetGate=new();
    readonly ID2D1DeviceContext dc;
    ID2D1Bitmap1 tree=null!,decor=null!;
    readonly ID2D1Bitmap1[] deer=new ID2D1Bitmap1[61],stars=new ID2D1Bitmap1[5];
    readonly ID2D1SolidColorBrush color;
    (float X,float Y,OrnamentColor Color,int Index)[] bulbs=[];
    SceneLayout layout;
    double dpiScale=1;
    readonly int width,height;
    public int AssetUploads{get;private set;}
    public static DeskComposition Sample(){
        var composition=DeskComposition.Festive();composition.Surprise(new Random(425));
        if(composition.Garlands.Count>0)composition.Garlands[0]=composition.Garlands[0] with{Multicolor=true};
        composition.Snowmen.Add(new SnowFigure(new DeskPoint(.75,.025),3));
        return composition;
    }
    public OriginalSceneAssets(ID2D1DeviceContext dc,int width,int height,SceneRequest request)
    {
        this.dc=dc;this.width=width;this.height=height;color=dc.CreateSolidColorBrush(new Color4(1,1,1,1));
        try{
            Adopt(BakeScene(width,height,request));
            for(int i=0;i<deer.Length;i++){
                int pose=i-30;deer[i]=Upload(155,125,BakePixels(155,125,d=>{d.PushTransform(new MatrixTransform(1,0,0,-1,77.5,120));Art.Reindeer(d,Math.Asin(pose/30d));d.Pop();}));
            }
            for(int i=0;i<stars.Length;i++){
                var col=(OrnamentColor)i;stars[i]=Upload(32,32,BakePixels(32,32,d=>Art.Star(d,16,16,12,col)));
            }
        }catch{Dispose();throw;}
    }
    public static BakedScene BakeScene(int width,int height,SceneRequest request)
    {
        var c=request.Composition;
        var layout=SceneLayout.CalculateScaled(width,height,request.DpiScale,c.Tree,c.Scale);
        void PushTree(DrawingContext d)=>d.PushTransform(new MatrixTransform(layout.Scale,0,0,-layout.Scale,layout.Left,layout.Baseline));
        byte[] treePixels=BakePixels(width,height,d=>{
            if(request.Backdrop)Art.Backdrop(d,width,height);
            PushTree(d);Art.Tree(d);
            foreach(var g in c.Garlands)Art.Garland(d,g,g.Tinsel?LightMode.Steady:LightMode.Off,0,false);
            d.Pop();
        });
        byte[] decorPixels=BakePixels(width,height,d=>{
            PushTree(d);
            foreach(var o in c.Ornaments)Art.Ornament(d,o);
            if(request.Presents){
                var colors=new[]{OrnamentColor.Ruby,OrnamentColor.Ice,OrnamentColor.Green};
                for(int i=0;i<3;i++){var pos=Art.TreeLocal(SceneInteraction.GiftPositions[i]);Art.Gift(d,pos.X,pos.Y,colors[i]);}
            }
            d.Pop();
            foreach(var figure in c.Snowmen){
                var p=layout.PixelPoint(figure.Point);double fs=Math.Min(request.DpiScale,height/680d),half=45*fs,full=180*fs;
                d.PushTransform(new MatrixTransform(fs,0,0,-fs,Math.Clamp(p.X,half,Math.Max(half,width-half)),Math.Clamp(p.Y,full,Math.Max(full,height-10))));Art.Snowman(d,figure.Stage);d.Pop();
            }
            if(request.Mode!=DeskMode.Atmosphere){
                double dpi=request.DpiScale;d.PushTransform(new ScaleTransform(dpi,dpi));
                var label=request.Mode+"  /  "+request.Tool+"   |   Esc to finish";
                var ft=new FormattedText(label,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),13,Brushes.White,1);
                d.DrawRoundedRectangle(Art.Ink(.04,.12,.19,.88),null,new System.Windows.Rect(16,16,ft.Width+28,32),12,12);
                d.DrawText(ft,new System.Windows.Point(30,23));d.Pop();
            }
        });
        var list=new List<(float,float,OrnamentColor,int)>();
        foreach(var g in c.Garlands.Where(g=>!g.Tinsel)){
            var p=g.Points.Select(Art.TreeLocal).ToArray();double next=0,run=0;int index=0;
            for(int i=1;i<p.Length;i++){
                double len=(p[i]-p[i-1]).Length;if(len<.001)continue;
                while(next<=run+len){
                    var q=p[i-1]+(p[i]-p[i-1])*Math.Clamp((next-run)/len,0,1);
                    list.Add(((float)(layout.Left+q.X*layout.Scale),(float)(layout.Baseline-q.Y*layout.Scale),GarlandLighting.ColorFor(g,index),index++));next+=16;
                }
                run+=len;
            }
        }
        return new BakedScene(treePixels,decorPixels,layout,list.ToArray(),request.DpiScale);
    }
    static byte[] BakePixels(int w,int h,Action<DrawingContext> render)
    {
        byte[] pixels=new byte[checked(w*h*4)];
        lock(AssetGate){
            var visual=new DrawingVisual();
            using(var drawing=visual.RenderOpen())render(drawing);
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);bitmap.CopyPixels(pixels,w*4,0);
        }
        return pixels;
    }
    ID2D1Bitmap1 Upload(int w,int h,byte[] pixels)
    {
        var handle=GCHandle.Alloc(pixels,GCHandleType.Pinned);
        try{
            var uploaded=dc.CreateBitmap(new SizeI(w,h),handle.AddrOfPinnedObject(),(uint)(w*4),
                new BitmapProperties1(new DPixelFormat(Format.B8G8R8A8_UNorm,DAlpha.Premultiplied),96,96,BitmapOptions.None));
            AssetUploads++;return uploaded;
        }finally{handle.Free();}
    }
    public void Adopt(BakedScene scene)
    {
        var t=Upload(width,height,scene.Tree);
        ID2D1Bitmap1 d;
        try{d=Upload(width,height,scene.Decor);}catch{t.Dispose();throw;}
        tree?.Dispose();decor?.Dispose();tree=t;decor=d;
        layout=scene.Layout;bulbs=scene.Bulbs;dpiScale=scene.DpiScale;
    }
    void Fill(float x,float y,float radius,Color4 c){color.Color=c;dc.FillEllipse(new Vortice.Direct2D1.Ellipse(new Vector2(x,y),radius,radius),color);}
    void Bitmap(ID2D1Bitmap1 bitmap,float left,float top,float w,float h,float opacity=1){
        dc.DrawBitmap(bitmap,new Vortice.RawRectF(left,top,left+w,top+h),opacity,InterpolationMode.Linear,null,null);
    }
    public void Draw(double time,bool reduced,LightMode lights,bool reindeer)
    {
        Bitmap(tree,0,0,width,height);
        float s=(float)layout.Scale;
        if(lights!=LightMode.Off)foreach(var (x,y,col,index) in bulbs){
            var source=((SolidColorBrush)Art.Paint(col)).Color;
            float pulse=(float)GarlandLighting.Brightness(lights,reduced,time,index);
            Fill(x,y,9*s,new Color4(source.R/255f,source.G/255f,source.B/255f,.16f*pulse));
            Fill(x,y,3.8f*s,new Color4(source.R/255f,source.G/255f,source.B/255f,.10f+.90f*pulse));
            Fill(x-s,y-s,1.2f*s,new Color4(1,1,1,pulse));
        }
        Bitmap(decor,0,0,width,height);
        if(!reindeer)return;
        double ds=Math.Clamp(height/dpiScale/900d,.4,.85)*dpiScale,margin=Math.Min(width/2d,80*ds),distance=Math.Max(0,width-2*margin),travel=distance/42;
        double period=Math.Max(2,2*travel+3),phase=time%period;bool facingRight=phase<travel+1.5;
        double fraction=travel<.01?0:facingRight?Math.Clamp(phase/travel,0,1):1-Math.Clamp((phase-travel-1.5)/travel,0,1);
        double dx=reduced?width-margin:margin+distance*fraction;
        int pose=reduced?30:(int)Math.Round(Math.Sin(time*8)*30)+30;
        float dw=(float)(155*ds),dh=(float)(125*ds),left=(float)dx-dw/2,top=height-12-dh;
        if(reduced?Art.FacesCenter(dx,width/2d):facingRight)Bitmap(deer[pose],left,top,dw,dh);
        else{dc.Transform=Matrix3x2.CreateScale(-1,1,new Vector2((float)dx,0));Bitmap(deer[pose],left,top,dw,dh);dc.Transform=Matrix3x2.Identity;}
    }
    public void DrawEffect(float x,float y,double age,bool gift,bool reduced)
    {
        if(gift){
            float fade=(float)Math.Clamp(1-age/2.3,0,1);
            for(int i=0;i<12;i++){
                double angle=i*Math.PI/6,travel=reduced?22:14+age*(30+i%3*12);
                float ex=x+(float)(Math.Cos(angle)*travel),ey=y+(float)(Math.Sin(angle)*travel-(reduced?0:age*16));
                float sz=17+i%3*2;Bitmap(stars[i%5],ex-sz/2,ey-sz/2,sz,sz,fade);
            }
        }else{
            double t=reduced?1:Math.Clamp(age/.45,0,1);
            if(t<1){float ey=(float)(height-12+(y-(height-12))*t-Math.Sin(t*Math.PI)*130);Fill(x,ey,10,new Color4(1,1,1,1));return;}
            float fade=(float)Math.Clamp((4.6-age)/2,0,1);
            for(int i=0;i<12;i++){double a=i*Math.PI/6,r=8+i%4*4;Fill(x+(float)(Math.Cos(a)*r),y+(float)(Math.Sin(a)*r),4+i%3,new Color4(.94f,.98f,1,.9f*fade));}
        }
    }
    public DeskPoint TreeSample=>layout.TreePixel(new DeskPoint(.5,.4));
    public void Dispose(){tree?.Dispose();decor?.Dispose();foreach(var b in deer)b?.Dispose();foreach(var b in stars)b?.Dispose();color.Dispose();}
}

// A bounded latest-state mailbox: only one pending and one completed snapshot. Stale
// completions are discarded, and the UI/render threads never synchronously wait for a bake.
internal sealed class SceneAssetBaker:IDisposable
{
    readonly int width,height;
    readonly object gate=new();
    readonly AutoResetEvent wake=new(false);
    readonly CancellationTokenSource stop=new();
    readonly Thread worker;
    (SceneRequest Request,long Generation)? pending;
    BakedScene? completed;
    long generation;
    Exception? error;
    public SceneAssetBaker(int width,int height){
        this.width=width;this.height=height;
        worker=new Thread(Run){Name="Winter Desk static asset baker",IsBackground=true};
        worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }
    public void Submit(SceneRequest request){
        lock(gate){pending=(request,++generation);completed=null;}
        wake.Set();
    }
    public BakedScene? Take(){
        lock(gate){
            if(error!=null)throw new InvalidOperationException("Static asset bake failed",error);
            var current=completed;completed=null;return current;
        }
    }
    void Run(){
        try{
            while(!stop.IsCancellationRequested){
                if(WaitHandle.WaitAny([stop.Token.WaitHandle,wake])==0)break;
                (SceneRequest Request,long Generation)? job;
                lock(gate){job=pending;pending=null;}
                if(job is not {} j)continue;
                var baked=OriginalSceneAssets.BakeScene(width,height,j.Request);
                lock(gate){if(j.Generation==generation)completed=baked;}
            }
        }catch(Exception e){lock(gate)error=e;}
    }
    public void Dispose(){
        stop.Cancel();wake.Set();
        if(worker.Join(TimeSpan.FromSeconds(5))){wake.Dispose();stop.Dispose();}
    }
}
