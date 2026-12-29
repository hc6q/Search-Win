namespace Search;

// Webmail.swift. Only construct a compose URL. The user's mail client sends the draft.
public static class Webmail
{
    public static readonly string[] Clients = ["Your mail app", "Gmail", "Outlook.com", "Fastmail", "Proton Mail"];
    public static string? Compose(string input, string client)
    {
        if (!input.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) || input.Length > 8000 || !Clients.Contains(client)) return null;
        var parts = input[7..].Split('#', 2)[0].Split('?', 2);
        var to = new List<string>(); var cc = new List<string>(); var bcc = new List<string>();
        string? subject = null, body = null;
        static string Decode(string text) => Uri.UnescapeDataString(text).Replace("\0", "");
        static void Addresses(List<string> list, string raw)
        {
            foreach (var value in Decode(raw).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (list.Count < 50 && value.Contains('@') && !value.Any(char.IsControl)) list.Add(value);
        }
        Addresses(to, parts[0]);
        if (parts.Length == 2) foreach (var pair in parts[1].Split('&'))
            {
                var field = pair.Split('=', 2);
                if (field.Length != 2) continue;
                switch (Decode(field[0]).ToLowerInvariant())
                {
                    case "to": Addresses(to, field[1]); break;
                    case "cc": Addresses(cc, field[1]); break;
                    case "bcc": Addresses(bcc, field[1]); break;
                    case "subject": subject ??= Decode(field[1]).ReplaceLineEndings(" "); break;
                    case "body": body ??= Decode(field[1]).ReplaceLineEndings("\n"); break;
                }
            }
        if (subject?.Length > 500) subject = subject[..500];
        var fields = new List<string>();
        void Add(string key, string? value) { if (!string.IsNullOrEmpty(value)) fields.Add(key + "=" + Uri.EscapeDataString(value)); }
        bool mailto = client is "Your mail app" or "Proton Mail";
        if (!mailto) Add("to", string.Join(',', to));
        Add("cc", string.Join(',', cc)); Add("bcc", string.Join(',', bcc));
        Add(client == "Gmail" ? "su" : "subject", subject);
        Add("body", mailto ? body?.ReplaceLineEndings("\r\n") : body);
        string query = fields.Count == 0 ? "" : (client == "Gmail" ? "&" : "?") + string.Join('&', fields);
        string draft = "mailto:" + string.Join(',', to.Select(v => Uri.EscapeDataString(v).Replace("%40", "@"))) + query;
        return client switch
        {
            "Gmail" => "https://mail.google.com/mail/?view=cm&fs=1" + query,
            "Outlook.com" => "https://outlook.live.com/mail/0/deeplink/compose" + query,
            "Fastmail" => "https://app.fastmail.com/mail/compose" + query,
            "Proton Mail" => "https://mail.proton.me/inbox#mailto=" + Uri.EscapeDataString(draft),
            _ => draft
        };
    }
}
