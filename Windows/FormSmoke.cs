#if SMOKE
using Microsoft.Web.WebView2.Core;
using System.Text.Json;
namespace Search;

partial class Browser
{
    async Task CheckFormSupport(CoreWebView2 core)
    {
        if (new Uri(core.Source).GetLeftPart(UriPartial.Authority)!="https://fixture.test")
            throw new Exception("Expected disposable test origin");
        var forms = data.Forms;
        var path = Path.Combine(Program.Root,"sample-input.txt");
        var pdf = Path.Combine(Program.Root,"sample-output.pdf");
        File.WriteAllText(path,"Search fixture");
        try
        {
            await core.ExecuteScriptAsync("""
                (()=>{
                    const form=document.createElement('form');
                    form.id='dynamic-form';
                    form.innerHTML='<input autocomplete="given-name"><input type="file" accept=".txt">';
                    document.body.appendChild(form);
                })()
                """);
            foreach (bool enabled in new[]{false,true})
            {
                data.Forms=enabled;
                Configure(current,core);
                if (core.Profile.IsGeneralAutofillEnabled!=enabled) throw new Exception("Autofill preference mismatch");
            }
            await CheckNativeDialogs(core,path);
            var doc=await core.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}");
            var root=JsonSerializer.Deserialize<JsonElement>(doc).GetProperty("root").GetProperty("nodeId").GetInt32();
            var query=await core.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(
                new {nodeId=root,selector="#dynamic-form input[type=file]"}));
            int nodeId=JsonSerializer.Deserialize<JsonElement>(query).GetProperty("nodeId").GetInt32();
            await core.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new {nodeId,files=new[]{path}}));
            if (await core.ExecuteScriptAsync("document.querySelector('#dynamic-form input[type=file]').files[0]?.name")!="\"sample-input.txt\"")
                throw new Exception("Dynamic file input failed");
            if (!await PrintPdf(core,pdf).WaitAsync(TimeSpan.FromSeconds(12)) ||
                !File.ReadAllBytes(pdf).AsSpan().StartsWith("%PDF-"u8))
                throw new Exception("Print to PDF failed");
            File.AppendAllText("compatibility.log","Dynamic file input, autofill preference and PDF output OK"+Environment.NewLine);
        }
        finally
        {
            data.Forms=forms;
            Configure(current,core);
            await core.ExecuteScriptAsync("document.getElementById('dynamic-form')?.remove()");
            File.Delete(path);
            File.Delete(pdf);
        }
    }
}
#endif
