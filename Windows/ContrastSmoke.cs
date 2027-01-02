#if SMOKE
namespace Search;
partial class Browser
{
    static (int background,int letters) SelectedPixels(ListBox list)
    {
        var row=list.GetItemRectangle(0);
        using var image=new Bitmap(row.Width,row.Height);
        using(var g=Graphics.FromImage(image))
            g.CopyFromScreen(list.PointToScreen(row.Location),Point.Empty,row.Size);
        int background=0,letters=0;
        for(int y=5;y<row.Height-5;y++)
            for(int x=12;x<row.Width-12;x++)
            {
                int pixel=image.GetPixel(x,y).ToArgb();
                if(pixel==SystemColors.Highlight.ToArgb()) background++;
                if(pixel==SystemColors.HighlightText.ToArgb()) letters++;
            }
        if(background<row.Width*row.Height/3 || letters<5)
            throw new InvalidDataException($"Contrast pixels {list.AccessibleName} {background}/{letters}");
        return (background,letters);
    }

    static async Task<(int,int)> WaitForContrastPixels(ListBox list)
    {
        // CopyFromScreen can see the OS transition overlay after the settings
        // API returns. Require two consecutive samples of the selected row.
        int matches=0;
        for(int i=0;i<40;i++)
        {
            await Task.Delay(125);
            list.Refresh();
            try
            {
                var pixels=SelectedPixels(list);
                if(++matches==2) return pixels;
            }
            catch(InvalidDataException) when(i<39) { matches=0; }
        }
        throw new Exception("Selection did not stabilize "+list.AccessibleName);
    }

    public async Task ContrastSmoke()
    {
        if(!SystemInformation.HighContrast || Program.MotionEnabled)
            throw new Exception("Windows high contrast or motion state incorrect");
        library.Downloads.Add(new("sample.txt",Path.Combine(Program.Root,"sample.txt")));
        library.Bookmarks.Add(new("Bookmark","https://example.test/"));
        library.History.Add(new("History","https://example.test/"));
        string signal=Environment.GetEnvironmentVariable("SEARCH_CONTRAST_SIGNAL") ?? throw new Exception("No CI signal");
        int step=0;
        foreach(var address in new[]{"search://downloads","search://bookmarks","search://history"})
        {
            OpenOwn(address);
            await Task.Delay(200);
            var list=(ListBox)own!.Controls.Find("LibraryItems",true).Single();
            if(!list.Visible || list.Items.Count==0 || list.BackColor!=SystemColors.Window ||
               list.ForeColor!=SystemColors.WindowText || own.BackColor!=SystemColors.Window ||
               own.ForeColor!=SystemColors.WindowText)
                throw new Exception("System colors missing "+address);
            if(address!="search://downloads" && (ownSearch?.Focused!=true ||
                ownSearch.BackColor!=SystemColors.Window || ownSearch.ForeColor!=SystemColors.WindowText))
                throw new Exception("Search field focus or colors missing "+address);
            var search=ownSearch!;
            if(search.Visible) search.Text="example.test";
            list.SelectedIndex=0;
            if(!list.Focus()) throw new Exception("Missing list focus");
            list.Refresh();
            var (background,letters)=await WaitForContrastPixels(list);
            File.AppendAllText("contrast.log",$"EDGE Windows high contrast {address} selected pixels {background}/{letters} OK"+Environment.NewLine);
            var item=list.SelectedItem;
            var query=search.Text;
            if(search.Visible)
            {
                search.Focus();
                search.Select(1,3);
            }
            foreach(bool enabled in new[]{false,true})
            {
                var request=signal+"."+step++;
                File.WriteAllText(request,"ready");
                for(int n=0;n<120 && !File.Exists(request+".done");n++) await Task.Delay(100);
                if(!File.Exists(request+".done")) throw new Exception("Contrast request timeout");
                var bg=enabled ? SystemColors.Window : paper;
                var fg=enabled ? SystemColors.WindowText : ink;
                for(int n=0;n<120 && (SystemInformation.HighContrast!=enabled || list.BackColor!=bg);n++)
                    await Task.Delay(100);
                // Windows can briefly foreground its transition surface.
                // Reactivate the form, never the expected control.
                bool inactive=Form.ActiveForm!=this;
                if(inactive) Activate();
                for(int n=0;n<40 && !ContainsFocus;n++) await Task.Delay(50);
                if(SystemInformation.HighContrast!=enabled || list.IsDisposed || list.BackColor!=bg ||
                   list.ForeColor!=fg || own.BackColor!=bg || own.ForeColor!=fg ||
                   !ReferenceEquals(item,list.SelectedItem) || search.Text!=query ||
                   (search.Visible ? !search.Focused || search.SelectionStart!=1 || search.SelectionLength!=3 ||
                        search.BackColor!=(enabled ? bg : selected) || search.ForeColor!=fg : !list.Focused))
                    throw new Exception($"Contrast transition {address} enabled={enabled} system={SystemInformation.HighContrast} bg={list.BackColor} inactive={inactive} active={ActiveControl?.GetType().Name} form={Form.ActiveForm==this} same={ReferenceEquals(item,list.SelectedItem)} focus={search.Focused}/{list.Focused} caret={search.SelectionStart}/{search.SelectionLength}");
                if(enabled) await WaitForContrastPixels(list);
                File.AppendAllText("contrast.log",$"EDGE live contrast {address} enabled={enabled} reactivated={inactive} focus, selection and filter OK"+Environment.NewLine);
            }
        }
    }
}
#endif
