namespace WinterDesk.Core;

public enum SceneEffectKind { None, Snowball, Gift }
public readonly record struct SceneGesture(bool Capture=false,bool Persist=false,SceneEffectKind Effect=SceneEffectKind.None);

// Model-only pointer state. The host owns focus/capture, view invalidation, persistence
// and launching transient effects; no global input hooks or platform APIs in this type.
public sealed class SceneInteraction
{
    readonly List<DeskPoint> stroke=[];
    bool strokeEnded,movingTree;
    int ornamentIndex=-1;
    double offsetX,offsetY;
    public static IReadOnlyList<DeskPoint> GiftPositions {get;}=Array.AsReadOnly(new DeskPoint[]{new(.23,.015),new(.50,.012),new(.78,.015)});
    public IReadOnlyList<DeskPoint> Stroke=>stroke;
    public bool Active=>movingTree||ornamentIndex>=0||stroke.Count>0;
    public SceneGesture Press(DeskComposition composition,SceneLayout layout,DeskMode mode,DeskTool tool,OrnamentColor color,bool presents,double x,double y){
        if(mode==DeskMode.Atmosphere)return default;
        if(mode==DeskMode.Play){
            if(tool==DeskTool.Snowman){composition.AddSnow(layout.Normalized(x,y));return new(Persist:true);}
            if(tool==DeskTool.Gifts){
                var p=layout.TreePoint(x,y);
                return presents&&GiftPositions.Any(g=>Math.Abs(g.X-p.X)<.095&&p.Y>=0&&p.Y<.13)?new(Effect:SceneEffectKind.Gift):default;
            }
            return new(Effect:SceneEffectKind.Snowball);
        }
        var point=layout.TreePoint(x,y);
        switch(tool){
            case DeskTool.MoveTree:
                if(TreeGeometry.Contains(point)){offsetX=x-(layout.Left+150*layout.Scale);offsetY=y-layout.Baseline;movingTree=true;return new(Capture:true);}
                break;
            case DeskTool.Ornament:
                if(TreeGeometry.Contains(point)){
                    double min=.035;
                    for(int i=0;i<composition.Ornaments.Count;i++){
                        if(!composition.Ornaments[i].Star&&composition.Ornaments[i].Point.Distance(point)<min){ornamentIndex=i;min=composition.Ornaments[i].Point.Distance(point);}
                    }
                    if(ornamentIndex>=0)return new(Capture:true);
                    if(composition.AddOrnament(point,color))return new(Persist:true);
                }
                break;
            case DeskTool.Star:return new(Persist:composition.AddOrnament(point,color,true));
            case DeskTool.Erase:
                if(composition.Erase(point))return new(Persist:true);
                int snowIndex=composition.Snowmen.FindIndex(m=>m.Point.Distance(layout.Normalized(x,y))<.08);
                if(snowIndex>=0){composition.Snowmen.RemoveAt(snowIndex);return new(Persist:true);}
                break;
            case DeskTool.Lights:
            case DeskTool.Tinsel:
                if(TreeGeometry.Contains(point)){stroke.Clear();stroke.Add(point);strokeEnded=false;return new(Capture:true);}
                break;
        }
        return default;
    }
    // Return true if the live preview must change. The caller decides when to redraw.
    public bool Drag(DeskComposition composition,SceneLayout layout,double x,double y){
        var q=layout.TreePoint(x,y);
        if(ornamentIndex>=0&&ornamentIndex<composition.Ornaments.Count&&TreeGeometry.Contains(q)){
            composition.Ornaments[ornamentIndex]=composition.Ornaments[ornamentIndex] with{Point=q};return true;
        }
        if(movingTree){composition.Tree=layout.Normalized(x-offsetX,y-offsetY);return true;}
        if(stroke.Count>0&&!strokeEnded){
            if(!TreeGeometry.SegmentFits(stroke[^1],q)){strokeEnded=true;return true;}
            if(stroke.Count<400&&stroke[^1].Distance(q)>.008){stroke.Add(q);return true;}
        }
        return false;
    }
    public bool Finish(DeskComposition composition,DeskTool tool,OrnamentColor color,bool multicolor){
        bool dirty=movingTree||ornamentIndex>=0;
        if(stroke.Count>0)dirty|=composition.AddGarland(stroke,color,tool==DeskTool.Tinsel,multicolor);
        movingTree=false;ornamentIndex=-1;stroke.Clear();strokeEnded=false;
        return dirty;
    }
}
