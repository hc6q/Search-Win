using static Search.SpacePalette;
namespace Search;

partial class Browser
{
    void ApplySpaceTint(SpaceLook? look)
    {
        bool dark=paper.GetBrightness()<.5;
        Color basis=data.Cards ? Surface.Gray(dark ? 19 : 244) : paper;
        int rgb=SystemInformation.HighContrast ? 0 : look?.Rgb ?? 0;
        Color tone=Tint(rgb,basis);
        double amount=dark ? .11 : .07;
        int Mix(int a,int b)=>(int)Math.Round(a+(b-a)*amount);
        BackColor=rgb==0 ? basis : Color.FromArgb(Mix(basis.R,tone.R),Mix(basis.G,tone.G),Mix(basis.B,tone.B));
        foreach(Control bar in new Control[]{chrome,grip,head,foot,tabs,compactButton,rightLights,toolbar})
            bar.BackColor=BackColor;
        foreach(Control key in toolbar.Controls)key.BackColor=key == upperSurface ? selected : BackColor;
        tabPosition.BackColor=BackColor;
        favorites.BackColor=rgb==0 ? paper : BackColor;
        if(data.Cards)railLine.BackColor=BackColor;
        var previous=wash;
        wash=!SystemInformation.HighContrast && look?.Gradient is { Valid:true } gradient ? new GradientSurface(gradient,basis) : null;
        tabs.GradientBackground=wash!=null;
        if(previous!=null || wash!=null)Invalidate(true);
        PageEdges();
    }
    static Color Tint(int rgb,Color fallback) => rgb==0 ? fallback : Color.FromArgb(255,Color.FromArgb(rgb));
    void EditSpace()
    {
        string profile=session.Profile, original=session.Space;
        var owner=library;
        var names=SpaceNames().ToList();
        int position=names.IndexOf(original);
        if(position<0)return;
        var style=owner.SpaceLooks.GetValueOrDefault(original);
        int icon=Math.Max(0,Array.FindIndex(SpaceIcons,x=>x.symbol==style?.Symbol));
        int color=Math.Max(0,Array.FindIndex(SpaceColors,x=>x.rgb==style?.Rgb));
        var gradient=style?.Gradient;
        using var f=Dialog("Edit Space",390);
        var name=new TextBox{Text=original,BackColor=paper,ForeColor=ink,MaxLength=80};
        Field(f,name,52,36);
        var preview=new BufferedPanel{BackColor=paper};
        preview.SetBounds(Px(22),Px(101),Px(556),Px(53));
        preview.Paint+=(_,e)=>{
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(gradient is { Valid:true })new GradientSurface(gradient,paper).Fill(e.Graphics,preview.ClientRectangle,preview.Size,Point.Empty,Px(13));
            else Surface.Fill(e.Graphics,preview.ClientRectangle,Px(13),selected);
            Symbols.Draw(e.Graphics,SpaceIcons[icon].symbol,new Rectangle(Px(16),Px(15),Px(23),Px(23)),Tint(SpaceColors[color].rgb,ink));
            InterfaceText.Draw(e.Graphics,name.Text.Trim(),Font,new Rectangle(Px(52),0,Px(405),preview.Height),ink,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            InterfaceText.Draw(e.Graphics,position<9?"Alt+"+(position+1):"#"+(position+1),Font,new Rectangle(Px(466),0,Px(72),preview.Height),ink,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        };
        f.Controls.Add(preview);
        name.TextChanged+=(_,_)=>preview.Invalidate();
        void Caption(string text,int y){
            var label=new Label{Text=text,AutoSize=true,Location=new Point(Px(22),Px(y)),ForeColor=Surface.Gray(paper.GetBrightness()<.5?180:105)};
            f.Controls.Add(label);
        }
        Caption("Icon",168);Caption("Color",245);
        var tiles=new List<SettingButton>();
        void RefreshPreview(){preview.Invalidate();foreach(var tile in tiles)tile.Invalidate();}
        void Tile(int index,bool isIcon,string label){
            var tile=new SettingButton(()=>{if(isIcon)icon=index;else color=index;RefreshPreview();}){
                AccessibleName=label,BackColor=paper,Cursor=Cursors.Hand};
            tile.SetBounds(Px(22+index*47),Px(isIcon?191:268),Px(39),Px(39));
            tile.Render+=(_,e)=>{
                var g=e.Graphics;
                var r=Rectangle.Inflate(tile.ClientRectangle,-1,-1);
                bool active=index==(isIcon?icon:color);
                if(active||tile.Hot)Surface.Fill(g,r,Px(10),selected);
                if(active){
                    using var line=new Pen(ink,1.3f*DeviceDpi/96);
                    using var path=Surface.Round(r,Px(10));g.DrawPath(line,path);
                }
                if(isIcon)Symbols.Draw(g,SpaceIcons[index].symbol,new Rectangle(Px(10),Px(10),Px(19),Px(19)),ink);
                else{
                    using var dot=new SolidBrush(Tint(SpaceColors[index].rgb,Surface.Gray(140)));
                    g.FillEllipse(dot,Px(9),Px(9),Px(21),Px(21));
                }
            };
            f.Controls.Add(tile);tiles.Add(tile);tip.SetToolTip(tile,label);
            tile.Disposed+=(_,_)=>tip.SetToolTip(tile,null);
        }
        for(int i=0;i<SpaceIcons.Length;i++)Tile(i,true,SpaceIcons[i].label);
        for(int i=0;i<SpaceColors.Length;i++)Tile(i,false,SpaceColors[i].name);
        Button ActionButton(string title,int x,int y,int width,Action click,bool primary=false){
            var button=Btn(title,click);Pill(button,primary);
            button.SetBounds(Px(x),Px(y),Px(width),Px(32));f.Controls.Add(button);return button;
        }
        var earlier=ActionButton("Move earlier",22,324,124,()=>{});
        var later=ActionButton("Move later",154,324,124,()=>{});
        earlier.Click+=(_,_)=>Move(-1);
        later.Click+=(_,_)=>Move(1);
        void Move(int step){
            position=Math.Clamp(position+step,0,names.Count-1);
            earlier.Enabled=position>0;later.Enabled=position<names.Count-1;preview.Invalidate();
        }
        Move(0);
        var editGradient=ActionButton("Gradient…",434,324,144,()=>{
            gradient=EditGradient(f,gradient);
            RefreshPreview();
        });
        ActionButton("Reset style",22,393,124,()=>{icon=color=0;gradient=null;RefreshPreview();});
        f.CancelButton=ActionButton("Cancel",364,393,102,f.Close);
        f.AcceptButton=ActionButton("Save",476,393,102,()=>{
            string value=name.Text.Trim();
            if(value.Length==0 || value!=original && (owner.SpaceLooks.ContainsKey(value) ||
                Program.Open.Any(b=>b.session.Tabs.Concat(b.closed).Any(p=>p.Profile==profile && p.Space==value)))){
                MessageBox.Show(f,"Choose a non-empty name that is not already in this profile.","Edit Space");return;
            }
            f.DialogResult=DialogResult.OK;
        },true);
        f.ActiveControl=name;
#if SMOKE
        f.Shown+=(_,_)=>{
            name.Text="Studio";tiles[7].PerformClick();tiles[SpaceIcons.Length+6].PerformClick();later.PerformClick();
            editGradient.PerformClick();
            using var image=new Bitmap(f.Width,f.Height);
            f.DrawToBitmap(image,f.ClientRectangle);
            image.Save("panel-space.png",System.Drawing.Imaging.ImageFormat.Png);
            f.AcceptButton!.PerformClick();
        };
#endif
        if(f.ShowDialog(this)!=DialogResult.OK)return;
        string next=name.Text.Trim();
        int old=names.IndexOf(original);
        names.RemoveAt(old);names.Insert(position,next);
        if(position!=old)owner.SpaceOrder=names.Concat(owner.SpaceOrder.Where(x=>x!=original)).Distinct().ToList();
        else owner.SpaceOrder=owner.SpaceOrder.Select(x=>x==original?next:x).Distinct().ToList();
        if(owner.FoldedSpaces.Remove(original)) owner.FoldedSpaces.Add(next);
        owner.SpaceLooks.Remove(original);
        if(icon!=0||color!=0||gradient!=null)owner.SpaceLooks[next]=new(SpaceIcons[icon].symbol,SpaceColors[color].rgb,gradient);
        foreach(var host in owner.Routes.Where(x=>x.Value==original).Select(x=>x.Key).ToList())owner.Routes[host]=next;
        foreach(var b in Program.Open.ToArray()){
            foreach(var page in b.session.Tabs.Concat(b.closed).Where(p=>p.Profile==profile && p.Space==original))page.Space=next;
            foreach (var key in b.session.CollapsedPins.Where(k=>k.Profile==profile && k.Space==original).ToArray())
            {
                b.session.CollapsedPins.Remove(key);
                b.session.CollapsedPins.Add(key with {Space=next});
            }
            if(b.session.Profile!=profile)continue;
            if(b.session.Space==original)b.session.Space=next;
            b.RefreshTabs();
        }
        Program.Dirty=true;
    }
}
