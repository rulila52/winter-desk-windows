using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinterDesk.Core;

namespace WinterDesk;
internal static class SmokeTest
{
    public static void Run(){
        string path=Path.Combine(Path.GetTempPath(),"winter-desk-smoke.txt");
        try{
            var settings=new WinterSettings{WanderingReindeer=true};
            var scene=new SceneView(settings,DeskComposition.Festive(),()=>{});
            foreach(var size in new[]{new Size(1280,720),new Size(640,960),new Size(2560,1440)}){
                scene.Measure(size);scene.Arrange(new Rect(size));scene.Advance(.05);
                var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
                bitmap.Render(scene);
                int stride=(int)size.Width*4;var pixels=new byte[stride*(int)size.Height];bitmap.CopyPixels(pixels,stride,0);
                if(!pixels.Where((_,i)=>i%4==3).Any(a=>a>20))throw new Exception("Scene rendered no visible pixels");
                if(size.Width==1280){var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));using var fs=File.Create(Path.Combine(Path.GetTempPath(),"winter-desk-preview.png"));enc.Save(fs);}
            }
            foreach(var size in new[]{new Size(900,190),new Size(420,120),new Size(300,90)}){
                var greeting=new GreetingView();greeting.Measure(size);greeting.Arrange(new Rect(size));
                var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);bitmap.Render(greeting);
                int stride=(int)size.Width*4;var pixels=new byte[stride*(int)size.Height];bitmap.CopyPixels(pixels,stride,0);
                int visible=pixels.Where((_,i)=>i%4==3).Count(alpha=>alpha>20);
                if(visible<100||visible>size.Width*size.Height*.55)throw new Exception("Greeting has missing lettering or opaque background");
                if(pixels[3]!=0||pixels[stride-1]!=0||pixels[^1]!=0)throw new Exception("Greeting corners must stay transparent");
                if(size.Width==900){var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));using var fs=File.Create(Path.Combine(Path.GetTempPath(),"winter-desk-greeting.png"));enc.Save(fs);}
            }
            if(Art.FacesCenter(1800,960)||!Art.FacesCenter(-1800,-960))throw new Exception("Stationary deer must face its own display center");
            File.WriteAllText(path,"PASS: WPF offscreen scene and transparent greeting at multiple sizes; stationary deer direction; no desktop windows opened."+Environment.NewLine+RenderBenchmark.Run());
            Environment.ExitCode=0;
        }catch(Exception e){File.WriteAllText(path,e.ToString());Environment.ExitCode=1;}
    }
}
