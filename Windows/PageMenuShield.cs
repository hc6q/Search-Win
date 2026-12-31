using System.Runtime.InteropServices;

namespace Search;

// WebView2 routes clicks to a different process, outside the WinForms menu
// message filter. Keep the first click in our thread while the menu is up.
// A zero-alpha layered window would pass clicks straight through to the site.
sealed class PageMenuShield : NativeWindow, IDisposable
{
    [DllImport("user32.dll")]
    static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);

    readonly ContextMenuStrip menu;
    public PageMenuShield(Control view, ContextMenuStrip popup)
    {
        menu = popup;
        CreateHandle(new CreateParams {
            Parent = view.Handle, Style = 0x40000000 | 0x10000000, // child, visible
            ExStyle = 0x80000 | 0x8000000, // layered, no activation
            Width = view.ClientSize.Width, Height = view.ClientSize.Height
        });
        if (!SetLayeredWindowAttributes(Handle, 0, 1, 2)) Dispose();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg is 0x201 or 0x204 or 0x207 or 0x20B)
        {
            menu.Close(ToolStripDropDownCloseReason.AppClicked);
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}
