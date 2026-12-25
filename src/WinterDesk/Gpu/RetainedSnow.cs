using System;
using System.Numerics;
using Vortice;
using Vortice.Direct2D1;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using PixelFormat=Vortice.DCommon.PixelFormat;
using D2Alpha=Vortice.DCommon.AlphaMode;

namespace WinterDesk.Gpu;
internal sealed class RetainedSnow : IDisposable
{
    const int SpriteSize=8,Max=280;
    readonly IDCompositionDevice comp;
    readonly IDCompositionVisual parent;
    readonly IDCompositionVisual? before;
    readonly IDCompositionSurface sprite;
    readonly IDCompositionVisual[] visuals=new IDCompositionVisual[Max];
    readonly (float x,float y,float speed)[] flakes=new (float,float,float)[Max];
    readonly int height;
    bool? moving;
    public int Count{get;private set;}
    public RetainedSnow(IDCompositionDevice comp,IDCompositionVisual parent,ID2D1Device d2d,int width,int height,IDCompositionVisual? before=null)
    {
        this.comp=comp;this.parent=parent;this.height=height;this.before=before;
        comp.CreateSurface(SpriteSize,SpriteSize,Format.B8G8R8A8_UNorm,AlphaMode.Premultiplied,out var surface).CheckError();
        sprite=surface!;
        try{
            // The returned allocation may be an atlas; draw only inside the returned offset.
            using var dxgi=sprite.BeginDraw<IDXGISurface>(null,out var offset);
            try{

                using var dc=d2d.CreateDeviceContext(DeviceContextOptions.None);
                using var bitmap=dc.CreateBitmapFromDxgiSurface(dxgi,new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm,D2Alpha.Premultiplied),96,96,BitmapOptions.Target|BitmapOptions.CannotDraw));
                using var brush=dc.CreateSolidColorBrush(new Color4(.94f,.99f,1,.75f));
                dc.Target=bitmap;dc.BeginDraw();
                dc.PushAxisAlignedClip(new RawRectF(offset.X,offset.Y,offset.X+SpriteSize,offset.Y+SpriteSize),AntialiasMode.Aliased);
                dc.Clear(new Color4(0,0,0,0));
                dc.FillEllipse(new Ellipse(new Vector2(offset.X+4,offset.Y+4),2.3f,2.3f),brush);
                dc.PopAxisAlignedClip();dc.EndDraw().CheckError();dc.Target=null;
            }finally{sprite.EndDraw().CheckError();}
            var rng=new Random(425);
            // Every visual shares one 8x8 premultiplied sprite. DWM advances each animation.
            for(int i=0;i<Max;i++){
                comp.CreateVisual(out var v).CheckError();visuals[i]=v!;
                flakes[i]=(rng.NextSingle()*width,rng.NextSingle()*height,35+rng.NextSingle()*90);
                visuals[i].SetContent(sprite).CheckError();visuals[i].SetOffsetX(flakes[i].x).CheckError();
            }
        }catch{Dispose();throw;}
    }
    void Configure(int index,bool animate,double elapsed)
    {
        var f=flakes[index];var v=visuals[index];
        float y=(float)((f.y+elapsed*f.speed+SpriteSize)%(height+SpriteSize*2)-SpriteSize);
        if(!animate){v.SetOffsetY(y).CheckError();return;}
        double duration=(height+SpriteSize*2)/f.speed,first=Math.Max(.000001,(height+SpriteSize-y)/f.speed);
        comp.CreateAnimation(out var animation).CheckError();using var a=animation!;
        a.AddCubic(0,y,f.speed,0,0).CheckError();
        a.AddCubic(first,-SpriteSize,f.speed,0,0).CheckError();
        a.AddRepeat(first+duration,duration).CheckError();
        v.SetOffsetY(a).CheckError();
    }
    public bool Update(int density,bool animate,double elapsed)
    {
        density=Math.Clamp(density,0,Max);
        if(density==Count&&moving==animate)return false;
        int previous=Count;
        for(int i=density;i<previous;i++)parent.RemoveVisual(visuals[i]).CheckError();
        for(int i=previous;i<density;i++){parent.AddVisual(visuals[i],before==null,before).CheckError();Configure(i,animate,elapsed);}
        if(moving!=animate)for(int i=0;i<Math.Min(previous,density);i++)Configure(i,animate,elapsed);
        Count=density;moving=animate;comp.Commit().CheckError();return true;
    }
    public void Dispose()
    {
        for(int i=0;i<Count;i++)parent.RemoveVisual(visuals[i]);
        foreach(var v in visuals)v?.Dispose();sprite.Dispose();
    }
}
