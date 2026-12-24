using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinterDesk.Core;

namespace WinterDesk;
internal sealed partial class ControlPanel
{
    StackPanel Atmosphere(){
        var p=Stack();p.Children.Add(Text("Decorations are always click-through in Atmosphere mode.",13,Muted));
        Label(p,"Show on");
        p.Children.Add(Combo(Enum.GetValues<DisplayScope>(),c.Settings.Scope,c.SetScope,v=>v==DisplayScope.MainDisplay?"Main display":"All displays"));
        p.Children.Add(Text("Each monitor keeps its own tree, ornaments and snowmen.",12,Muted));Rule(p);
        p.Children.Add(Check("Falling snow",c.Settings.Snowfall,v=>{c.Settings.Snowfall=v;c.Apply();Refresh();}));
        Label(p,"Snow density");
        var snow=new Slider{Minimum=0,Maximum=1,Value=c.Settings.SnowfallDensity,Margin=new Thickness(0,0,0,10),IsEnabled=c.Settings.Snowfall&&!c.Settings.ReducedMotion};
        snow.ValueChanged+=(_,e)=>{c.Settings.SnowfallDensity=e.NewValue;c.Apply();};p.Children.Add(snow);
        Label(p,"Tree lights");
        p.Children.Add(Combo(Enum.GetValues<LightMode>(),c.Settings.Lights,v=>{c.Settings.Lights=v;c.Apply();}));
        p.Children.Add(Check("Winter backdrop (temporary)",c.Settings.WinterBackdrop,v=>{c.Settings.WinterBackdrop=v;c.Apply();}));
        Rule(p);
        p.Children.Add(Check("Wandering reindeer",c.Settings.WanderingReindeer,v=>{c.Settings.WanderingReindeer=v;c.Apply();Refresh();}));
        var above=Check("Let the reindeer walk above windows",c.Settings.ReindeerAboveWindows,v=>{c.Settings.ReindeerAboveWindows=v;c.Apply();});
        above.IsEnabled=c.Settings.WanderingReindeer;above.Margin=new Thickness(18,3,0,10);p.Children.Add(above);
        p.Children.Add(Check("Occasional Merry Christmas greeting",c.Settings.FestiveGreeting,v=>{c.Settings.FestiveGreeting=v;c.Apply();}));
        p.Children.Add(Text("Appears for 3.5 seconds every 4–9 minutes, without taking input.",12,Muted));p.Children.Add(Button("Preview greeting",c.PreviewGreeting));
        p.Children.Add(Check("Reduce motion",c.Settings.ReducedMotion,v=>{c.Settings.ReducedMotion=v;c.Apply();Refresh();}));
        return p;
    }
    StackPanel Decorate(){
        var p=Stack();p.Children.Add(Text("Choose a tool, then start on the selected monitor. Esc or switching apps restores normal input.",13,Muted));Label(p,"Tool");
        var tools=new[]{DeskTool.Ornament,DeskTool.Lights,DeskTool.Tinsel,DeskTool.Star,DeskTool.MoveTree,DeskTool.Erase};
        p.Children.Add(Combo(tools,decorateTool,v=>{decorateTool=v;},v=>v==DeskTool.MoveTree?"Move tree":v.ToString()));
        Label(p,"Color");var colors=new WrapPanel{Margin=new Thickness(0,1,0,8)};
        foreach(var col in Enum.GetValues<OrnamentColor>()){
            var b=Button(col.ToString(),()=>{color=col;Refresh();});
            b.Background=Art.Paint(col);b.Foreground=col==OrnamentColor.Ruby?Brushes.White:Brushes.Black;
            b.BorderThickness=new Thickness(col==color?3:1);b.BorderBrush=col==color?Navy:Art.Ink(.65,.72,.74);colors.Children.Add(b);
        }
        p.Children.Add(colors);
        p.Children.Add(Text("Hang baubles on branches; drag to draw a continuous garland. Stars snap to the top. Move tree by dragging its branches.",12,Muted));
        var start=Button("Start on desktop",()=>c.Begin(DeskMode.Decorate,decorateTool,color),true);start.IsEnabled=c.Composition!=null&&c.Settings.DecorationsVisible;p.Children.Add(start);
        Rule(p);
        Label(p,"Tree size");
        var slider=new Slider{Minimum=.55,Maximum=1.5,Value=c.Composition?.Scale??1,IsEnabled=c.Composition!=null,Margin=new Thickness(0,0,0,10)};
        slider.ValueChanged+=(_,e)=>{if(c.Composition!=null){c.Composition.Scale=e.NewValue;c.Apply();}};p.Children.Add(slider);
        p.Children.Add(Check("Presents under the tree",c.Settings.Presents,v=>{c.Settings.Presents=v;c.Apply();Refresh();}));
        var row=new WrapPanel();row.Children.Add(Button("Surprise me",c.Surprise));
        var undo=Button("Undo",c.Undo);undo.IsEnabled=c.CanUndo;row.Children.Add(undo);
        row.Children.Add(Button("Undress tree",()=>{if(MessageBox.Show(this,"Remove ornaments and garlands from this display?","Winter Desk",MessageBoxButton.YesNo)==MessageBoxResult.Yes)c.Undress();}));
        row.Children.Add(Button("Reset",()=>{if(MessageBox.Show(this,"Restore the original composition on this display?","Winter Desk",MessageBoxButton.YesNo)==MessageBoxResult.Yes)c.ResetComposition();}));
        p.Children.Add(row);return p;
    }
    StackPanel Play(){
        var p=Stack();p.Children.Add(Text("Play on the selected screen. Use Esc or Alt+Tab to finish safely.",13,Muted));Label(p,"Activity");
        var tools=new[]{DeskTool.Snowball,DeskTool.Snowman,DeskTool.Gifts};
        p.Children.Add(Combo(tools,playTool,v=>{playTool=v;Refresh();},v=>v switch{DeskTool.Snowball=>"Throw snowballs",DeskTool.Snowman=>"Build a snowman",_=>"Open presents"}));
        p.Children.Add(Text("Snowballs melt on their own. Click the same spot three times to build a snowman; click a gift for a burst of stars.",13,Muted));
        var start=Button("Start on desktop",()=>c.Begin(DeskMode.Play,playTool,color),true);
        start.IsEnabled=c.Composition!=null&&c.Settings.DecorationsVisible&&(playTool!=DeskTool.Gifts||c.Settings.Presents);p.Children.Add(start);
        if(playTool==DeskTool.Gifts&&!c.Settings.Presents)p.Children.Add(Text("Enable presents in Decorate first.",12,Muted));
        p.Children.Add(Button("Clear snowballs and bursts",c.ClearSnowballs));return p;
    }
}
