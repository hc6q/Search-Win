using System.Drawing.Drawing2D;
namespace Search;

sealed class GradientSurface
{
    readonly ColorBlend blend=new(24);
    readonly double dx,dy;
    readonly bool grain;
    static readonly Lazy<Bitmap> noise=new(() => {
        var tile=new Bitmap(128,128);
        var rng=new Random(824);
        for(int y=0;y<128;y++)for(int x=0;x<128;x++)
            tile.SetPixel(x,y,Color.FromArgb(rng.Next(13),rng.Next(2)==0?Color.Black:Color.White));
        return tile;
    });
    public GradientSurface(SpaceGradient value, Color basis, bool sample=false)
    {
        bool dark=basis.GetBrightness()<.5;
        double alpha=sample?1:value.Opacity(dark);
        int Mix(int a,int b)=>(int)Math.Round(a+(b-a)*alpha);
        var stops=value.Stops(dark);
        for(int i=0;i<24;i++){
            var c=Color.FromArgb(stops[i]);
            blend.Colors[i]=Color.FromArgb(Mix(basis.R,c.R),Mix(basis.G,c.G),Mix(basis.B,c.B));
            blend.Positions[i]=i/23f;
        }
        double radians=value.Angle%360*Math.PI/180;
        dx=Math.Sin(radians);dy=-Math.Cos(radians);grain=value.Grain;
    }
    (PointF from,PointF to) Axis(Size size,Point offset)
    {
        double half=(Math.Abs(dx*size.Width)+Math.Abs(dy*size.Height))/2+1;
        float x=size.Width/2f-offset.X,y=size.Height/2f-offset.Y;
        return (new(x-(float)(dx*half),y-(float)(dy*half)),new(x+(float)(dx*half),y+(float)(dy*half)));
    }
    public Color At(Size size,Point point)
    {
        var (start,end)=Axis(size,point);
        double t=-(start.X*dx+start.Y*dy)/((end.X-start.X)*dx+(end.Y-start.Y)*dy);
        return blend.Colors[(int)Math.Round(Math.Clamp(t,0,1)*23)];
    }
    public void Fill(Graphics g, Rectangle rect,Size size,Point offset,int radius=0)
    {
        if(rect.Width<2||rect.Height<2)return;
        var (from,to)=Axis(size,offset);
        using var brush=new LinearGradientBrush(from,to,Color.Black,Color.White){InterpolationColors=blend};
        using var path=radius>0?Surface.Round(rect,radius):null;
        void Paint(Brush b){if(path==null)g.FillRectangle(b,rect);else g.FillPath(b,path);}
        Paint(brush);
        if(!grain)return;
        using var texture=new TextureBrush(noise.Value);
        texture.TranslateTransform(-offset.X,-offset.Y);
        Paint(texture);
    }
}

partial class Browser
{
    GradientSurface? wash;
    void InstallWash()
    {
        foreach(Control bar in new Control[]{this,chrome,grip,head,foot,tabs,rightLights,toolbar})
            bar.Paint+=(_,e)=>PaintWash(bar,e.Graphics);
    }
    internal void PaintWash(Control control,Graphics graphics)
    {
        if(wash==null || SystemInformation.HighContrast)return;
        Point offset=Point.Empty;
        for(Control? c=control;c!=this;c=c.Parent){
            if(c==null)return;
            offset.Offset(c.Left,c.Top);
        }
        wash.Fill(graphics,control.ClientRectangle,ClientSize,offset);
    }
    Color CornerTint(int index)
    {
        if(wash==null)return BackColor;
        return wash.At(ClientSize,new((index&1)==0?stage.Left:stage.Right,(index&2)==0?stage.Top:stage.Bottom));
    }
}
