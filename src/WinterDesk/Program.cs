using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows;
namespace WinterDesk;
internal static class Program
{
    [STAThread] public static void Main(string[] args){
        if(args.Contains("--gpu-host-smoke-test")){GpuHostSmoke.Run();return;}
        if(args.Contains("--panel-smoke-test")){ControlPanelSmoke.Run();return;}
        if(args.Contains("--smoke-test")){SmokeTest.Run();return;}
        using var mutex=new Mutex(true,@"Local\WinterDesk.Windows.Instance",out bool primary);
        using var reopen=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\WinterDesk.Windows.Reopen");
        if(!primary){reopen.Set();return;}
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                bool gpu=args.Contains("--gpu-renderer");
        string? previewSettings=null;
        if(gpu){
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WinterDesk");
            previewSettings=Path.Combine(folder,"gpu-preview-settings.json");
            var stable=Path.Combine(folder,"settings.json");
            try{if(!File.Exists(previewSettings)&&File.Exists(stable))File.Copy(stable,previewSettings,false);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        var controller=new Controller(app,previewSettings,useGpu:gpu);
        var registration=ThreadPool.RegisterWaitForSingleObject(reopen,(_,_)=>app.Dispatcher.BeginInvoke(new Action(controller.ShowPanel)),null,Timeout.Infinite,false);
        try{controller.Start(!args.Contains("--background"));app.Run();}finally{registration.Unregister(null);controller.Dispose();mutex.ReleaseMutex();}
    }
}
