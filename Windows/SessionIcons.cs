using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Search;

partial class Browser
{
    // Only tabs in a session snapshot carry a small fixed-size BGRA thumbnail.
    // No history index or URL lookup, and restoring a tab needs no network request.
    const int IconSize=16, IconBytes=IconSize*IconSize*4;
    readonly Dictionary<Page,Bitmap> restoredIcons=[];
    void DropIcon(Page page)
    {
        if(restoredIcons.Remove(page,out var old))old.Dispose();
        page.IconPixels=null;
    }
    void SaveIcon(Page page,Image image)
    {
        if(page.Private || page.Draft || !Address.Web(page.Url))return;
        using var small=new Bitmap(IconSize,IconSize,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(small))g.DrawImage(image,0,0,IconSize,IconSize);
        var pixels=new byte[IconBytes];
        var bits=small.LockBits(new Rectangle(0,0,IconSize,IconSize),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try { Marshal.Copy(bits.Scan0,pixels,0,pixels.Length); }
        finally {small.UnlockBits(bits);}
        DropIcon(page);
        page.IconPixels=pixels;
        Program.Dirty=true;
    }
    Image? TabImage(Page page)
    {
        if(live.GetValueOrDefault(page)?.Favicon is Image icon)return icon;
        if(page.Private || page.Draft || page.IconPixels is not {Length:IconBytes} pixels)return null;
        if(restoredIcons.TryGetValue(page,out var existing))return existing;
        var image=new Bitmap(IconSize,IconSize,PixelFormat.Format32bppArgb);
        var bits=image.LockBits(new Rectangle(0,0,IconSize,IconSize),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        try {Marshal.Copy(pixels,0,bits.Scan0,IconBytes);}
        finally {image.UnlockBits(bits);}
        return restoredIcons[page]=image;
    }
}
