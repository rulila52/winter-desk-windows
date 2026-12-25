using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using WinterDesk.Core;

namespace WinterDesk;

// Synthetic CPU command-recording benchmark; not a physical GPU/frame-rate test.
internal static class RenderBenchmark
{
    public static string Run(){
        var settings=new WinterSettings{WanderingReindeer=true,WinterBackdrop=true,SnowfallDensity=1};
        var composition=DeskComposition.Festive();composition.Surprise(new Random(425));
        var scene=new SceneView(settings,composition,()=>{});var size=new Size(1920,1080);
        scene.Measure(size);scene.Arrange(new Rect(size));
        var add=typeof(SceneView).GetMethod("AddEffect",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!;
        var render=typeof(SceneView).GetMethod("OnRender",BindingFlags.Instance|BindingFlags.NonPublic)!;
        for(int i=0;i<28;i++)add.Invoke(scene,[new Point(150+i%7*230,180+i/7*180),i%2==0]);
        var visual=new DrawingVisual();
        void Frame(){scene.Advance(.033);using var dc=visual.RenderOpen();render.Invoke(scene,[dc]);}
        for(int i=0;i<18;i++)Frame(); // reach snow impacts; populate retained resources
        const int frames=36;
        long before=GC.GetAllocatedBytesForCurrentThread();var watch=Stopwatch.StartNew();
        for(int i=0;i<frames;i++)Frame();
        watch.Stop();long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        return $"Synthetic CPU command recording: {frames} frames, {watch.Elapsed.TotalMilliseconds/frames:F2} ms/frame, {allocated/frames:N0} managed bytes/frame.";
    }
}
