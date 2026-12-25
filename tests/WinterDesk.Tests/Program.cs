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
// Old settings omit the new flag; even a downgrade can read all previous fields and use the mono fallback.
var legacy=System.Text.Json.JsonSerializer.Deserialize<Garland>("{\"points\":[{\"x\":0.45,\"y\":0.4},{\"x\":0.55,\"y\":0.4}],\"color\":\"gold\",\"tinsel\":false}",SettingsStore.JsonOptions)!;
Check(!legacy.Multicolor&&legacy.Color==OrnamentColor.Gold,"Legacy light color preserved");
Check(!System.Text.Json.JsonSerializer.Serialize(legacy,SettingsStore.JsonOptions).Contains("multicolor"),"Legacy monochrome save unchanged");
var colorful=legacy with{Multicolor=true};
var pattern=new[]{OrnamentColor.Ruby,OrnamentColor.Gold,OrnamentColor.Green,OrnamentColor.Ice,OrnamentColor.Pearl};
Check(Enumerable.Range(0,20).All(i=>GarlandLighting.ColorFor(colorful,i)==pattern[i%pattern.Length]),"Stable multicolor bulbs");
Check(Enumerable.Range(0,10).All(i=>GarlandLighting.ColorFor(legacy,i)==legacy.Color),"Monochrome bulbs preserved");
var restored=System.Text.Json.JsonSerializer.Deserialize<Garland>(System.Text.Json.JsonSerializer.Serialize(colorful,SettingsStore.JsonOptions),SettingsStore.JsonOptions)!;
Check(restored.Multicolor&&restored.Color==legacy.Color,"Multicolor roundtrip with old color fallback");
var decorated=new DeskComposition();Check(decorated.AddGarland(legacy.Points,OrnamentColor.Gold,false,true),"Draw multicolor light stroke");
Check(decorated.AddGarland(legacy.Points,OrnamentColor.Ice,true,true),"Draw tinsel with multicolor selection");
decorated.Sanitize();Check(decorated.Garlands.Count==2&&decorated.Garlands[0].Multicolor&&!decorated.Garlands[1].Multicolor&&decorated.Copy().Garlands[0].Multicolor,"Multicolor only for lights; survives sanitize and undo copy");
var high=GarlandLighting.Brightness(LightMode.Twinkle,false,Math.PI/2/2.7,0);var low=GarlandLighting.Brightness(LightMode.Twinkle,false,3*Math.PI/2/2.7,0);
Check(Math.Abs(high-1)<1e-8&&Math.Abs(low-.16)<1e-8,"Smooth bright/dim phases");
Check(GarlandLighting.Brightness(LightMode.Twinkle,false,0,0)!=GarlandLighting.Brightness(LightMode.Twinkle,false,0,1),"Adjacent bulbs staggered");
Check(Enumerable.Range(0,20).All(i=>GarlandLighting.Brightness(LightMode.Twinkle,true,i,0)==1&&GarlandLighting.Brightness(LightMode.Steady,false,i,0)==1&&GarlandLighting.Brightness(LightMode.Off,true,i,0)==0),"Reduced motion steady; Off remains off");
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
foreach(var (w,h) in new[]{(1920d,1080d),(1080d,1920d),(2560d,1440d),(640d,360d)}){
 foreach(var tree in new[]{new DeskPoint(0,0),new DeskPoint(.19,.04),new DeskPoint(1,1)}){
  var layout=SceneLayout.Calculate(w,h,tree,1.5);
  Check(layout.Left>=-1e-8&&layout.Left+300*layout.Scale<=w+1e-8,"Tree layout horizontal fit");
  Check(layout.Baseline<=h&&layout.Baseline-400*layout.Scale>=0,"Tree layout vertical fit");
  var p=new DeskPoint(.45,.7);var px=layout.TreePixel(p);
  Check(layout.TreePoint(px.X,px.Y).Distance(p)<1e-8,"Shared tree-coordinate roundtrip");
  var q=layout.PixelPoint(p);Check(layout.Normalized(q.X,q.Y).Distance(p)<1e-8,"Shared scene-coordinate roundtrip");
 }
}
var gesture=new SceneInteraction();
var edit=new DeskComposition{Tree=new(.3,.08)};
SceneLayout EditLayout()=>SceneLayout.Calculate(1920,1080,edit.Tree,edit.Scale);
SceneGesture Press(DeskMode mode,DeskTool tool,DeskPoint point,bool presents=true){
 var l=EditLayout();var xy=l.TreePixel(point);return gesture.Press(edit,l,mode,tool,OrnamentColor.Gold,presents,xy.X,xy.Y);
}
void Drag(DeskPoint p){var l=EditLayout();var xy=l.TreePixel(p);gesture.Drag(edit,l,xy.X,xy.Y);}
Check(!Press(DeskMode.Atmosphere,DeskTool.Ornament,new(.5,.4)).Persist&&edit.Ornaments.Count==0,"Passive mode never edits");
Check(!Press(DeskMode.Decorate,DeskTool.Ornament,new(.02,.95)).Persist,"Outside branch rejected");
Check(Press(DeskMode.Decorate,DeskTool.Ornament,new(.5,.4)).Persist&&edit.Ornaments.Count==1,"Shared ornament placement");
Check(Press(DeskMode.Decorate,DeskTool.Ornament,new(.5,.4)).Capture,"Existing ornament drag selected");
Drag(new(.52,.4));Drag(new(.01,.99));
Check(gesture.Finish(edit,DeskTool.Ornament,OrnamentColor.Gold,false)&&!gesture.Active&&edit.Ornaments[0].Point.Distance(new(.52,.4))<1e-8,"Drag remains on branch and release resets");
Check(Press(DeskMode.Decorate,DeskTool.Star,new(.5,.4)).Persist&&edit.Ornaments.Single(o=>o.Star).Point==TreeGeometry.StarPoint,"Shared star snap");
Check(Press(DeskMode.Decorate,DeskTool.Lights,new(.45,.4)).Capture,"Start garland");
Drag(new(.55,.4));Drag(new(.99,.99));Drag(new(.56,.4));
Check(gesture.Stroke.Count==2&&gesture.Finish(edit,DeskTool.Lights,OrnamentColor.Gold,true)&&edit.Garlands.Single().Multicolor,"Stroke stops at branch boundary, multicolor preserved");
Check(Press(DeskMode.Decorate,DeskTool.Tinsel,new(.45,.4)).Capture,"Start tinsel");
Drag(new(.55,.4));
Check(gesture.Finish(edit,DeskTool.Tinsel,OrnamentColor.Gold,true)&&edit.Garlands.Last().Tinsel&&!edit.Garlands.Last().Multicolor,"Tinsel ignores multicolor");
Check(!Press(DeskMode.Decorate,DeskTool.MoveTree,new(.01,.95)).Capture,"Move must start on tree");
Check(Press(DeskMode.Decorate,DeskTool.MoveTree,new(.5,.4)).Capture,"Capture tree");
var beforeTree=edit.Tree;var oldLayout=EditLayout();var startPoint=oldLayout.TreePixel(new(.5,.4));
gesture.Drag(edit,oldLayout,startPoint.X+50,startPoint.Y);
Check(gesture.Finish(edit,DeskTool.MoveTree,OrnamentColor.Gold,false)&&edit.Tree.X>beforeTree.X,"Move tree uses scene coordinates");
Check(Press(DeskMode.Play,DeskTool.Gifts,new(.5,.05),false).Effect==SceneEffectKind.None,"Disabled presents cannot burst");
Check(Press(DeskMode.Play,DeskTool.Gifts,new(.5,.05)).Effect==SceneEffectKind.Gift,"Present hit target");
Check(Press(DeskMode.Play,DeskTool.Gifts,new(.5,.9)).Effect==SceneEffectKind.None,"No burst outside presents");
Check(Press(DeskMode.Play,DeskTool.Snowball,new(.99,.9)).Effect==SceneEffectKind.Snowball,"Play snowballs independent of tree");
var snow=EditLayout().PixelPoint(new(.9,.2));
for(int i=0;i<3;i++)Check(gesture.Press(edit,EditLayout(),DeskMode.Play,DeskTool.Snowman,OrnamentColor.Gold,true,snow.X,snow.Y).Persist,"Snowman persists");
Check(edit.Snowmen.Single().Stage==3,"Shared snowman stages");
Check(gesture.Press(edit,EditLayout(),DeskMode.Decorate,DeskTool.Erase,OrnamentColor.Gold,true,snow.X,snow.Y).Persist&&edit.Snowmen.Count==0,"Shared snowman erasure");
var dip=SceneLayout.Calculate(1280,720,new(.19,.04),1);
var physical=SceneLayout.CalculateScaled(1920,1080,1.5,new(.19,.04),1);
Check(Math.Abs(physical.Scale-dip.Scale*1.5)<1e-8&&Math.Abs(physical.Baseline-dip.Baseline*1.5)<1e-8,"DPI-equivalent scene layout");
var dpiPoint=physical.TreePixel(new(.5,.4));Check(physical.TreePoint(dpiPoint.X,dpiPoint.Y).Distance(new(.5,.4))<1e-8,"Physical DPI hit target");
Console.WriteLine("PASS: renderer-neutral input gestures, branch limits, drag/release, star/tinsel/multicolor, gift hit targets, snowball and snowman.");
Console.WriteLine("PASS: model, branch geometry, ornaments, lights, snowman, bounded saves, stable displays, scope, reconnect, independent compositions, corrupt-file preservation.");
