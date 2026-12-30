using System.Drawing.Drawing2D;
namespace Search;

partial class Browser
{
    SpaceGradient? EditGradient(Form owner,SpaceGradient? original)
    {
        var draft=original is { Valid:true } ? original : SpaceGradient.Presets[1].Gradient;
        using var f=Dialog("Space Gradient",408);
        T Put<T>(T c,int x,int y,int w,int h) where T:Control
        {
            c.SetBounds(Px(x),Px(y),Px(w),Px(h));f.Controls.Add(c);return c;
        }
        Button Action(string title,int x,int y,int width,Action run,bool primary=false)
        {
            var b=Put(Btn(title,run),x,y,width,32);Pill(b,primary);return b;
        }
        var preview=Put(new BufferedPanel{BackColor=paper},22,52,556,96);
        preview.Paint+=(_,e)=>{
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            new GradientSurface(draft,paper).Fill(e.Graphics,preview.ClientRectangle,preview.Size,Point.Empty,Px(14));
            InterfaceText.Draw(e.Graphics,"Search",Font,preview.ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        };
        var presets=new List<SettingButton>();
        var stops=new List<SettingButton>();
        void RefreshDraft(){
            preview.Invalidate();
            foreach(var button in presets.Concat(stops))button.Invalidate();
        }
        for(int i=0;i<SpaceGradient.Presets.Length;i++)
        {
            var (name,preset)=SpaceGradient.Presets[i];
            var sample=new GradientSurface(preset,paper,true);
            var b=Put(new SettingButton(()=>{
                draft=preset with {Angle=draft.Angle,Grain=draft.Grain,Strength=draft.Strength};RefreshDraft();
            }){AccessibleName=name,BackColor=paper,Cursor=Cursors.Hand},22+i*94,159,86,65);
            b.Render+=(_,e)=>{
                var box=new Rectangle(Px(3),Px(3),b.Width-Px(6),Px(32));
                sample.Fill(e.Graphics,box,box.Size,new Point(-box.Left,-box.Top),Px(9));
                if(draft.Colours.SequenceEqual(preset.Colours)||b.Hot){
                    using var path=Surface.Round(Rectangle.Inflate(box,Px(2),Px(2)),Px(11));
                    using var pen=new Pen(ink,1.3f);e.Graphics.DrawPath(pen,path);
                }
                InterfaceText.Draw(e.Graphics,name,Font,new Rectangle(0,Px(38),b.Width,Px(24)),ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            presets.Add(b);
        }
        for(int i=0;i<3;i++){
            int index=i;
            string? Hex()=>index==0?draft.First:index==1?draft.Middle:draft.Last;
            var b=Put(new SettingButton(()=>{
                using var picker=new ColorDialog{FullOpen=true,Color=ColorTranslator.FromHtml(Hex()??"#8877EE")};
                if(picker.ShowDialog(f)!=DialogResult.OK)return;
                var hex=$"#{picker.Color.ToArgb()&0xFFFFFF:X6}";
                draft=index switch {0=>draft with{First=hex},1=>draft with{Middle=hex},_=>draft with{Last=hex}};
                RefreshDraft();
            }){AccessibleName=new[]{"Start color","Middle color","End color"}[i],BackColor=paper,Cursor=Cursors.Hand},22+i*140,234,132,36);
            b.Render+=(_,e)=>{
                var g=e.Graphics;
                Surface.Fill(g,b.ClientRectangle,Px(10),selected);
                if(Hex() is string hex){
                    using var dot=new SolidBrush(ColorTranslator.FromHtml(hex));
                    g.FillEllipse(dot,Px(10),Px(8),Px(20),Px(20));
                }
                InterfaceText.Draw(g,Hex()??"+ Middle",Font,new Rectangle(Hex()==null?0:Px(32),0,b.Width-(Hex()==null?0:Px(32)),b.Height),ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            stops.Add(b);
        }
        Action("Two colors",446,236,132,()=>{draft=draft with{Middle=null};RefreshDraft();});
        Put(new Label{Text="Angle",TextAlign=ContentAlignment.MiddleLeft},22,285,68,32);
        var angle=Put(new NumericUpDown{Minimum=0,Maximum=360,DecimalPlaces=1,Increment=15,Value=(decimal)((draft.Angle%360+360)%360),BackColor=selected,ForeColor=ink},92,291,98,28);
        angle.ValueChanged+=(_,_)=>{draft=draft with{Angle=(double)angle.Value};RefreshDraft();};
        Action("Reverse",201,285,106,()=>angle.Value=(angle.Value+180)%360);
        var grain=Put(new ImportOption{Text="Grain",Checked=draft.Grain,BackColor=paper,ForeColor=ink},442,285,136,32);
        grain.CheckedChanged+=(_,_)=>{draft=draft with{Grain=grain.Checked};RefreshDraft();};
        Put(new Label{Text="Strength",TextAlign=ContentAlignment.MiddleLeft},22,337,100,32);
        var intensity=Put(new ImportSelector{ItemHeight=Px(26),BackColor=selected,ForeColor=ink,AccessibleName="Strength"},130,337,448,32);
        intensity.Items.AddRange(["Subtle","Rich","Vivid","Bold"]);
        intensity.SelectedIndex=draft.Strength;
        intensity.SelectedIndexChanged+=(_,_)=>{draft=draft with{Strength=intensity.SelectedIndex};RefreshDraft();};
        Action("Remove gradient",22,408,164,()=>f.DialogResult=DialogResult.No);
        f.CancelButton=Action("Cancel",366,408,100,f.Close);
        f.AcceptButton=Action("Apply",476,408,102,()=>f.DialogResult=DialogResult.OK,true);
#if SMOKE
        f.Shown+=(_,_)=>{
            presets[3].PerformClick();angle.Value=180;grain.Checked=true;intensity.SelectedIndex=2;
            using var image=new Bitmap(f.Width,f.Height);
            f.DrawToBitmap(image,f.ClientRectangle);
            image.Save("panel-gradient.png",System.Drawing.Imaging.ImageFormat.Png);
            f.AcceptButton.PerformClick();
        };
#endif
        return f.ShowDialog(owner) switch {DialogResult.OK=>draft,DialogResult.No=>null,_=>original};
    }
}
