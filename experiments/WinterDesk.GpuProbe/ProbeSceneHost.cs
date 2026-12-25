using System;
using System.Collections.Generic;
using System.Windows.Forms;
using WinterDesk.Core;
using WinterDesk.Gpu;

namespace WinterDesk.GpuProbe;

// UI-thread host for the controlled preview windows only. The interaction itself is
// the same renderer-independent model used by the stable WPF implementation.
internal sealed class ProbeSceneHost
{
    readonly SurfaceForm surface;
    readonly RenderWorker renderer;
    readonly ProbeState state;
    readonly SceneInteraction interaction=new();
    readonly Random random=new(425);
    DeskComposition composition=OriginalSceneAssets.Sample();
    DeskComposition? undo;
    bool finishing;
    public Action? Selected;
    public ProbeSceneHost(SurfaceForm surface,RenderWorker renderer,ProbeState state){
        this.surface=surface;this.renderer=renderer;this.state=state;
        surface.MouseDown+=(_,e)=>Press(e);
        surface.MouseMove+=(_,e)=>Drag(e);
        surface.MouseUp+=(_,e)=>{if(e.Button==MouseButtons.Left)Finish();};
        surface.MouseCaptureChanged+=(_,_)=>{if(!surface.Capture)Finish();};
    }
    SceneLayout Layout()=>SceneLayout.Calculate(surface.ClientSize.Width,surface.ClientSize.Height,composition.Tree,composition.Scale);
    void Press(MouseEventArgs e){
        Selected?.Invoke();
        if(state.Mode==DeskMode.Atmosphere)return;
        // Right click is a diagnostic burst shortcut in this test window only.
        if(e.Button==MouseButtons.Right&&state.Mode==DeskMode.Play){renderer.AddEffect(e.X,e.Y,true);return;}
        if(e.Button!=MouseButtons.Left)return;
        var result=interaction.Press(composition,Layout(),state.Mode,state.Tool,state.Color,state.Presents,e.X,e.Y);
        if(result.Capture)surface.Capture=true;
        if(result.Persist){composition.Sanitize();Publish();}
        if(result.Effect!=SceneEffectKind.None)renderer.AddEffect(e.X,e.Y,result.Effect==SceneEffectKind.Gift);
    }
    void Drag(MouseEventArgs e){
        if(state.Mode!=DeskMode.Decorate||e.Button!=MouseButtons.Left)return;
        if(interaction.Drag(composition,Layout(),e.X,e.Y))Publish();
    }
    public void Finish(){
        if(finishing)return;
        finishing=true;
        try{
            bool active=interaction.Active;
            if(interaction.Finish(composition,state.Tool,state.Color,state.Multicolor)){composition.Sanitize();Publish();}
            else if(active)Publish(); // clear discarded live stroke
            if(surface.Capture)surface.Capture=false;
        }finally{finishing=false;}
    }
    public void Publish(){
        var copy=composition.Copy();
        if(interaction.Stroke.Count>1)copy.Garlands.Add(new Garland([..interaction.Stroke],state.Color,state.Tool==DeskTool.Tinsel,state.Multicolor&&state.Tool==DeskTool.Lights));
        renderer.Publish(new SceneRequest(copy,state.Presents,state.Backdrop));
    }
    public void Surprise(){Finish();undo=composition.Copy();composition.Surprise(random);Publish();}
    public void Undress(){Finish();undo=composition.Copy();composition.Ornaments.Clear();composition.Garlands.Clear();Publish();}
    public void Reset(){Finish();undo=composition.Copy();composition=DeskComposition.Festive();Publish();}
    public void Undo(){Finish();if(undo is {} old){composition=old;undo=null;Publish();}}
    public void ClearEffects()=>renderer.ClearEffects();
}
