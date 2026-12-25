using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using WinterDesk.Core;

namespace WinterDesk;
internal sealed partial class SceneView
{
    static readonly Lazy<DrawingGroup> SnowSplash=new(()=>Art.FreezeDrawing(dc=>{
        var brush=Art.Ink(.94,.98,1,.9);
        for(int i=0;i<12;i++){double a=i*Math.PI/6,d=8+i%4*4;Art.Circle(dc,Math.Cos(a)*d,Math.Sin(a)*d,4+i%3,brush);}
    }));
    void RenderEffect(DrawingContext dc,SceneEffect e){
        if(e.Gift){
            double fade=Math.Clamp(1-e.Age/2.3,0,1);
            dc.PushOpacity(fade);
            for(int i=0;i<12;i++){
                double a=i*Math.PI/6,travel=Settings.ReducedMotion?22:14+e.Age*(30+i%3*12);
                Art.Star(dc,e.End.X+Math.Cos(a)*travel,e.End.Y+Math.Sin(a)*travel-(Settings.ReducedMotion?0:e.Age*16),6+i%3,(OrnamentColor)(i%5));
            }
            dc.Pop();
        }else{
            double t=Settings.ReducedMotion?1:Math.Clamp(e.Age/.45,0,1);
            if(t<1){var p=e.Start+(e.End-e.Start)*t+new Vector(0,-Math.Sin(t*Math.PI)*130);Art.Circle(dc,p.X,p.Y,10,Brushes.White);return;}
            dc.PushOpacity(Math.Clamp((4.6-e.Age)/2.0,0,1));
            dc.PushTransform(new TranslateTransform(e.End.X,e.End.Y));dc.DrawDrawing(SnowSplash.Value);dc.Pop();
            dc.Pop();
        }
    }
    internal void AddEffect(Point p,bool gift){if(effects.Count>=28)effects.RemoveAt(0);effects.Add(new(new Point(p.X,ActualHeight-12),p,0,gift));DrawEffectsLayer();}
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
        base.OnMouseLeftButtonDown(e);if(Mode==DeskMode.Atmosphere)return;e.Handled=true;Focus();var p=e.GetPosition(this);
        var result=gesture.Press(Composition,Layout(),Mode,Tool,Color,Settings.Presents,p.X,p.Y);
        if(result.Capture)CaptureMouse();
        if(result.Persist)Save();
        if(result.Effect!=SceneEffectKind.None)AddEffect(p,result.Effect==SceneEffectKind.Gift);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(Mode!=DeskMode.Decorate||e.LeftButton!=MouseButtonState.Pressed)return;
        var p=e.GetPosition(this);
        gesture.Drag(Composition,Layout(),p.X,p.Y);InvalidateVisual();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){base.OnMouseLeftButtonUp(e);if(Mode!=DeskMode.Atmosphere){FinishGesture();e.Handled=true;}}
    public void FinishGesture(){
        bool dirty=gesture.Finish(Composition,Tool,Color,Multicolor);
        if(IsMouseCaptured)ReleaseMouseCapture();
        if(dirty)Save();else InvalidateVisual();
    }
}
