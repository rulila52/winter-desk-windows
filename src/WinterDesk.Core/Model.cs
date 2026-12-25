using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinterDesk.Core;

public enum DeskMode { Atmosphere, Decorate, Play }
public enum DeskTool { Ornament, Lights, Tinsel, Star, MoveTree, Erase, Snowman, Snowball, Gifts }
public enum OrnamentColor { Ruby, Gold, Pearl, Ice, Green }
public enum LightMode { Off, Steady, Twinkle }
public enum DisplayScope { MainDisplay, AllDisplays }
public readonly record struct DeskPoint(double X, double Y)
{
    [JsonIgnore] public DeskPoint Bounded => new(Clamp(X), Clamp(Y));
    static double Clamp(double x) => double.IsFinite(x) ? Math.Clamp(x, 0, 1) : .5;
    public double Distance(DeskPoint p) => Math.Sqrt(Math.Pow(X-p.X,2)+Math.Pow(Y-p.Y,2));
}
public static class TreeGeometry
{
    public const double Width = 300, Height = 400;
    public static readonly DeskPoint StarPoint = new(.5, 378d / 400);
    public static IReadOnlyList<DeskPoint>[] Polygons { get; } = Enumerable.Range(0,5).Select(Contour).ToArray();
    public static IReadOnlyList<DeskPoint> Contour(int tier)
    {
        double bas = 37+tier*57, apex = bas+133-tier*5, half =145-tier*24, center=150;
        DeskPoint P(double x,double y) => new(x/Width,y/Height);
        List<DeskPoint> result=[P(center,apex)];
        for(int j=1;j<=8;j++) {
            double t=j/8d, wobble=j%2==0?.90:1.05;
            result.Add(P(center-half*t*wobble,apex-(apex-bas)*t));
            if(j<8) result.Add(P(center-half*t*.75,apex-(apex-bas)*t+4));
        }
        result.AddRange([P(center-half*.65,bas+4),P(center-half*.36,bas-8),P(center,bas+2),P(center+half*.37,bas-8),P(center+half*.68,bas+4),P(center+half,bas)]);
        for(int j=7;j>=1;j--) {
            double t=j/8d;
            result.Add(P(center+half*t*.78,apex-(apex-bas)*t+5));
            result.Add(P(center+half*t,apex-(apex-bas)*t));
        }
        return result;
    }
    public static bool Contains(DeskPoint p)
    {
        if(p.X is <0 or >1 || p.Y is <0 or >1 || !double.IsFinite(p.X)||!double.IsFinite(p.Y)) return false;
        foreach(var polygon in Polygons) {
            bool inside=false;
            for(int i=0,j=polygon.Count-1;i<polygon.Count;j=i++) {
                var a=polygon[i]; var b=polygon[j];
                if((a.Y>p.Y)!=(b.Y>p.Y) && p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X) inside=!inside;
            }
            if(inside) return true;
        }
        return false;
    }
    public static bool SegmentFits(DeskPoint a,DeskPoint b) {
        if(!Contains(a)||!Contains(b)) return false;
        int n=Math.Max(1,(int)Math.Ceiling(a.Distance(b)/.004));
        for(int i=0;i<=n;i++) { double t=i/(double)n; if(!Contains(new(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t))) return false; }
        return true;
    }
    public static DeskPoint NearestBranch(DeskPoint p) {
        p=p.Bounded; if(Contains(p))return p;
        double y=Math.Clamp(p.Y,.1,.92);
        for(int i=0;i<=100;i++){var q=new DeskPoint(p.X+(.5-p.X)*i/100,y);if(Contains(q))return q;}
        return new(.5,.5);
    }
    static double Length(List<DeskPoint> p) => p.Zip(p.Skip(1),(a,b)=>a.Distance(b)).Sum();
    public static List<DeskPoint> ValidStroke(IEnumerable<DeskPoint> points) {
        List<DeskPoint> best=[],run=[];
        void Close(){if(Length(run)>Length(best))best=run;run=[];}
        foreach(var p in points.Take(400)) {
            if(!Contains(p)){Close();continue;}
            if(run.Count>0 && !SegmentFits(run[^1],p))Close();
            run.Add(p);
        }
        Close();return Length(best)>=.055?best:[];
    }
}
public sealed record Ornament(DeskPoint Point, OrnamentColor Color, bool Star=false);
public sealed record Garland(List<DeskPoint> Points, OrnamentColor Color, bool Tinsel=false,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Multicolor=false);
public static class GarlandLighting
{
    static readonly OrnamentColor[] Palette=[OrnamentColor.Ruby,OrnamentColor.Gold,OrnamentColor.Green,OrnamentColor.Ice,OrnamentColor.Pearl];
    // Stable per-stroke order, not regenerated when animating, saving or refreshing the scene.
    public static OrnamentColor ColorFor(Garland g,int bulbIndex)=>g.Multicolor&&!g.Tinsel?Palette[Math.Max(0,bulbIndex)%Palette.Length]:g.Color;
    public static double Brightness(LightMode mode,bool reduced,double elapsed,int bulbIndex)=>mode switch{
        LightMode.Off=>0,
        LightMode.Twinkle when !reduced=>.16+.84*(.5+.5*Math.Sin(2.7*elapsed+bulbIndex*1.44)),
        _=>1
    };
}
public sealed record SnowFigure(DeskPoint Point, int Stage);
public sealed class DeskComposition
{
    public DeskPoint Tree {get;set;}=new(.19,.04);
    public double Scale {get;set;}=1;
    public List<Ornament> Ornaments {get;set;}=[];
    public List<Garland> Garlands {get;set;}=[];
    public List<SnowFigure> Snowmen {get;set;}=[];
    public static DeskComposition Festive() {
        var c=new DeskComposition{Ornaments=[
            new(TreeGeometry.StarPoint,OrnamentColor.Gold,true),new(new(.42,.71),OrnamentColor.Ruby),
            new(new(.63,.57),OrnamentColor.Gold),new(new(.30,.38),OrnamentColor.Ruby),
            new(new(.71,.24),OrnamentColor.Ruby),new(new(.47,.18),OrnamentColor.Gold)]};
        foreach(var (h,lo,hi) in new[]{(.66,.35,.65),(.43,.22,.78),(.22,.12,.88)})
            c.Garlands.Add(new(Enumerable.Range(0,21).Select(i=>new DeskPoint(lo+(hi-lo)*i/20,h-.045*Math.Sin(i*Math.PI/20))).ToList(),OrnamentColor.Gold));
        c.Sanitize();return c;
    }
    public DeskComposition Copy()=>new(){Tree=Tree,Scale=Scale,Ornaments=[..Ornaments],Garlands=Garlands.Select(g=>g with{Points=[..g.Points]}).ToList(),Snowmen=[..Snowmen]};
    public void Sanitize(){
        Tree=Tree.Bounded;Scale=double.IsFinite(Scale)?Math.Clamp(Scale,.55,1.5):1;
        Ornaments=(Ornaments??[]).Where(o=>Enum.IsDefined(o.Color)).Take(120).Select(o=>o with{Point=o.Star?TreeGeometry.StarPoint:TreeGeometry.NearestBranch(o.Point)}).ToList();
        var star=Ornaments.LastOrDefault(o=>o.Star);Ornaments.RemoveAll(o=>o.Star);if(star!=null)Ornaments.Add(star);
        Garlands=(Garlands??[]).Where(g=>Enum.IsDefined(g.Color)).Take(35).Select(g=>g with{Points=TreeGeometry.ValidStroke(g.Points??[]),Multicolor=g.Multicolor&&!g.Tinsel}).Where(g=>g.Points.Count>=2).ToList();
        Snowmen=(Snowmen??[]).Take(10).Select(s=>s with{Point=s.Point.Bounded,Stage=Math.Clamp(s.Stage,1,3)}).ToList();
    }
    public bool AddOrnament(DeskPoint p,OrnamentColor color,bool star=false){
        if(!Enum.IsDefined(color))return false;
        if(star){if(!TreeGeometry.Contains(p)&&p.Distance(TreeGeometry.StarPoint)>=.07)return false;Ornaments.RemoveAll(o=>o.Star);p=TreeGeometry.StarPoint;}
        else if(!TreeGeometry.Contains(p))return false;
        if(Ornaments.Count>=120)return false;Ornaments.Add(new(p,color,star));return true;
    }
    public bool AddGarland(IEnumerable<DeskPoint> points,OrnamentColor color,bool tinsel,bool multicolor=false){
        var valid=TreeGeometry.ValidStroke(points);if(valid.Count<2||Garlands.Count>=35||!Enum.IsDefined(color))return false;
        Garlands.Add(new(valid,color,tinsel,multicolor&&!tinsel));return true;
    }
    public void Surprise(Random random){
        OrnamentColor[][] themes=[[OrnamentColor.Ruby,OrnamentColor.Gold],[OrnamentColor.Ice,OrnamentColor.Pearl],[OrnamentColor.Green,OrnamentColor.Gold,OrnamentColor.Pearl],[OrnamentColor.Ruby,OrnamentColor.Ice,OrnamentColor.Pearl]];
        var palette=themes[random.Next(themes.Length)];var f=Festive();f.Ornaments=[new(TreeGeometry.StarPoint,palette[0],true)];
        for(int i=0;i<18;i++)for(int j=0;j<30;j++){
            var p=new DeskPoint(.1+.8*random.NextDouble(),.13+.72*random.NextDouble());
            if(TreeGeometry.Contains(p)&&f.Ornaments.All(o=>o.Point.Distance(p)>.09)){f.AddOrnament(p,palette[random.Next(palette.Length)]);break;}
        }
        for(int i=0;i<f.Garlands.Count;i++)f.Garlands[i]=f.Garlands[i] with{Color=palette[i%palette.Length]};
        if(f.Garlands.Count>0)f.AddGarland(f.Garlands[0].Points.Select(p=>new DeskPoint(p.X,p.Y-.045)),palette[^1],true);
        Ornaments=f.Ornaments;Garlands=f.Garlands;
    }
    public void AddSnow(DeskPoint p){p=p.Bounded;int i=Snowmen.FindIndex(s=>s.Point.Distance(p)<.065&&s.Stage<3);if(i>=0)Snowmen[i]=Snowmen[i] with{Stage=Snowmen[i].Stage+1};else if(Snowmen.Count<10)Snowmen.Add(new(p,1));}
    public bool Erase(DeskPoint p){
        var nearest=Ornaments.Select((o,i)=>(Distance:o.Point.Distance(p),Index:i)).OrderBy(o=>o.Distance).FirstOrDefault((Distance:double.MaxValue,Index:-1));
        if(nearest.Distance<.10){Ornaments.RemoveAt(nearest.Index);return true;}
        int g=Garlands.FindIndex(o=>o.Points.Any(q=>q.Distance(p)<.06));if(g>=0){Garlands.RemoveAt(g);return true;}return false;
    }
}
public sealed record DisplayCandidate(string DevicePath,string RuntimeId,string Label,bool Primary);
public sealed record DisplayIdentity(string Key,DisplayCandidate Candidate);
public static class DisplayRouting
{
    public static IReadOnlyList<DisplayIdentity> Resolve(IEnumerable<DisplayCandidate> candidates) {
        var all=candidates.OrderByDescending(c=>c.Primary).ToArray();
        var counts=all.Where(c=>!string.IsNullOrWhiteSpace(c.DevicePath)).GroupBy(c=>c.DevicePath,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.OrdinalIgnoreCase);
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<DisplayIdentity> result=[];
        for(int i=0;i<all.Length;i++){
            var c=all[i];string key=!string.IsNullOrWhiteSpace(c.DevicePath)&&counts[c.DevicePath]==1?"pnp:"+c.DevicePath:"runtime:"+c.RuntimeId;
            while(!used.Add(key))key+=":"+i;
            result.Add(new(key,c));
        }
        return result;
    }
    public static IReadOnlyList<DisplayIdentity> Enabled(IReadOnlyList<DisplayIdentity> all,DisplayScope scope)=>scope==DisplayScope.MainDisplay?all.Take(1).ToArray():all;
    public static string? Select(IReadOnlyList<DisplayIdentity> all,string? preferred)=>all.Any(c=>c.Key==preferred)?preferred:all.FirstOrDefault()?.Key;
}
public sealed class WinterSettings
{
    public int Version {get;set;}=1;
    public bool DecorationsVisible {get;set;}=true;
    public bool Snowfall {get;set;}=true;
    public double SnowfallDensity {get;set;}=.65;
    public LightMode Lights {get;set;}=LightMode.Twinkle;
    public bool WinterBackdrop {get;set;}
    public bool ReducedMotion {get;set;}
    public bool Presents {get;set;}=true;
    public bool WanderingReindeer {get;set;}
    public bool ReindeerAboveWindows {get;set;}
    public bool FestiveGreeting {get;set;}
    public DisplayScope Scope {get;set;}=DisplayScope.MainDisplay;
    public string? PreferredDisplay {get;set;}
    public Dictionary<string,DeskComposition> Displays {get;set;}=new();
    public DeskComposition ForDisplay(string key){if(!Displays.TryGetValue(key,out var c)||c==null)Displays[key]=c=DeskComposition.Festive();return c;}
    public void Sanitize(){
        SnowfallDensity=double.IsFinite(SnowfallDensity)?Math.Clamp(SnowfallDensity,0,1):.65;
        if(!Enum.IsDefined(Lights))Lights=LightMode.Twinkle;if(!Enum.IsDefined(Scope))Scope=DisplayScope.MainDisplay;
        Displays??=new();foreach(var key in Displays.Keys.ToArray()){if(Displays[key]==null)Displays.Remove(key);else Displays[key].Sanitize();}
    }
}
public sealed class SettingsStore(string path)
{
    public static JsonSerializerOptions JsonOptions {get;}=new(){WriteIndented=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase,Converters={new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)}};
    public string? LastError {get;private set;}
    public WinterSettings Load(){
        LastError=null;
        if(!File.Exists(path))return new();
        try { var s=JsonSerializer.Deserialize<WinterSettings>(File.ReadAllText(path),JsonOptions)??new();s.Sanitize();return s; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException) {
            LastError="Settings could not be loaded: "+ex.Message;
            try{File.Copy(path,path+".corrupt-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"),false);}catch{}
            return new();
        }
    }
    public bool Save(WinterSettings value){
        LastError=null;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var temp=path+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(value,JsonOptions));
            if(File.Exists(path))File.Replace(temp,path,path+".bak",true);else File.Move(temp,path);return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){LastError="Settings could not be saved: "+ex.Message;return false;}
    }
}
