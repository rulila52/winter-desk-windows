using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using WinterDesk.Core;
using WinterDesk.Gpu;

namespace WinterDesk;

// Real native HWND + hardware renderer lifecycle without showing any desktop window
// or touching actual saves/tray/auto-start. Physical cross-process click-through is
// deliberately not inferred from this test.
internal static class GpuHostSmoke
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Await(Func<bool> condition,SceneRenderer[] renderers,string name){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(!condition()){
            var error=renderers.Select(r=>r.LastError).FirstOrDefault(e=>e!=null);
            if(error!=null)throw new Exception(name+": "+error);
            if(watch.Elapsed.TotalSeconds>15)throw new TimeoutException(name);
            Thread.Sleep(20);
        }
    }
    public static void Run(){
        string log=Path.Combine(Path.GetTempPath(),"winter-desk-gpu-host-smoke.txt");
        GpuOverlayWindow? a=null,b=null;
        SceneRenderer? ra=null,rb=null;
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var settings=new WinterSettings{WanderingReindeer=true};
            var ids=DisplayRouting.Resolve([new DisplayCandidate("gpu-A","GPU1","A",true),new DisplayCandidate("gpu-B","GPU2","B",false)]);
            var ma=new Native.Monitor(ids[0],new System.Drawing.Rectangle(0,0,800,600),new System.Drawing.Rectangle(0,0,800,600));
            var mb=new Native.Monitor(ids[1],new System.Drawing.Rectangle(-600,0,600,800),new System.Drawing.Rectangle(-600,0,600,800));
            int savesA=0,savesB=0;
            a=new GpuOverlayWindow(ma,settings,settings.ForDisplay(ids[0].Key),()=>savesA++,_=>{},e=>throw new Exception(e));
            b=new GpuOverlayWindow(mb,settings,settings.ForDisplay(ids[1].Key),()=>savesB++,_=>{},e=>throw new Exception(e));
            ra=a.StartHiddenForTest();rb=b.StartHiddenForTest();
            var renderers=new[]{ra,rb};
            Await(()=>ra.Ready&&rb.Ready&&ra.Frames>=3&&rb.Frames>=3,renderers,"Hidden GPU hardware scene initialization");
            Check(!a.IsVisible&&!b.IsVisible,"No visible native host in smoke");
            var sa=(GpuSceneSurface)a.Scene;var sb=(GpuSceneSurface)b.Scene;
            int firstAdoptions=ra.Adoptions,secondAdoptions=rb.Adoptions;
            sa.Configure(DeskMode.Decorate,DeskTool.Ornament,OrnamentColor.Ice,false);
            var layout=SceneLayout.CalculateScaled(ma.Work.Width,ma.Work.Height,1,sa.Composition.Tree,sa.Composition.Scale);
            // Use an explicit composition change (independent of physical DPI) and shared
            // gesture tests separately cover all actual pointer tools.
            sa.Composition.AddOrnament(new(.5,.4),OrnamentColor.Ice);sa.InvalidateVisual();
            Await(()=>ra.Adoptions>firstAdoptions,renderers,"Edited GPU scene adopts latest asset");
            Check(rb.Adoptions==secondAdoptions&&savesB==0,"Editing one display must not rebake the other");
            sa.Configure(DeskMode.Play,DeskTool.Snowball,OrnamentColor.Ruby,false);sa.Press(100,200);sa.ClearEffects();
            settings.ReducedMotion=true;sa.InvalidateVisual();sb.InvalidateVisual();
            a.Hide();b.Hide();Check(!a.IsVisible&&!b.IsVisible,"Hide stays non-visible");
            a.Close();b.Close();a=null;b=null;
            Await(()=>ra.Completed&&rb.Completed,renderers,"Independent renderer cancellation");
            Check(ra.LastError==null&&rb.LastError==null,"No renderer failure after hide/quit");
            File.WriteAllText(log,"PASS: two real hidden no-redirection HWND/hardware GPU hosts, independent scene adoption, mode/edit effect/clear, reduced motion, hide/close, renderer cancellation. No visible desktop layer opened; physical mouse/foreground/Win+D still require user acceptance.");
            Environment.ExitCode=0;
        }catch(Exception e){File.WriteAllText(log,e.ToString());Environment.ExitCode=1;}
        finally{a?.Close();b?.Close();}
    }
}
