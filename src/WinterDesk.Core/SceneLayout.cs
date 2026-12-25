namespace WinterDesk.Core;

// Renderer-neutral coordinate transform shared by the stable scene and native GPU scene.
public readonly record struct SceneLayout(double Width,double Height,double Left,double Baseline,double Scale)
{
    public static SceneLayout Calculate(double width,double height,DeskPoint tree,double treeScale){
        double w=Math.Max(0,width),h=Math.Max(0,height);
        double scale=Math.Max(.01,Math.Min(Math.Max(.01,Math.Min((w-16)/300,(h-32)/400)),Math.Min(1,Math.Min(h*.68/400,w*.7/300))*treeScale));
        double tw=300*scale,th=400*scale;
        double x=Math.Clamp(tree.X*w,tw/2,Math.Max(tw/2,w-tw/2));
        double y=Math.Clamp(tree.Y*h,16,Math.Max(16,h-th-16));
        return new(w,h,x-tw/2,h-y,scale);
    }
    // Native hosts use physical pixels; calculate the same DIP layout and map back.
    public static SceneLayout CalculateScaled(double width,double height,double dpiScale,DeskPoint tree,double treeScale){
        double dpi=Math.Clamp(double.IsFinite(dpiScale)?dpiScale:1,.5,4);
        var logical=Calculate(width/dpi,height/dpi,tree,treeScale);
        return new(width,height,logical.Left*dpi,logical.Baseline*dpi,logical.Scale*dpi);
    }
    public DeskPoint Normalized(double x,double y)=>new DeskPoint(x/Math.Max(1,Width),1-y/Math.Max(1,Height)).Bounded;
    public DeskPoint TreePoint(double x,double y)=>new((x-Left)/(300*Scale),(Baseline-y)/(400*Scale));
    public DeskPoint PixelPoint(DeskPoint p)=>new(p.X*Width,(1-p.Y)*Height);
    public DeskPoint TreePixel(DeskPoint p)=>new(Left+p.X*300*Scale,Baseline-p.Y*400*Scale);
}
