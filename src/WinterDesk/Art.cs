using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using WinterDesk.Core;

namespace WinterDesk;
internal static class Art
{
    internal static SolidColorBrush Ink(double r,double g,double b,double a=1){
        var brush=new SolidColorBrush(Color.FromArgb((byte)(a*255),(byte)(r*255),(byte)(g*255),(byte)(b*255)));brush.Freeze();return brush;
    }
    internal static Brush Paint(OrnamentColor c)=>c switch{OrnamentColor.Ruby=>Ink(.82,.12,.19),OrnamentColor.Gold=>Ink(1,.74,.28),OrnamentColor.Pearl=>Ink(.94,.95,.99),OrnamentColor.Ice=>Ink(.39,.77,.96),_=>Ink(.32,.78,.52)};
    internal static void Ellipse(DrawingContext dc,double x,double y,double w,double h,Brush brush)=>dc.DrawEllipse(brush,null,new Point(x,y),w/2,h/2);
    internal static void Circle(DrawingContext dc,double x,double y,double r,Brush brush)=>dc.DrawEllipse(brush,null,new Point(x,y),r,r);
    internal static void Rect(DrawingContext dc,double x,double y,double w,double h,double radius,Brush brush)=>dc.DrawRoundedRectangle(brush,null,new Rect(x-w/2,y-h/2,w,h),radius,radius);
    internal static Geometry Path(IEnumerable<Point> points,bool closed){
        var p=points.ToArray();var g=new StreamGeometry();if(p.Length==0)return g;
        using(var ctx=g.Open()){ctx.BeginFigure(p[0],closed,closed);ctx.PolyLineTo(p.Skip(1).ToArray(),true,true);}
        g.Freeze();return g;
    }
    internal static void Shape(DrawingContext dc,IEnumerable<Point> p,Brush fill,Pen? stroke=null)=>dc.DrawGeometry(fill,stroke,Path(p,true));
    internal static void Line(DrawingContext dc,IEnumerable<Point> p,Brush color,double width){
        var pen=new Pen(color,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};pen.Freeze();dc.DrawGeometry(null,pen,Path(p,false));
    }
    internal static Point TreeLocal(DeskPoint p)=>new(p.X*300,p.Y*400);
    internal static void Tree(DrawingContext dc){
        Ellipse(dc,150,8,282,25,Ink(.05,.1,.12,.24));Rect(dc,150,38,31,65,5,Ink(.27,.16,.09));
        for(int tier=0;tier<5;tier++){
            var contour=TreeGeometry.Polygons[tier].Select(TreeLocal).ToArray();
            double bas=37+tier*57,apex=bas+133-tier*5,half=145-tier*24;
            Shape(dc,contour,Ink(.045,.18+tier*.012,.12+tier*.008));
            Shape(dc,contour.Select(p=>new Point(150+(p.X-150)*.82,p.Y*.97+apex*.03+3)),Ink(.08,.30+tier*.015,.21));
            for(int j=0;j<5;j++){
                double t=(j+1)/6d,y=apex-(apex-bas)*t,len=half*t*.85;
                foreach(double d in new[]{-1d,1d}){
                    var end=new Point(150+d*len,y-17);
                    Shape(dc,[new(150,y+11),new(150+d*len*.47,y+5),end,new(150+d*len*.7,y-8),new(150,y-5)],Ink(.14,.40,.27,.60));
                    Line(dc,[new(150+d*len*.52,y-4),end],Ink(.76,.84,.87,.68),3);
                }
            }
        }
    }
    internal static void Ornament(DrawingContext dc,Ornament o){
        var p=TreeLocal(o.Point);dc.PushTransform(new TranslateTransform(p.X,p.Y));
        if(o.Star)Star(dc,0,0,15,Paint(o.Color));
        else{
            Circle(dc,1,-2,10,Ink(.04,.04,.05,.48));Circle(dc,0,0,9,Paint(o.Color));
            Ellipse(dc,1.5,-3,13,10,Ink(0,0,0,.24));Ellipse(dc,-3,4,5,3,Ink(1,1,1,.78));Rect(dc,0,10,5,4,1,Ink(.83,.64,.32));
        }
        dc.Pop();
    }
    internal static void Star(DrawingContext dc,double x,double y,double radius,Brush color){
        var p=Enumerable.Range(0,10).Select(i=>{double a=i*Math.PI/5+Math.PI/2,r=i%2==0?radius:radius*.4;return new Point(x+Math.Cos(a)*r,y+Math.Sin(a)*r);});
        Shape(dc,p,color,new Pen(Ink(1,.92,.65),Math.Max(.5,radius*.09)));
    }
    internal static void Garland(DrawingContext dc,Garland g,LightMode mode,double time,bool reduced){
        var p=g.Points.Select(TreeLocal).ToArray();if(p.Length<2)return;
        var color=Paint(g.Color);
        if(g.Tinsel){Line(dc,p,Ink(.08,.1,.09,.65),8);Line(dc,p,color,6);Line(dc,p,Ink(1,1,1,.5),1.4);return;}
        Line(dc,p,Ink(.11,.18,.13),2);
        double next=0,run=0;
        for(int i=1;i<p.Length;i++){
            double len=(p[i]-p[i-1]).Length;
            if(len<.001)continue;
            while(next<=run+len){double t=(next-run)/len;var pos=p[i-1]+(p[i]-p[i-1])*Math.Clamp(t,0,1);
                double pulse=mode==LightMode.Twinkle&&!reduced?.65+.35*Math.Sin(time*2.7+next*.09):1;
                if(mode!=LightMode.Off){dc.PushOpacity(.16*pulse);Circle(dc,pos.X,pos.Y,9,color);dc.Pop();dc.PushOpacity(.8+.2*pulse);Circle(dc,pos.X,pos.Y,3.8,color);dc.Pop();Circle(dc,pos.X-1,pos.Y+1,1.2,Brushes.White);}
                else Circle(dc,pos.X,pos.Y,3.5,Ink(.22,.26,.23));
                next+=16;
            }
            run+=len;
        }
    }
    internal static void Gift(DrawingContext dc,double x,double y,OrnamentColor col){
        dc.PushTransform(new TranslateTransform(x,y));
        Ellipse(dc,0,2,52,12,Ink(.03,.07,.1,.30));
        Rect(dc,0,18,44,31,3,Paint(col));Rect(dc,0,33,48,9,2,Paint(col));
        Line(dc,[new(0,4),new(0,37)],Ink(1,.84,.38),5);Line(dc,[new(-21,19),new(21,19)],Ink(1,.84,.38),4);
        Ellipse(dc,-8,40,15,8,Ink(1,.84,.38));Ellipse(dc,8,40,15,8,Ink(1,.84,.38));dc.Pop();
    }
    internal static void Snowman(DrawingContext dc,int stage){
        Ellipse(dc,0,4,86,16,Ink(.02,.1,.19,.23));Circle(dc,0,42,42,Ink(.89,.94,.98));Ellipse(dc,-15,56,42,26,Ink(1,1,1,.45));if(stage<2)return;
        Circle(dc,0,99,32,Ink(.93,.97,1));foreach(int y in new[]{86,104})Circle(dc,0,y,3,Ink(.11,.15,.18));if(stage<3)return;
        Circle(dc,0,145,24,Ink(.95,.98,1));foreach(int x in new[]{-8,8})Circle(dc,x,151,2.5,Ink(.1,.15,.18));
        Shape(dc,[new(1,144),new(21,140),new(1,138)],Ink(.95,.45,.10));Ellipse(dc,0,125,52,13,Ink(.76,.1,.16));
        Shape(dc,[new(12,126),new(23,126),new(27,93),new(15,96)],Ink(.76,.1,.16));Rect(dc,0,170,40,23,3,Ink(.13,.18,.25));Ellipse(dc,0,160,59,8,Ink(.13,.18,.25));
    }
    internal static void Reindeer(DrawingContext dc,double phase){
        var brown=Ink(.52,.29,.14);var pale=Ink(.88,.72,.49);var dark=Ink(.24,.15,.09);
        Ellipse(dc,0,1,88,14,Ink(.03,.08,.12,.22));
        int i=0;
        foreach(double x in new[]{-24d,-12,12,25}){
            double angle=Math.Sin(phase)*(i++%2==0?15:-15);
            dc.PushTransform(new TranslateTransform(x,29));dc.PushTransform(new RotateTransform(angle));
            Line(dc,[new(0,0),new(-3,-14),new(2,-26)],brown,6);Line(dc,[new(0,-26),new(5,-26)],dark,5);dc.Pop();dc.Pop();
        }
        Ellipse(dc,0,40,74,38,brown);Ellipse(dc,0,31,50,22,pale);Line(dc,[new(24,42),new(39,65)],brown,20);
        Ellipse(dc,44,70,32,27,brown);Ellipse(dc,55,64,20,15,pale);Circle(dc,63,65,5,Ink(.92,.12,.19));Circle(dc,47,75,2.5,dark);
        Ellipse(dc,30,81,18,7,brown);Ellipse(dc,-37,48,17,9,pale);
        foreach(double x in new[]{36d,47}){Line(dc,[new(x,80),new(x-4,101),new(x+1,110)],dark,3);Line(dc,[new(x-3,96),new(x-13,104)],dark,3);Line(dc,[new(x-2,100),new(x+8,105)],dark,3);}
        Line(dc,[new(29,52),new(45,52)],Ink(.79,.1,.14),5);Circle(dc,39,49,4,Ink(1,.78,.24));
    }
    internal static void Backdrop(DrawingContext dc,double w,double h){
        var gradient=new LinearGradientBrush(Color.FromArgb(190,16,32,61),Color.FromArgb(200,62,100,146),90);gradient.Freeze();
        dc.DrawRectangle(gradient,null,new Rect(0,0,w,h));
        Circle(dc,w*.79,h*.2,Math.Min(w,h)*.07,Ink(.92,.95,1,.75));
        for(int tier=0;tier<3;tier++){
            double y=h*(.68+tier*.105);
            Shape(dc,[new(0,h),new(0,y),new(w*.17,y-h*.06),new(w*.32,y+h*.03),new(w*.53,y-h*.07),new(w*.73,y+h*.02),new(w,y-h*.04),new(w,h)],Ink(.55+tier*.15,.68+tier*.1,.85+tier*.05,.66));
        }
    }
}
