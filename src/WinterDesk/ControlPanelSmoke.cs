using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WinterDesk.Core;

namespace WinterDesk;
internal static class ControlPanelSmoke
{
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    public static void Run(){
        string output=Path.Combine(Path.GetTempPath(),"winter-desk-panel-smoke.txt");
        string settings=Path.Combine(Path.GetTempPath(),"winter-desk-panel-"+Guid.NewGuid().ToString("N")+".json");
        Controller? controller=null;ControlPanel? panel=null;
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Check(Program.PreferGpu([])&&Program.PreferGpu(["--background"])&&!Program.IsGpuPreview([]),"Installed and background launch must use GPU without preview isolation");
            Check(!Program.PreferGpu(["--wpf-renderer"])&&Program.IsGpuPreview(["--gpu-renderer"]),"Explicit fallback/preview flags");
            controller=new Controller(app,settings,useGpu:true);
            Check(!controller.IsGpuPreview,"Normal GPU panel must not be a preview");
            panel=controller.EnsurePanel();
            var root=(DockPanel)panel.Content;
            var tabs=root.Children.OfType<TabControl>().Single();
            var atmosphere=(ScrollViewer)((TabItem)tabs.Items[0]).Content;
            var controls=(StackPanel)atmosphere.Content;
            var snow=controls.Children.OfType<CheckBox>().Single(x=>x.Content.Equals("Falling snow"));
            var motion=controls.Children.OfType<CheckBox>().Single(x=>x.Content.Equals("Reduce motion"));
            var deer=controls.Children.OfType<CheckBox>().Single(x=>x.Content.Equals("Wandering reindeer"));
            var above=controls.Children.OfType<CheckBox>().Single(x=>x.Content.Equals("Let the reindeer walk above windows"));
            var density=controls.Children.OfType<Slider>().Single();
            Check(density.IsEnabled&&!above.IsEnabled,"Incorrect initial dependent states");
            atmosphere.Measure(new Size(400,200));atmosphere.Arrange(new Rect(0,0,400,200));
            atmosphere.ScrollToVerticalOffset(100);atmosphere.UpdateLayout();
            double offset=atmosphere.VerticalOffset;
            snow.IsChecked=false;
            Check(!controller.Settings.Snowfall&&!density.IsEnabled,"Snow disabled state should synchronize");
            snow.IsChecked=true;motion.IsChecked=true;
            Check(!density.IsEnabled,"Reduced motion must disable density slider");
            motion.IsChecked=false;deer.IsChecked=true;
            Check(density.IsEnabled&&above.IsEnabled,"Dependent controls must re-enable");
            deer.IsChecked=false;
            Check(!above.IsEnabled,"Above-window option must remain present but disabled");
            Check(ReferenceEquals(root,panel.Content)&&ReferenceEquals(atmosphere,((TabItem)tabs.Items[0]).Content),"Panel or scroll viewer was rebuilt");
            Check(Math.Abs(offset-atmosphere.VerticalOffset)<.01,"Settings refresh changed scroll offset");
            tabs.SelectedIndex=2;
            var play=(StackPanel)((ScrollViewer)((TabItem)tabs.Items[2]).Content).Content;
            var tool=play.Children.OfType<ComboBox>().Single();
            var hint=play.Children.OfType<TextBlock>().Single(x=>x.Text=="Enable presents in Decorate first.");
            controller.Settings.Presents=false;controller.Apply();tool.SelectedIndex=2;
            Check(hint.Visibility==Visibility.Visible,"Gifts hint should be visible");
            controller.Settings.Presents=true;controller.Apply();
            Check(hint.Visibility==Visibility.Hidden,"Gifts hint should reserve layout when inactive");
            Check(tabs.SelectedIndex==2&&tool.SelectedIndex==2&&ReferenceEquals(play,((ScrollViewer)((TabItem)tabs.Items[2]).Content).Content),"Refresh lost active tab/tool");
            Check(!panel.IsVisible,"No real settings window should be shown during this test");
            File.WriteAllText(output,"PASS: Default GPU launch, explicit WPF and preview flags, stable settings controls, dependent options, scroll offset and active tab/tool (offscreen, isolated settings).");
            Environment.ExitCode=0;
        }catch(Exception e){File.WriteAllText(output,e.ToString());Environment.ExitCode=1;}
        finally{
            controller?.Dispose();panel?.Close();
            foreach(var file in new[]{settings,settings+".tmp",settings+".bak"})try{if(File.Exists(file))File.Delete(file);}catch{}
        }
    }
}
