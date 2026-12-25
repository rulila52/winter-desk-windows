using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace WinterDesk;

/// <summary>Transparent holiday lettering: small colored lights follow the outlines of the glyphs.</summary>
internal sealed class GreetingView : FrameworkElement
{
    static readonly Lazy<DrawingGroup> Lettering=new(BuildLettering);
    internal static Rect Fit(Rect content,Size viewport){
        double scale=Math.Max(0,Math.Min((viewport.Width-24)/Math.Max(1,content.Width),(viewport.Height-24)/Math.Max(1,content.Height)));
        double w=content.Width*scale,h=content.Height*scale;
        return new Rect((viewport.Width-w)/2,(viewport.Height-h)/2,w,h);
    }
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);if(ActualWidth<=24||ActualHeight<=24)return;
        var art=Lettering.Value;var bounds=art.Bounds;var target=Fit(bounds,new Size(ActualWidth,ActualHeight));double scale=target.Width/bounds.Width;
        dc.PushTransform(new TranslateTransform(target.X,target.Y));dc.PushTransform(new ScaleTransform(scale,scale));
        dc.PushTransform(new TranslateTransform(-bounds.X,-bounds.Y));dc.DrawDrawing(art);dc.Pop();dc.Pop();dc.Pop();
    }
    static DrawingGroup BuildLettering(){
        var text=new FormattedText("Merry Christmas!",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),74,Brushes.White,1);
        var outline=text.BuildGeometry(new Point(0,0));outline.Freeze();
        var flattened=outline.GetFlattenedPathGeometry(.35,ToleranceType.Absolute);
        var colors=new[]{Art.Ink(1,.27,.25),Art.Ink(1,.78,.26),Art.Ink(.25,.87,.49),Art.Ink(.45,.82,1),Art.Ink(1,.96,.78)};
        return Art.FreezeDrawing(dc=>{
            // Dark translucent wire and bright warm bulbs are readable on both light and dark wallpapers.
            var shadow=new Pen(Art.Ink(.025,.055,.05,.52),5.5){LineJoin=PenLineJoin.Round};
            var wire=new Pen(Art.Ink(.10,.30,.20,.94),1.6){LineJoin=PenLineJoin.Round};
            dc.DrawGeometry(null,shadow,outline);dc.DrawGeometry(Art.Ink(.08,.20,.13,.14),wire,outline);
            int index=0;
            foreach(var figure in flattened.Figures){
                var points=new List<Point>{figure.StartPoint};
                foreach(var segment in figure.Segments){
                    if(segment is PolyLineSegment poly)points.AddRange(poly.Points);
                    else if(segment is LineSegment line)points.Add(line.Point);
                }
                if(figure.IsClosed&&points.Count>1)points.Add(points[0]);
                foreach(var p in Bulbs(points,6.6)){
                    var color=colors[index++%colors.Length];
                    dc.PushOpacity(.12);Art.Circle(dc,p.X,p.Y,5.6,color);dc.Pop();
                    dc.PushOpacity(.34);Art.Circle(dc,p.X,p.Y,3.8,color);dc.Pop();
                    Art.Circle(dc,p.X,p.Y,2.1,color);Art.Circle(dc,p.X-.45,p.Y-.55,.74,Brushes.White);
                }
            }
        });
    }
    static IEnumerable<Point> Bulbs(IReadOnlyList<Point> points,double spacing){
        double length=0,next=0;for(int i=1;i<points.Count;i++){
            var delta=points[i]-points[i-1];double segment=delta.Length;if(segment<.001)continue;
            while(next<length+segment){yield return points[i-1]+delta*((next-length)/segment);next+=spacing;}
            length+=segment;
        }
    }
}
