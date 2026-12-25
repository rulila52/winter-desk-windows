using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using WinterDesk.Core;

namespace WinterDesk;
internal sealed partial class SceneView : FrameworkElement
{
    readonly Random random=new();
    readonly List<Flake> flakes=[];
    readonly List<SceneEffect> effects=[];
    readonly List<DeskPoint> stroke=[];
    bool strokeEnded, movingTree;
    int ornamentIndex=-1;
    Vector offset;
    double time;
    readonly Action changed;
    Size backdropSize;
    DrawingGroup? backdropDrawing;
    readonly DrawingVisual snowLayer=new(),treeLayer=new(),garlandLayer=new(),decorLayer=new(),deerLayer=new(),effectLayer=new(),hudLayer=new();
    readonly VisualCollection visualLayers;
    double lastLightRedraw, lastSnowRedraw;
    internal int SnowRedrawCount {get;private set;}
    internal int StaticRedrawCount {get;private set;}
    protected override int VisualChildrenCount=>visualLayers?.Count??0;
    protected override Visual GetVisualChild(int index)=>visualLayers[index];
    static readonly OrnamentColor[] GiftColors=[OrnamentColor.Ruby,OrnamentColor.Ice,OrnamentColor.Green];
    public DeskComposition Composition {get;set;}
    public WinterSettings Settings {get;}
    public DeskMode Mode {get;private set;}
    public DeskTool Tool {get;private set;}
    public OrnamentColor Color {get;private set;}
    public bool Multicolor {get;private set;}
    static readonly DeskPoint[] GiftPositions=[new(.23,.015),new(.50,.012),new(.78,.015)];
    readonly record struct Flake(double X,double Y,double Speed,double Radius,double Drift);
    readonly record struct SceneEffect(Point Start,Point End,double Age,bool Gift);
    public SceneView(WinterSettings settings,DeskComposition composition,Action changed){
        Settings=settings;Composition=composition;this.changed=changed;Focusable=true;ClipToBounds=true;
        SnapsToDevicePixels=false; visualLayers=new VisualCollection(this){snowLayer,treeLayer,garlandLayer,decorLayer,deerLayer,effectLayer,hudLayer};
        LostMouseCapture+=(_,_)=>{if(Mode==DeskMode.Decorate)FinishGesture();};
    }
    public void Configure(DeskMode mode,DeskTool tool,OrnamentColor col,bool multicolor=false){
        if(mode!=Mode||tool!=Tool||col!=Color||multicolor!=Multicolor)FinishGesture();
        Mode=mode;Tool=tool;Color=col;Multicolor=tool==DeskTool.Lights&&multicolor;Cursor=mode==DeskMode.Atmosphere?Cursors.Arrow:Cursors.Cross;
        InvalidateVisual();
    }
    public void ClearEffects(){effects.Clear();DrawEffectsLayer();}
    public bool Advance(double dt){
        if(!Settings.DecorationsVisible)return false;
        dt=Math.Clamp(dt,0,.25);time+=Settings.ReducedMotion?0:dt;
        bool effectsChanged=effects.Count>0,snowChanged=false;
        if(!Settings.ReducedMotion&&Settings.Snowfall&&ActualWidth>10&&ActualHeight>10){
            int count=(int)Math.Clamp(24+Settings.SnowfallDensity*150*ActualWidth/1440,24,280);
            while(flakes.Count<count)flakes.Add(new(random.NextDouble(),random.NextDouble(),.035+random.NextDouble()*.09,.6+random.NextDouble()*2.2,random.NextDouble()*.02-.01));
            if(flakes.Count>count)flakes.RemoveRange(count,flakes.Count-count);
            for(int i=0;i<flakes.Count;i++){var f=flakes[i];flakes[i]=f with{X=(f.X+f.Drift*dt+1)%1,Y=(f.Y+f.Speed*dt)%1};}
            // Snow changes across the complete transparent surface. Record fewer frames
            // while retaining elapsed-time movement and higher-rate foreground effects.
            if(time-lastSnowRedraw>=.065){snowChanged=true;lastSnowRedraw=time;}
        }else if(flakes.Count>0){flakes.Clear();snowChanged=true;}
        for(int i=effects.Count-1;i>=0;i--){var e=effects[i];if(e.Age+dt>(e.Gift?2.3:4.6))effects.RemoveAt(i);else effects[i]=e with{Age=e.Age+dt};}
        bool deerChanged=!Settings.ReducedMotion&&Settings.WanderingReindeer&&!Settings.ReindeerAboveWindows;
        bool lightsChanged=!Settings.ReducedMotion&&Settings.Lights==LightMode.Twinkle&&Composition.Garlands.Any(g=>!g.Tinsel)&&time-lastLightRedraw>=.06;
        if(snowChanged)DrawSnowLayer();
        if(effectsChanged)DrawEffectsLayer();
        if(deerChanged)DrawDeerLayer();
        if(lightsChanged){DrawGarlandLayer();lastLightRedraw=time;}
        return snowChanged||effectsChanged||deerChanged||lightsChanged;
    }
    (double Left,double Base,double Scale) LayoutTree(){
        double w=ActualWidth,h=ActualHeight;
        double scale=Math.Max(.01,Math.Min(Math.Max(.01,Math.Min((w-16)/300,(h-32)/400)),Math.Min(1,Math.Min(h*.68/400,w*.7/300))*Composition.Scale));
        double tw=300*scale,th=400*scale;
        double x=Math.Clamp(Composition.Tree.X*w,tw/2,Math.Max(tw/2,w-tw/2));
        double y=Math.Clamp(Composition.Tree.Y*h,16,Math.Max(16,h-th-16));
        return(x-tw/2,h-y,scale);
    }
    DeskPoint Normalized(Point p)=>new DeskPoint(p.X/Math.Max(1,ActualWidth),1-p.Y/Math.Max(1,ActualHeight)).Bounded;
    DeskPoint TreePoint(Point p){var (x,y,s)=LayoutTree();return new((p.X-x)/(300*s),(y-p.Y)/(400*s));}
    Point ScenePoint(DeskPoint p)=>new(p.X*ActualWidth,(1-p.Y)*ActualHeight);
    void Save(){Composition.Sanitize();changed();InvalidateVisual();}
    // The WPF parent draws only the background and transparent interaction surface.
    // Child DrawingVisuals retain their content until that particular layer changes.
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);
        double w=ActualWidth,h=ActualHeight;
        if(w<=0||h<=0||!Settings.DecorationsVisible){
            foreach(DrawingVisual layer in visualLayers){using var clear=layer.RenderOpen();}
            return;
        }
        if(Mode!=DeskMode.Atmosphere)dc.DrawRectangle(HitSurface,null,new Rect(0,0,w,h));
        if(Settings.WinterBackdrop){
            if(backdropDrawing==null||backdropSize!=new Size(w,h)){backdropSize=new Size(w,h);backdropDrawing=Art.FreezeDrawing(d=>Art.Backdrop(d,w,h));}
            dc.DrawDrawing(backdropDrawing);
        }
        StaticRedrawCount++;
        DrawSnowLayer();DrawTreeLayer();DrawGarlandLayer();DrawDecorLayer();DrawDeerLayer();DrawEffectsLayer();DrawHudLayer();
        lastLightRedraw=time;
    }
    static readonly Brush HitSurface=Art.Ink(0,0,0,1d/255),HudSurface=Art.Ink(.04,.12,.19,.88);
    void PushTree(DrawingContext dc){
        var (x,b,s)=LayoutTree();dc.PushTransform(new MatrixTransform(s,0,0,-s,x,b));
    }
    void DrawSnowLayer(){
        SnowRedrawCount++;
        using var dc=snowLayer.RenderOpen();
        foreach(var f in flakes)Art.Snowflake(dc,f.X*ActualWidth,f.Y*ActualHeight,f.Radius);
    }
    void DrawTreeLayer(){
        using var dc=treeLayer.RenderOpen();PushTree(dc);Art.Tree(dc);dc.Pop();
    }
    void DrawGarlandLayer(){
        using var dc=garlandLayer.RenderOpen();PushTree(dc);
        foreach(var g in Composition.Garlands)Art.Garland(dc,g,Settings.Lights,time,Settings.ReducedMotion);
        if(stroke.Count>1)Art.Garland(dc,new Garland(stroke,Color,Tool==DeskTool.Tinsel,Multicolor),Settings.Lights,time,Settings.ReducedMotion,liveStroke:true);
        dc.Pop();
    }
    void DrawDecorLayer(){
        using var dc=decorLayer.RenderOpen();
        PushTree(dc);
        foreach(var o in Composition.Ornaments)Art.Ornament(dc,o);
        if(Settings.Presents)for(int i=0;i<GiftPositions.Length;i++){var p=Art.TreeLocal(GiftPositions[i]);Art.Gift(dc,p.X,p.Y,GiftColors[i]);}
        dc.Pop();
        double w=ActualWidth,h=ActualHeight;
        foreach(var figure in Composition.Snowmen){
            var p=ScenePoint(figure.Point);double fs=Math.Min(1,h/680),half=45*fs,full=180*fs;
            dc.PushTransform(new MatrixTransform(fs,0,0,-fs,Math.Clamp(p.X,half,Math.Max(half,w-half)),Math.Clamp(p.Y,full,Math.Max(full,h-10))));Art.Snowman(dc,figure.Stage);dc.Pop();
        }
    }
    void DrawDeerLayer(){
        using var dc=deerLayer.RenderOpen();
        if(Settings.WanderingReindeer&&!Settings.ReindeerAboveWindows)DrawDeer(dc,ActualWidth,ActualHeight);
    }
    void DrawEffectsLayer(){
        using var dc=effectLayer.RenderOpen();
        foreach(var effect in effects)RenderEffect(dc,effect);
    }
    void DrawHudLayer(){
        using var dc=hudLayer.RenderOpen();
        if(Mode==DeskMode.Atmosphere)return;
        var label=Mode+"  /  "+Tool+"   |   Esc to finish";var ft=new FormattedText(label,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),13,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawRoundedRectangle(HudSurface,null,new Rect(16,16,ft.Width+28,32),12,12);
        dc.DrawText(ft,new Point(30,23));
    }
    void DrawDeer(DrawingContext dc,double w,double h){
        double ds=Math.Clamp(h/900,.4,.85),margin=Math.Min(w/2,80*ds),distance=Math.Max(0,w-2*margin),travel=distance/42;
        double period=Math.Max(2,2*travel+3),phase=time%period;bool facingRight=phase<travel+1.5;
        double fraction=travel<.01?0:facingRight?Math.Clamp(phase/travel,0,1):1-Math.Clamp((phase-travel-1.5)/travel,0,1);
        double dx=Settings.ReducedMotion?w-margin:margin+distance*fraction;
        dc.PushTransform(new TranslateTransform(dx,h-12));dc.PushTransform(new ScaleTransform((Settings.ReducedMotion?Art.FacesCenter(dx,w/2):facingRight)?ds:-ds,-ds));Art.Reindeer(dc,Settings.ReducedMotion?0:time*8);dc.Pop();dc.Pop();
    }
}
