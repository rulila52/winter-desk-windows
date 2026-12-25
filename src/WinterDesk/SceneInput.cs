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
    internal void AddEffect(Point p,bool gift){if(effects.Count>=28)effects.RemoveAt(0);effects.Add(new(new Point(p.X,ActualHeight-12),p,0,gift));InvalidateVisual();}
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
        base.OnMouseLeftButtonDown(e);if(Mode==DeskMode.Atmosphere)return;e.Handled=true;Focus();var p=e.GetPosition(this);
        if(Mode==DeskMode.Play){
            if(Tool==DeskTool.Snowman){Composition.AddSnow(Normalized(p));Save();}
            else if(Tool==DeskTool.Gifts){var gp=TreePoint(p);if(Settings.Presents&&GiftPositions.Any(g=>Math.Abs(g.X-gp.X)<.095&&gp.Y>=0&&gp.Y<.13))AddEffect(p,true);}
            else AddEffect(p,false);
            return;
        }
        var point=TreePoint(p);
        switch(Tool){
            case DeskTool.MoveTree:
                if(TreeGeometry.Contains(point)){var(x,b,s)=LayoutTree();offset=p-new Point(x+150*s,b);movingTree=true;CaptureMouse();}break;
            case DeskTool.Ornament:
                if(TreeGeometry.Contains(point)){
                    double min=.035;for(int i=0;i<Composition.Ornaments.Count;i++){var o=Composition.Ornaments[i];if(!o.Star&&o.Point.Distance(point)<min){ornamentIndex=i;min=o.Point.Distance(point);}}
                    if(ornamentIndex>=0)CaptureMouse();else if(Composition.AddOrnament(point,Color))Save();
                }break;
            case DeskTool.Star:if(Composition.AddOrnament(point,Color,true))Save();break;
            case DeskTool.Erase:
                if(Composition.Erase(point))Save();else{int i=Composition.Snowmen.FindIndex(m=>m.Point.Distance(Normalized(p))<.08);if(i>=0){Composition.Snowmen.RemoveAt(i);Save();}}break;
            case DeskTool.Lights:
            case DeskTool.Tinsel:if(TreeGeometry.Contains(point)){stroke.Clear();stroke.Add(point);strokeEnded=false;CaptureMouse();}break;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(Mode!=DeskMode.Decorate||e.LeftButton!=MouseButtonState.Pressed)return;
        var p=e.GetPosition(this);var q=TreePoint(p);
        if(ornamentIndex>=0&&ornamentIndex<Composition.Ornaments.Count&&TreeGeometry.Contains(q))Composition.Ornaments[ornamentIndex]=Composition.Ornaments[ornamentIndex] with{Point=q};
        else if(movingTree)Composition.Tree=Normalized(p-offset);
        else if(stroke.Count>0&&!strokeEnded){if(!TreeGeometry.SegmentFits(stroke[^1],q))strokeEnded=true;else if(stroke.Count<400&&stroke[^1].Distance(q)>.008)stroke.Add(q);}
        InvalidateVisual();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){base.OnMouseLeftButtonUp(e);if(Mode!=DeskMode.Atmosphere){FinishGesture();e.Handled=true;}}
    public void FinishGesture(){
        bool dirty=movingTree||ornamentIndex>=0;
        if(stroke.Count>0)dirty|=Composition.AddGarland(stroke,Color,Tool==DeskTool.Tinsel,Multicolor);
        movingTree=false;ornamentIndex=-1;stroke.Clear();strokeEnded=false;
        if(IsMouseCaptured)ReleaseMouseCapture();
        if(dirty)Save();else InvalidateVisual();
    }
}
