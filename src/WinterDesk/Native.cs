using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using WinterDesk.Core;

namespace WinterDesk;
internal static class Native
{
    const int ExStyle=-20;
    const long Transparent=0x20,ToolWindow=0x80,NoActivate=0x08000000;
    const uint PassiveFlags=0x10|0x200,PositionFlags=PassiveFlags|1|2;
    static readonly IntPtr Bottom=new(1),Top=IntPtr.Zero,Topmost=new(-1),NotTopmost=new(-2);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)]static extern IntPtr GetLong64(IntPtr w,int i);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]static extern IntPtr SetLong64(IntPtr w,int i,IntPtr v);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW",SetLastError=true)]static extern int GetLong32(IntPtr w,int i);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)]static extern int SetLong32(IntPtr w,int i,int v);
    [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RECT r);
    [StructLayout(LayoutKind.Sequential)]struct RECT {public int Left,Top,Right,Bottom;}
    public static void CenterPanel(Window window,Drawing.Rectangle area){
        var h=new WindowInteropHelper(window).EnsureHandle();
        if(h==IntPtr.Zero||!GetWindowRect(h,out var r))return;
        int w=Math.Min(area.Width,Math.Max(1,r.Right-r.Left)),height=Math.Min(area.Height,Math.Max(1,r.Bottom-r.Top));
        SetWindowPos(h,IntPtr.Zero,area.Left+(area.Width-w)/2,area.Top+(area.Height-height)/2,w,height,0x4|0x10|0x200);
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplayDevices(string? device,uint index,ref DisplayDevice data,uint flags);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct DisplayDevice{
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string DeviceKey;
    }
    static IntPtr Handle(Window w)=>new WindowInteropHelper(w).Handle;
    static void Style(IntPtr h,bool passive){
        long style=IntPtr.Size==8?GetLong64(h,ExStyle).ToInt64():GetLong32(h,ExStyle);
        style=passive?style|Transparent|NoActivate|ToolWindow:(style&~(Transparent|NoActivate))|ToolWindow;
        if(IntPtr.Size==8)SetLong64(h,ExStyle,new IntPtr(style));else SetLong32(h,ExStyle,(int)style);
    }
        public static void SetPassive(Window w,bool above)=>SetPassive(Handle(w),above);
    public static void SetPassive(IntPtr h,bool above){
        if(h==IntPtr.Zero)return;Style(h,true);
        SetWindowPos(h,above?Topmost:Bottom,0,0,0,0,PositionFlags|0x20);
    }
        public static void SetInteractive(Window w)=>SetInteractive(Handle(w));
    public static void SetInteractive(IntPtr h){
        if(h==IntPtr.Zero)return;Style(h,false);
        SetWindowPos(h,NotTopmost,0,0,0,0,PositionFlags|0x20);
        SetWindowPos(h,Top,0,0,0,0,1|2|0x200);
    }
        public static void Place(Window w,Drawing.Rectangle r,bool above=false)=>Place(Handle(w),r,above);
    public static void Place(IntPtr h,Drawing.Rectangle r,bool above=false){
        if(h==IntPtr.Zero)return;
        SetWindowPos(h,above?Topmost:Bottom,r.X,r.Y,Math.Max(1,r.Width),Math.Max(1,r.Height),PassiveFlags);
    }
    public static void MoveFloating(Window w,Drawing.Rectangle r){var h=Handle(w);if(h!=IntPtr.Zero)SetWindowPos(h,IntPtr.Zero,r.X,r.Y,Math.Max(1,r.Width),Math.Max(1,r.Height),PassiveFlags|0x4);}
    public static void BottomIfPassive(Window w)=>BottomIfPassive(Handle(w));public static void BottomIfPassive(IntPtr h){if(h!=IntPtr.Zero)SetWindowPos(h,Bottom,0,0,0,0,PositionFlags);}
    internal sealed record Monitor(DisplayIdentity Identity,Drawing.Rectangle Bounds,Drawing.Rectangle Work);
    public static IReadOnlyList<Monitor> Screens(){
        var screens=Forms.Screen.AllScreens;
        var candidates=screens.Select(s=>{
            var d=new DisplayDevice{cb=Marshal.SizeOf<DisplayDevice>()};
            var key="";var name="";
            // EDD_GET_DEVICE_INTERFACE_NAME returns a monitor device interface path.
            for(uint i=0;i<16;i++){
                d.cb=Marshal.SizeOf<DisplayDevice>();
                if(!EnumDisplayDevices(s.DeviceName,i,ref d,1))break;
                if((d.StateFlags&1)!=0 || i==0){key=d.DeviceID??"";name=d.DeviceString??"";if((d.StateFlags&1)!=0)break;}
            }
            if(string.IsNullOrWhiteSpace(name))name=s.DeviceName;
            return new DisplayCandidate(key,s.DeviceName,name+(s.Primary?" (main)":""),s.Primary);
        }).ToArray();
        return DisplayRouting.Resolve(candidates).Select(id=>{
            var s=screens.First(x=>x.DeviceName==id.Candidate.RuntimeId);
            return new Monitor(id,s.Bounds,s.WorkingArea);
        }).ToArray();
    }
}
