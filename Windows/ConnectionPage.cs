using System.Drawing.Drawing2D;
using Error = Microsoft.Web.WebView2.Core.CoreWebView2WebErrorStatus;

namespace Search;

// A native sibling of the failed renderer. No injected document or history entry.
sealed class ConnectionPage : BufferedPanel
{
    public readonly SettingButton Retry;
    readonly string host, title, detail, reason;
    int U(int n) => (int)Math.Round(n * DeviceDpi / 96d);
    public ConnectionPage(string url, Error error, Action retry)
    {
        host = Address.Host(url);
        bool pt = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";
        string L(string br, string en) => pt ? br : en;
        (title,detail,reason) = error switch
        {
            Error.OperationCanceled => (L("A abertura da aba foi interrompida","Tab opening interrupted"),
                L("Tente novamente para abrir esta página.","Try again to open this page."),"E_ABORT"),
            Error.RedirectFailed => (L("Falha no redirecionamento","Redirect failed"),
                L("O site não concluiu o redirecionamento. Confira o endereço.","The site could not finish redirecting. Check the address."),"ERR_REDIRECT_FAILED"),
            Error.CannotConnect => (L("Não foi possível conectar","Couldn’t connect"),
                L("Confira se o endereço está correto e se o servidor está disponível.","Check the address and make sure the server is available."),"ERR_CONNECTION_FAILED"),
            Error.HostNameNotResolved => (L("Servidor não encontrado","Server not found"),
                L("Confira o endereço do site e a conexão com a internet.","Check the website address and your internet connection."),"ERR_NAME_NOT_RESOLVED"),
            Error.Timeout => (L("O servidor demorou para responder","The server took too long to respond"),
                L("Verifique a conexão e tente novamente em alguns instantes.","Check your connection and try again in a moment."),"ERR_TIMED_OUT"),
            Error.Disconnected => (L("Sem conexão com a internet","You’re offline"),
                L("Reconecte-se à rede para abrir esta página.","Reconnect to your network to open this page."),"ERR_INTERNET_DISCONNECTED"),
            Error.CertificateCommonNameIsIncorrect or Error.CertificateExpired or Error.CertificateRevoked or
            Error.CertificateIsInvalid or Error.ClientCertificateContainsErrors =>
                (L("Conexão segura bloqueada","Secure connection blocked"),
                 L("Não foi possível validar o certificado. Confira o endereço e a data do dispositivo.","The certificate could not be validated. Check the address and your device’s date."),error.ToString()),
            _ => (L("Não foi possível abrir a página","Couldn’t open the page"),
                L("Verifique a conexão com o servidor e tente novamente.","Check the connection to the server and try again."),error.ToString())
        };
        AccessibleName = title;
        AccessibleDescription = host + ". " + detail + " " + reason;
        Retry = new SettingButton(retry) { AnimateHover=true, Cursor=Cursors.Hand,
            AccessibleName=L("Tentar novamente","Try again") };
        Retry.Render += (_,e) =>
        {
            var g=e.Graphics;
            g.Clear(BackColor);
            Surface.Fill(g,Retry.ClientRectangle,U(10),ForeColor);
            if (Retry.HoverAmount>0) Surface.Fill(g,Retry.ClientRectangle,U(10),Color.FromArgb((int)(40*Retry.HoverAmount),BackColor));
            using var font=Typography.Medium(10);
            TextRenderer.DrawText(g,Retry.AccessibleName,font,Retry.ClientRectangle,BackColor,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        };
        Controls.Add(Retry);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Retry == null) return;
        int w=Math.Min(U(162),Math.Max(1,Width-U(12)));
        Retry.SetBounds((Width-w)/2,Math.Max(0,Math.Min(Height-U(45),Height/2+U(64))),w,U(36));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        bool small=Height<U(310);
        int center=Height/2;
        Color muted=Surface.Gray(BackColor.GetBrightness()<.5 ? 173 : 97);
        if (!small)
        {
            int x=Width/2, y=center-U(97);
            using var pen=new Pen(muted,Math.Max(1.5f,U(2))) {StartCap=LineCap.Round, EndCap=LineCap.Round};
            g.DrawEllipse(pen,x-U(20),y-U(20),U(40),U(40));
            g.DrawEllipse(pen,x-U(9),y-U(20),U(18),U(40));
            g.DrawLine(pen,x-U(19),y,x+U(19),y);
            Surface.Fill(g,new Rectangle(x+U(3),y+U(3),U(26),U(26)),U(13),BackColor);
            Surface.Fill(g,new Rectangle(x+U(6),y+U(6),U(20),U(20)),U(10),ForeColor);
            pen.Color=BackColor;
            g.DrawLine(pen,x+U(16),y+U(11),x+U(16),y+U(16));
            g.DrawLine(pen,x+U(16),y+U(20),x+U(16),y+U(21));
        }
        void Line(string value,Font font,int top,int h,Color color,bool wrap=false)
        {
            var box=new Rectangle(U(9),center+U(top),Math.Max(1,Width-U(18)),U(h));
            TextRenderer.DrawText(g,value,font,box,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|
                TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|(wrap?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine));
        }
        using var heading=Typography.Heading(Width<U(470)?12:16);
        using var body=Typography.UI(10.5f);
        using var name=Typography.Medium(10);
        using var code=Typography.UI(8.5f);
        Line(title,heading,-65,34,ForeColor);
        Line(host,name,-30,22,ForeColor);
        if(Height>=U(222)) Line(detail,body,-5,43,muted,true);
        if(!small && reason!=nameof(Error.Unknown)) Line(reason,code,112,22,muted);
    }
}

partial class Browser
{
    void ScheduleRetry(Live tab,string url)
    {
        if (tab.Failure is not {} panel || tab.Attempts>=3) return;
        var timer=new System.Windows.Forms.Timer { Interval=tab.Attempts switch {0=>1000,1=>3000,_=>8000} };
        panel.Disposed+=(_,_)=>timer.Dispose();
        timer.Tick+=(_,_)=>{
            if (tab.Failure!=panel || tab.Loading || tab.Core is not {} core) { timer.Dispose(); return; }
            if (!panel.Visible || WindowState==FormWindowState.Minimized) { timer.Interval=1000; return; }
            timer.Stop();
            tab.Attempts++;
            tab.PendingGet=url;
            try { core.Navigate(url); }
            catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            { tab.PendingGet=null; }
        };
        timer.Start();
    }
    void ShowConnectionError(Page page, Live tab, string url, Error error)
    {
        tab.Failure?.Dispose();
        var panel = new ConnectionPage(url,error,() =>
        {
            if (tab.Loading || tab.Core == null) return;
            if (current != page) SelectPage(page);
            LoadDocument(tab.Core,tab,url);
        }) { Bounds=tab.View.Bounds, BackColor=paper, ForeColor=ink, Visible=false };
        tab.Failure=panel;
        stage.Controls.Add(panel);
        page.Url=url;
        page.Title=page.Host;
        if (page==current && !input.Focused) RestoreAddress(url);
        Arrange();
    }
}
