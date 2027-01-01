#if SMOKE
using System.Runtime.InteropServices;
namespace Search;

partial class Browser
{
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr handle,uint relation);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr dialog,int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetWindowText(IntPtr handle,string text);

    async Task CheckOpenFileDialog()
    {
        if (!Command(Keys.Control|Keys.O,out var open)) throw new Exception("Missing Ctrl+O");
        var file=Path.Combine(Program.Root,"Seleção de arquivo.html");
        File.WriteAllText(file,"<title>Native file test</title>");
        var previousAddress=web!.Source;
        try
        {
            foreach (bool cancel in new[]{true,false})
            {
                using var timer=new System.Windows.Forms.Timer { Interval=200 };
                bool sent=false;
                int attempts=0;
                timer.Tick+=(_,_)=>{
                    // Only operate on the native modal dialog owned by this test window.
                    var dialog=GetWindow(Handle,6); // GW_ENABLEDPOPUP
                    if (dialog==IntPtr.Zero || dialog==Handle || GetWindow(dialog,4)!=Handle) return;
                    if (++attempts>25) { PostMessage(dialog,0x10,0,0); return; }
                    var button=GetDlgItem(dialog,cancel?2:1);
                    if (sent || button==IntPtr.Zero) return;
                    if (!cancel)
                    {
                        var field=GetDlgItem(dialog,1148);
                        var edit=field==IntPtr.Zero ? IntPtr.Zero : GetDlgItem(field,1001);
                        if (edit!=IntPtr.Zero) field=edit;
                        if (field==IntPtr.Zero || !SetWindowText(field,file)) return;
                    }
                    sent=PostMessage(button,0xf5,0,0); // BM_CLICK
                };
                timer.Start();
                open();
                timer.Stop();
                if (!sent || attempts>25) throw new Exception("Native file dialog unavailable");
                if (cancel && web.Source!=previousAddress) throw new Exception("Cancel changed page");
            }
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (web.DocumentTitle!="Native file test" || active!.Loading) await Task.Delay(50,limit.Token);
            if (new Uri(web.Source).LocalPath!=file) throw new Exception("Unexpected file selection");
            File.AppendAllText("compatibility.log","Ctrl+O native picker cancel and Unicode file navigation OK"+Environment.NewLine);
        }
        finally { File.Delete(file); }
    }
}
#endif
