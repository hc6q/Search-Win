namespace Search;

// WebView2 routes clicks to a different process, outside the WinForms menu
// message filter. Keep the first click in our thread while the menu is up.
// A zero-alpha window would pass clicks straight through to the site.
sealed class PageMenuShield : Form
{
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }

    public PageMenuShield(Control view, ContextMenuStrip popup)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = view.RectangleToScreen(view.ClientRectangle);
        Opacity = .008;
        MouseDown += (_, _) => popup.Close(ToolStripDropDownCloseReason.AppClicked);
        Show(view.FindForm()!);
    }
}
