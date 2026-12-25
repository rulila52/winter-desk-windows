using WinterDesk.Core;

namespace WinterDesk;

// The controller and settings/tray lifecycle don't care which renderer owns a scene.
internal interface ISceneSurface
{
    DeskComposition Composition {get;set;}
    void InvalidateVisual();
    bool Advance(double dt);
    void ClearEffects();
}
internal interface IOverlayHost
{
    Native.Monitor Monitor {get;}
    ISceneSurface Scene {get;}
    bool IsVisible {get;}
    bool OwnsForeground {get;}
    void ShowPassive();
    void Hide();
    void ChangeMonitor(Native.Monitor monitor);
    bool Begin(DeskMode mode,DeskTool tool,OrnamentColor col,bool multicolor=false);
    void Finish();
    void RefreshBottom();
    void Close();
}
