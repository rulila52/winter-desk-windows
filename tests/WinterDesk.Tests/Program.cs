using WinterDesk.Core;
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
var c=DeskComposition.Festive();
Check(c.Ornaments.Count==6,"Initial ornaments");Check(c.Garlands.Count>0,"Initial lights");
Check(!TreeGeometry.Contains(new(.02,.95)),"Outside tree");
Check(TreeGeometry.Contains(new(.5,.4)),"Branch interior");
Check(!c.AddOrnament(new(.02,.95),OrnamentColor.Gold),"Outside not added");
Check(c.AddOrnament(new(.5,.4),OrnamentColor.Ruby),"Inside added");
Check(c.AddOrnament(new(.5,.4),OrnamentColor.Ice,true),"Star snapped");
Check(c.Ornaments.Count(o=>o.Star)==1&&c.Ornaments.Single(o=>o.Star).Point==TreeGeometry.StarPoint,"One star");
Check(!TreeGeometry.SegmentFits(new(.5,.4),new(.99,.99)),"Crossing outside rejected");
var old=c.Copy();c.Surprise(new Random(5));
Check(c.Ornaments.All(o=>o.Star||TreeGeometry.Contains(o.Point)),"Random ornaments inside");
Check(c.Garlands.All(g=>g.Points.Zip(g.Points.Skip(1),TreeGeometry.SegmentFits).All(x=>x)),"Garlands entirely inside");
Check(old.Ornaments.Count!=c.Ornaments.Count,"Snapshot independent");
c.AddSnow(new(.5,.1));c.AddSnow(new(.5,.1));c.AddSnow(new(.5,.1));Check(c.Snowmen.Count==1&&c.Snowmen[0].Stage==3,"Snowman stages");
c.Scale=9;c.Tree=new(-4,7);c.Sanitize();Check(c.Scale==1.5&&c.Tree==new DeskPoint(0,1),"Bounded settings");
var a=new DisplayCandidate("path-A","DISPLAY1","Same name",true);
var b=new DisplayCandidate("path-B","DISPLAY2","Same name",false);
var ids=DisplayRouting.Resolve([b,a]);Check(ids[0].Key=="pnp:path-A","Primary sorted");
Check(DisplayRouting.Select(ids,"pnp:path-B")=="pnp:path-B","Selected monitor");
Check(DisplayRouting.Enabled(ids,DisplayScope.MainDisplay).Count==1&&DisplayRouting.Enabled(ids,DisplayScope.AllDisplays).Count==2,"Scope");
var reordered=DisplayRouting.Resolve([a with{RuntimeId="DISPLAY9",Primary=false},b with{Primary=true}]);
Check(reordered.Any(x=>x.Key=="pnp:path-A")&&reordered[0].Key=="pnp:path-B","Stable hardware IDs");
Check(DisplayRouting.Resolve([a,a with{RuntimeId="DISPLAY8"}]).Select(x=>x.Key).Distinct().Count()==2,"Duplicate IDs no collisions");
Check(DisplayRouting.Select(DisplayRouting.Resolve([a]),"pnp:path-B")=="pnp:path-A","Disconnected selection fallback");
Check(DisplayRouting.Select([],null)==null,"No displays");
var temp=Path.Combine(Path.GetTempPath(),"winter-desk-tests-"+Guid.NewGuid());
try{
 var store=new SettingsStore(Path.Combine(temp,"settings.json"));var s=new WinterSettings{Scope=DisplayScope.AllDisplays,PreferredDisplay="pnp:path-B"};
 s.ForDisplay(ids[0].Key).Scale=.8;s.ForDisplay(ids[1].Key).Scale=1.2;
 Check(store.Save(s),"Initial save");s.ForDisplay(ids[0].Key).Scale=1.5;Check(store.Save(s),"Atomic replacement");
 var loaded=store.Load();Check(loaded.Displays.Count==2&&loaded.Displays[ids[0].Key].Scale==1.5&&loaded.Displays[ids[1].Key].Scale==1.2,"Independent monitor save roundtrip");
 Check(loaded.PreferredDisplay==ids[1].Key,"Selection remembered");
 File.WriteAllText(Path.Combine(temp,"settings.json"),"{broken");
 Check(store.Load().DecorationsVisible&&store.LastError!=null&&Directory.GetFiles(temp,"*.corrupt-*").Length==1,"Corrupt preservation");
}finally{Directory.Delete(temp,true);}
Console.WriteLine("PASS: model, branch geometry, ornaments, lights, snowman, bounded saves, stable displays, scope, reconnect, independent compositions, corrupt-file preservation.");
