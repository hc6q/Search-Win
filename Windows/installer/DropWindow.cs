// Shared with the standalone .NET Framework setup prompt. Keep compatible with C# 5.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Search
{
    internal sealed class DropWindow : Form
    {
        const int W = 640, H = 394;
        static readonly Rectangle source = new Rectangle(95, 95, 160, 160);
        static readonly Rectangle target = new Rectangle(385, 95, 160, 160);
        static readonly Rectangle shortcut = new Rectangle(197, 324, 246, 25);
        readonly Bitmap logo;
        readonly bool update, portable, pt, motion;
        readonly int alpha;
        readonly string theme;
        bool dark;
        internal static bool UseDark(bool updating,string preference,bool systemDark)
        {
            if (updating && preference == "Escuro") return true;
            if (updating && preference == "Claro") return false;
            return systemDark;
        }
        static bool SystemDark()
        {
            try
            {
                return (int?)Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme",1) == 0;
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.Security.SecurityException) { return false; }
            catch (System.IO.IOException) { return false; }
        }
        void ReadTheme()
        {
            dark = UseDark(update,theme,SystemDark());
            Invalidate();
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x1A || m.Msg == 0x31A) ReadTheme();
        }
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 15 };
        Point pointer, origin, offset, start;
        bool dragging, zoom, selected;
        int tracking = -1;
        long began;
        float glow;
        Size normal;
        public bool DesktopShortcut { get; private set; }
        string L(string en,string br) { return pt ? br : en; }
        float ScaleFactor { get { return ClientSize.Width / (float)W; } }
        Point Logical(Point p) { return new Point((int)(p.X / ScaleFactor),(int)(p.Y / ScaleFactor)); }

        public DropWindow(int version, bool updating, bool zip, bool portuguese, bool animate, string preference = "Sistema")
        {
            alpha = version; update = updating; portable = zip; pt = portuguese;
            theme = preference; ReadTheme();
            motion = animate && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast;
            Text = "Search " + (update ? L("Update","Atualização") : L("Installer","Instalador"));
            AccessibleName = Text;
            AccessibleDescription = Hint();
            using (var stream = LoadIcon())
            using (var ico = new Icon(stream, 256, 256))
                logo = ico.ToBitmap();
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = update ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            ShowInTaskbar = !update;
            using (var g = CreateGraphics()) normal = new Size((int)(W*g.DpiX/96), (int)(H*g.DpiX/96));
            Size = normal;
            tick.Tick += delegate { Animate(); };
        }
        static System.IO.Stream LoadIcon()
        {
            var stream = typeof(DropWindow).Assembly.GetManifestResourceStream("Search.Drop.ico");
            if (stream == null) throw new InvalidOperationException("Missing setup icon");
            return (System.IO.Stream)stream;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { tick.Dispose(); logo.Dispose(); }
            base.Dispose(disposing);
        }
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width < 2 || Height < 2) return;
            using (var path = Round(new Rectangle(0,0,Width,Height), 11*ScaleFactor))
                Region = new Region(path);
        }
        static GraphicsPath Round(RectangleF r,float radius)
        {
            float d = radius*2;
            var p = new GraphicsPath();
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        static void Box(Graphics g, Rectangle r, int radius, Color color)
        {
            using (var path = Round(r,radius))
            using (var brush = new SolidBrush(color)) g.FillPath(brush,path);
        }
        static void Label(Graphics g,string text,int y,int size,Color color,int center = W/2, bool bold = false)
        {
            using (var font = new Font("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
                g.DrawString(text,font,brush,new PointF(center,y),format);
        }
        static void Stroke(Graphics g, Color color,float width,params Point[] points)
        {
            using (var pen = new Pen(color,width) { StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round })
                g.DrawLines(pen,points);
        }
        static void Folder(Graphics g)
        {
            for(int i=5;i>0;i--) Box(g,new Rectangle(395-i,136-i,140+2*i,99+2*i),13,Color.FromArgb(8,0,25,60));
            using (var back = new GraphicsPath())
            {
                back.AddArc(395,116,22,22,180,90);
                back.AddLine(406,116,435,116);
                back.AddBezier(435,116,444,116,446,127,457,127);
                back.AddArc(513,127,22,22,270,90);
                back.AddLine(535,138,535,200);
                back.AddLine(535,200,395,200);
                back.CloseFigure();
                using (var gradient = new LinearGradientBrush(new Point(0,115),new Point(0,155),Color.FromArgb(99,178,223),Color.FromArgb(25,101,177)))
                    g.FillPath(gradient,back);
            }
            using (var face = Round(new Rectangle(395,136,140,96),10))
            using (var gradient = new LinearGradientBrush(new Point(0,135),new Point(0,234),Color.White,Color.Blue))
            using (var edge = new Pen(Color.FromArgb(70,30,102,162),1))
            {
                gradient.InterpolationColors = new ColorBlend {
                    Positions = new float[]{0,.04f,.83f,.95f,1},
                    Colors = new Color[]{Color.FromArgb(185,232,255),Color.FromArgb(128,202,248),Color.FromArgb(134,210,251),Color.FromArgb(109,190,239),Color.FromArgb(87,162,216)}
                };
                g.FillPath(gradient,face); g.DrawPath(edge,face);
            }
            var blue = Color.FromArgb(83,161,219);
            Stroke(g,blue,7,new Point(451,190),new Point(470,158));
            Stroke(g,blue,7,new Point(460,158),new Point(478,190));
            Stroke(g,blue,7,new Point(441,190),new Point(469,190));
            Stroke(g,blue,7,new Point(478,190),new Point(489,190));
            Stroke(g,blue,7,new Point(444,202),new Point(446,199));
            Stroke(g,blue,7,new Point(479,191),new Point(485,202));
            g.FillEllipse(Brushes.White,389,218,23,23);
            Stroke(g,Color.FromArgb(45,46,52),2.7f,new Point(395,234),new Point(405,224));
            Stroke(g,Color.FromArgb(45,46,52),2.7f,new Point(398,224),new Point(405,224),new Point(405,231));
        }
        string Hint()
        {
            return update ? L("Drag Search to Applications to restart and update.","Arraste o Search até Aplicativos para reiniciar e atualizar.")
                : L("Drag Search to Applications to install.","Arraste o Search até Aplicativos para instalar.");
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            var background=dark ? Color.FromArgb(30,30,33) : Color.FromArgb(241,241,245);
            var selection=dark ? Color.FromArgb(56,56,61) : Color.FromArgb(220,220,226);
            g.Clear(background);
            g.ScaleTransform(ScaleFactor,ScaleFactor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var bar=new SolidBrush(dark ? Color.FromArgb(43,43,47) : Color.FromArgb(227,227,231))) g.FillRectangle(bar,0,0,W,34);
            int[] lights={0xff6059,0xffbf40,0x2ac840};
            for(int i=0;i<3;i++)
                using(var b=new SolidBrush(Color.FromArgb(lights[i] | unchecked((int)0xff000000)))) g.FillEllipse(b,13+i*21,11,12,12);
            Label(g,Text+"  ·  Alpha "+alpha,17,14,dark ? Color.Gainsboro : Color.FromArgb(54,54,59),W/2,true);
            var ink=dark ? Color.WhiteSmoke : Color.FromArgb(34,34,38);
            var grey=dark ? Color.FromArgb(185,185,194) : Color.FromArgb(86,87,95);
            var accent=Color.FromArgb(44,100,213);
            Label(g,Hint(),64,16,ink);
            if(selected || dragging) Box(g,source,10,selection);
            if(glow>0) Box(g,target,10,Color.FromArgb((int)(50*glow),40,110,215));
            bool hot=dragging && target.Contains(pointer);
            if(hot) Box(g,new Rectangle(405,257,120,24),5,accent);
            Label(g,L("Applications","Aplicativos"),268,16,hot?Color.White:ink,465);
            Label(g,"Search",268,16,ink,175);
            Stroke(g,hot?accent:ink,6,new Point(313,160),new Point(328,175),new Point(313,190));
            var state=g.Save();
            g.TranslateTransform(465,175); g.ScaleTransform(1+.045f*glow,1+.045f*glow); g.TranslateTransform(-465,-175);
            Folder(g);
            g.Restore(state);
            if(update)
            {
                Label(g,L("Save your work. Regular tabs reopen. Private tabs close.","Salve seu trabalho. Abas normais reabrem. Abas privadas fecham."),307,13,grey);
                if(portable) Label(g,L("Installs for this Windows account. Your ZIP folder stays unchanged.","Instala nesta conta do Windows. A pasta do ZIP permanece intacta."),327,13,grey);
                Label(g,L("GitHub SHA-256 verification · Unsigned installer","Verificação SHA-256 do GitHub · Instalador sem assinatura digital"),347,12,grey);
            }
            else
            {
                Box(g,new Rectangle(209,329,15,15),4,DesktopShortcut?accent:Color.FromArgb(173,174,180));
                if(DesktopShortcut) Stroke(g,Color.White,2,new Point(212,336),new Point(215,340),new Point(221,333));
                else Box(g,new Rectangle(210,330,13,13),3,background);
                Label(g,L("Create a desktop shortcut","Criar atalho na área de trabalho"),336,13,ink,333);
            }
            Label(g,L("Ctrl + Enter to confirm     ·     Esc to cancel","Ctrl + Enter para confirmar     ·     Esc para cancelar"),374,12,grey);
            if(dragging || began!=0)
            {
                g.DrawImage(logo,125,125,100,100);
                using(var wash=new SolidBrush(Color.FromArgb(155,selection))) g.FillRectangle(wash,124,124,102,102);
            }
            g.DrawImage(logo,112+offset.X,112+offset.Y,126,126);
            using(var border=Round(new Rectangle(0,0,W-1,H-1),11))
            using(var pen=new Pen(Color.FromArgb(65,ink))) g.DrawPath(pen,border);
        }
        void Animate()
        {
            float goal=dragging && target.Contains(pointer)?1:0;
            glow=motion ? glow+(goal-glow)*.32f : goal;
            if(Math.Abs(goal-glow)<.02f) glow=goal;
            if(began!=0)
            {
                double t=(System.Diagnostics.Stopwatch.GetTimestamp()-began)/(System.Diagnostics.Stopwatch.Frequency*.18);
                double k=motion && t<1 ? Math.Pow(1-t,3) : 0;
                offset=new Point((int)(start.X*k),(int)(start.Y*k));
                if(k==0) began=0;
            }
            if(began==0 && glow==goal) tick.Stop();
            Invalidate();
        }
        void ResetDrag()
        {
            dragging=false; Capture=false;
            start=offset; began=System.Diagnostics.Stopwatch.GetTimestamp();
            tick.Start(); Animate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(!Capture && dragging) ResetDrag();
        }
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        static int Light(Point p)
        {
            for(int i=0;i<3;i++) if(new Rectangle(10+i*21,8,18,18).Contains(p)) return i;
            return -1;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left) return;
            origin=pointer=Logical(e.Location);
            tracking=Light(origin);
            if(tracking>=0) return;
            if(origin.Y<34)
            {
                Capture=false;
                SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);
                return;
            }
            selected=source.Contains(origin);
            if(selected)
            {
                began=0; offset=Point.Empty;
                dragging=true; Capture=true;
            }
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            pointer=Logical(e.Location);
            Cursor=dragging || source.Contains(pointer) || Light(pointer)>=0 || (!update && shortcut.Contains(pointer)) ? Cursors.Hand : Cursors.Default;
            if(!dragging) return;
            offset=new Point(pointer.X-origin.X,pointer.Y-origin.Y);
            tick.Start(); Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left) return;
            pointer=Logical(e.Location);
            if(dragging)
            {
                bool accepted=target.Contains(pointer);
                ResetDrag();
                if(accepted) DialogResult=DialogResult.OK;
            }
            else if(tracking>=0 && Light(pointer)==tracking)
            {
                if(tracking==0) DialogResult=DialogResult.Cancel;
                if(tracking==1) WindowState=FormWindowState.Minimized;
                if(tracking==2)
                {
                    zoom=!zoom;
                    var area=Screen.FromControl(this).WorkingArea;
                    double ratio=zoom ? Math.Min(1.35,Math.Min(area.Width/(double)normal.Width,area.Height/(double)normal.Height)) : 1;
                    Size=new Size((int)(normal.Width*ratio),(int)(normal.Height*ratio));
                    CenterToScreen(); Invalidate();
                }
            }
            else if(!update && shortcut.Contains(origin) && shortcut.Contains(pointer))
            {
                DesktopShortcut=!DesktopShortcut; Invalidate();
            }
            tracking=-1;
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(key==Keys.Escape)
            {
                if(dragging) ResetDrag(); else DialogResult=DialogResult.Cancel;
                return true;
            }
            if(key==(Keys.Control|Keys.Enter) && !dragging) { DialogResult=DialogResult.OK; return true; }
            if(key==Keys.Space && !update && !dragging) { DesktopShortcut=!DesktopShortcut; Invalidate(); return true; }
            return base.ProcessCmdKey(ref msg,key);
        }
#if SETUP
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();
        [STAThread]
        static int Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            using(var prompt=new DropWindow(int.Parse(args[0]),false,false,args[1]=="ptbr",true))
            {
                if(prompt.ShowDialog()!=DialogResult.OK) return 0;
                return prompt.DesktopShortcut ? 102 : 101;
            }
        }
#endif
#if SMOKE
        public void TestDrop(string name, bool systemDark)
        {
            Point At(int x,int y) { return new Point((int)(x*ScaleFactor),(int)(y*ScaleFactor)); }
            MouseEventArgs AtMouse(int x,int y) => new MouseEventArgs(MouseButtons.Left,1,At(x,y).X,At(x,y).Y,0);
            void Snapshot(string suffix) {
                using var frame=new Bitmap(Width,Height);
                DrawToBitmap(frame,ClientRectangle);
                frame.Save("panel-"+name+suffix+".png",ImageFormat.Png);
            }
            dark=UseDark(update,theme,systemDark);
            if (dark!=name.EndsWith("-dark")) throw new Exception("Incorrect drop theme");
            Snapshot("");
            OnMouseDown(AtMouse(175,175)); OnMouseUp(AtMouse(340,175));
            if(DialogResult!=DialogResult.None) throw new Exception("Invalid drop accepted");
            OnMouseDown(AtMouse(175,175)); OnMouseMove(AtMouse(420,175));
            Capture=false;
            OnMouseUp(AtMouse(420,175));
            if(DialogResult!=DialogResult.None) throw new Exception("Lost capture accepted");
            OnMouseDown(AtMouse(175,175)); OnMouseMove(AtMouse(410,175));
            for(int i=0;i<15;i++) Animate();
            Snapshot("-drag");
            OnMouseUp(AtMouse(465,175));
            if(DialogResult!=DialogResult.OK) throw new Exception("Drop failed");
        }
#endif
    }
}
