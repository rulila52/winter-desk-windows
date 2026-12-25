using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;
using WinterDesk.Core;
using WPoint=System.Windows.Point;
using WRect=System.Windows.Rect;
using WSize=System.Windows.Size;
using WBrush=System.Windows.Media.Brush;
using DPixelFormat=Vortice.DCommon.PixelFormat;
using DAlpha=Vortice.DCommon.AlphaMode;

namespace WinterDesk.GpuProbe;

// WPF is used only as an offscreen asset rasterizer for the existing artwork. It never
// owns a desktop window or submits animation frames; all textures are uploaded once.
internal sealed class OriginalSceneAssets : IDisposable
{
    static readonly object AssetGate=new();
    readonly ID2D1DeviceContext dc;
    readonly ID2D1Bitmap1 tree,decor;
    readonly ID2D1Bitmap1[] deer=new ID2D1Bitmap1[61],stars=new ID2D1Bitmap1[5];
    readonly ID2D1SolidColorBrush color;
    readonly (float x,float y,OrnamentColor col,int index)[] bulbs;
    readonly SceneLayout layout;
    readonly int width,height;
    readonly DeskComposition composition;
    public int AssetUploads{get;private set;}
    public OriginalSceneAssets(ID2D1DeviceContext dc,int width,int height,bool backdrop=false)
    {
        this.dc=dc;this.width=width;this.height=height;
        composition=DeskComposition.Festive();composition.Surprise(new Random(425));
        if(composition.Garlands.Count>0)composition.Garlands[0]=composition.Garlands[0] with{Multicolor=true};
        // Actual layout and saved-data geometry are shared with the old scene.
        layout=SceneLayout.Calculate(width,height,composition.Tree,composition.Scale);
        color=dc.CreateSolidColorBrush(new Color4(1,1,1,1));
        tree=Upload(width,height,d=>{
            if(backdrop)Art.Backdrop(d,width,height);
            PushTree(d);Art.Tree(d);
            foreach(var g in composition.Garlands)Art.Garland(d,g,g.Tinsel?LightMode.Steady:LightMode.Off,0,false);
            d.Pop();
        });
        decor=Upload(width,height,d=>{
            PushTree(d);
            foreach(var o in composition.Ornaments)Art.Ornament(d,o);
            foreach(var (p,c) in new[]{(new DeskPoint(.23,.015),OrnamentColor.Ruby),(new DeskPoint(.50,.012),OrnamentColor.Ice),(new DeskPoint(.78,.015),OrnamentColor.Green)}){
                var pos=Art.TreeLocal(p);Art.Gift(d,pos.X,pos.Y,c);
            }
            d.Pop();
            foreach(var figure in composition.Snowmen){
                var p=layout.PixelPoint(figure.Point);double fs=Math.Min(1,height/680d),half=45*fs,full=180*fs;
                d.PushTransform(new MatrixTransform(fs,0,0,-fs,Math.Clamp(p.X,half,Math.Max(half,width-half)),Math.Clamp(p.Y,full,Math.Max(full,height-10))));Art.Snowman(d,figure.Stage);d.Pop();
            }
            // Representative existing snowman, using the original 3-step art.
            d.PushTransform(new MatrixTransform(.7,0,0,-.7,width*.75,height-15));Art.Snowman(d,3);d.Pop();
        });
        var list=new List<(float,float,OrnamentColor,int)>();
        foreach(var g in composition.Garlands.Where(g=>!g.Tinsel)){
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
        bulbs=list.ToArray();
        // Bake the original bounded deer pose atlas and star sprites once, not every frame.
        for(int i=0;i<deer.Length;i++){
            int pose=i-30;deer[i]=Upload(155,125,d=>{d.PushTransform(new MatrixTransform(1,0,0,-1,77.5,120));Art.Reindeer(d,Math.Asin(pose/30d));d.Pop();});
        }
        for(int i=0;i<stars.Length;i++){
            var col=(OrnamentColor)i;stars[i]=Upload(32,32,d=>Art.Star(d,16,16,12,col));
        }
    }
    void PushTree(DrawingContext d)=>d.PushTransform(new MatrixTransform(layout.Scale,0,0,-layout.Scale,layout.Left,layout.Baseline));
    ID2D1Bitmap1 Upload(int w,int h,Action<DrawingContext> render)
    {
        byte[] pixels=new byte[checked(w*h*4)];
        lock(AssetGate){
            var visual=new DrawingVisual();
            using(var drawing=visual.RenderOpen())render(drawing);
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);bitmap.CopyPixels(pixels,w*4,0);
        }
        var handle=GCHandle.Alloc(pixels,GCHandleType.Pinned);
        try{
            var uploaded=dc.CreateBitmap(new SizeI(w,h),handle.AddrOfPinnedObject(),(uint)(w*4),
                new BitmapProperties1(new DPixelFormat(Format.B8G8R8A8_UNorm,DAlpha.Premultiplied),96,96,BitmapOptions.None));
            AssetUploads++;return uploaded;
        }finally{handle.Free();}
    }
    void Fill(float x,float y,float radius,Color4 c){color.Color=c;dc.FillEllipse(new Vortice.Direct2D1.Ellipse(new Vector2(x,y),radius,radius),color);}
    void Bitmap(ID2D1Bitmap1 bitmap,float left,float top,float w,float h,float opacity=1){
        dc.DrawBitmap(bitmap,new Vortice.RawRectF(left,top,left+w,top+h),opacity,InterpolationMode.Linear,null,null);
    }
    public void Draw(double time,bool reduced)
    {
        Bitmap(tree,0,0,width,height);
        float s=(float)layout.Scale;
        foreach(var (x,y,col,index) in bulbs){
            var source=((SolidColorBrush)Art.Paint(col)).Color;
            float pulse=(float)GarlandLighting.Brightness(LightMode.Twinkle,reduced,time,index);
            Fill(x,y,9*s,new Color4(source.R/255f,source.G/255f,source.B/255f,.16f*pulse));
            Fill(x,y,3.8f*s,new Color4(source.R/255f,source.G/255f,source.B/255f,.10f+.90f*pulse));
            Fill(x-s,y-s,1.2f*s,new Color4(1,1,1,pulse));
        }
        Bitmap(decor,0,0,width,height);
        double ds=Math.Clamp(height/900d,.4,.85),margin=Math.Min(width/2d,80*ds),distance=Math.Max(0,width-2*margin),travel=distance/42;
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
    public void Dispose(){tree.Dispose();decor.Dispose();foreach(var b in deer)b?.Dispose();foreach(var b in stars)b?.Dispose();color.Dispose();}
}
