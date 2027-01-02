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
            throw new Exception($"Contrast pixels {list.AccessibleName} {background}/{letters}");
        return (background,letters);
    }

    public async Task ContrastSmoke()
    {
        if(!SystemInformation.HighContrast || Program.MotionEnabled)
            throw new Exception("Windows high contrast or motion state incorrect");
        library.Downloads.Add(new("sample.txt",Path.Combine(Program.Root,"sample.txt")));
        library.Bookmarks.Add(new("Bookmark","https://example.test/"));
        library.History.Add(new("History","https://example.test/"));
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
            list.SelectedIndex=0;
            if(!list.Focus()) throw new Exception("Missing list focus");
            list.Refresh();
            var (background,letters)=SelectedPixels(list);
            File.AppendAllText("contrast.log",$"EDGE Windows high contrast {address} selected pixels {background}/{letters} OK"+Environment.NewLine);
        }
    }
}
#endif
