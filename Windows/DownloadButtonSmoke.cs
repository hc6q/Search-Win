#if SMOKE
using System.Windows.Automation;

namespace Search;
partial class Browser
{
    // Query from a worker so the WinForms UI thread can serve UIA requests.
    static Task CheckFocusedDownloadButton(string expected) => Task.Run(async ()=>
    {
        for(int attempt=0;attempt<15;attempt++)
        {
            await Task.Delay(80);
            try
            {
                var node=AutomationElement.FocusedElement;
                if(node==null || node.Current.ProcessId!=Environment.ProcessId ||
                   node.Current.ControlType!=ControlType.Button || node.Current.Name!=expected ||
                   !node.Current.IsKeyboardFocusable || !node.Current.HasKeyboardFocus ||
                   !node.Current.IsEnabled || node.Current.IsOffscreen ||
                   !node.TryGetCurrentPattern(InvokePattern.Pattern,out _)) continue;
                File.AppendAllText("compatibility.log",$"EDGE UIA focused enabled button {expected} with Invoke OK"+Environment.NewLine);
                return;
            }
            catch(ElementNotAvailableException) { } // The panel was refreshed.
        }
        throw new Exception("Missing focused UIA button "+expected);
    }).WaitAsync(TimeSpan.FromSeconds(5));

    // The WebView2 flyout can be a separate top-level window. Limit UIA to
    // this test host and its disposable WebView2 browser process.
    static Task InvokeTransferButton(uint browser,string action,CancellationToken token) => Task.Run(async ()=>
    {
        var processes=new OrCondition(
            new PropertyCondition(AutomationElement.ProcessIdProperty,Environment.ProcessId),
            new PropertyCondition(AutomationElement.ProcessIdProperty,(int)browser));
        var buttons=Condition.TrueCondition;
        for(int attempt=0;attempt<12;attempt++)
        {
            await Task.Delay(200,token);
            try
            {
                var hover=AutomationElement.FromPoint(new System.Windows.Point(Cursor.Position.X,Cursor.Position.Y));
                var walker=TreeWalker.RawViewWalker;
                var roots=new List<AutomationElement>();
                for(int i=0;i<7 && hover!=null;i++)
                {
                    if(hover.Current.ProcessId==(int)browser || hover.Current.ProcessId==Environment.ProcessId) roots.Add(hover);
                    hover=walker.GetParent(hover);
                }
                roots.AddRange(AutomationElement.RootElement.FindAll(TreeScope.Children,processes).Cast<AutomationElement>());
                foreach(var window in roots)
                {
                    foreach(AutomationElement button in window.FindAll(TreeScope.Descendants,buttons))
                    {
                        var name=button.Current.Name;
                        if(name.Length==0 || name.Length>80) continue;
                        if(!(name.Equals(action,StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith(action+" ",StringComparison.OrdinalIgnoreCase)) ||
                           !button.Current.IsEnabled || button.Current.IsOffscreen) continue;
                        if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out var pattern)) continue;
                        ((InvokePattern)pattern).Invoke();
                        File.AppendAllText("compatibility.log",$"EDGE native download UIA {action} invoked"+Environment.NewLine);
                        return;
                    }
                }
            }
            catch(ElementNotAvailableException) { } // Flyout rebuilt during enumeration.
        }
        throw new Exception("Download button missing: "+action);
    },token);
}
#endif
