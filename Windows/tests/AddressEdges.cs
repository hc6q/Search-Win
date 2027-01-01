using Search;

static class AddressEdges
{
    public static void Run(Action<bool,string> check)
    {
        var engine=Address.Engines[0];
        var cases=new (string Name,string Input)[]{
            ("empty",""),("spaces","   "),("https","https://"),("localhost","localhost"),
            ("long2k","https://example.test/"+new string('a',2049)),
            ("long64k","https://example.test/"+new string('a',65537)),
            ("params","https://example.test/?"+string.Concat(Enumerable.Repeat("a=b&",1000))+"#a#b"),
            ("controls","https://example.test/a\u0001b"),("newline","https://example.test/a\nb"),
            ("tab","https://example.test/a\tb"),("space","https://example.test/a b"),
            ("percent","https://example.test/%"),("percentZZ","https://example.test/%ZZ"),
            ("unicode","https://bücher.test/é"),("punycode","https://xn--bcher-kva.test/"),
            ("mixed-script","https://\u0430pple.test/"),("ipv6","http://[::1]:8080"),
            ("at-path","example.test:8080/user@site"),("bare6","[::1]:8080"),("port","https://example.test:65536"),("bare-port","example.test:65536"),
            ("credentials","https://name:dummy@example.test/"),("bare-credentials","name:dummy@example.test"),
            ("bare-port-secret","user:dummy@localhost:8080/path"),("bare-empty-user",":dummy@host"),
            ("bare-space","name:example value@example.test"),("query","contact us: info@example.test"),
            ("file","file:///C:/test"),("data","data:text/plain,hello"),("blob","blob:https://example.test/a"),
            ("about","about:blank"),("script","JaVaScRiPt:void(0)"),("mailto","mailto:test@example.test"),
            ("tel","tel:123"),("custom","example-app:open"),("slash",@"https://example.test\a"),
            ("traversal","https://example.test/a/../b"),("dot","https://example.test./"),
            ("case","HTTPS://EXAMPLE.TEST/Ab"),("emoji","https://example.test/😀"),("rtl","مرحبا بالعالم")
        };
        foreach(var (name,input) in cases)
        {
            string result=Address.Resolve(input,engine);
            string kind=result==""?"blocked":result==engine.Replace("%s",Uri.EscapeDataString(input.Trim()))?"query":"web";
            Console.WriteLine($"address-edge {name} {kind} "+(kind=="web" && result.Length<100?result:result.Length));
            check(result=="" || Address.Web(result),"invalid result "+name);
            if(name is "empty" or "spaces" or "https" or "long64k" or "port" or "credentials" or "bare-credentials" or "bare-port-secret" or "bare-empty-user" or "bare-space" or "file" or "data" or "blob" or "about" or "script" or "slash")
                check(result=="","expected rejection "+name);
            if(name is "localhost" or "long2k" or "params" or "ipv6" or "at-path" or "bare6" or "unicode" or "punycode" or "emoji")
                check(kind=="web","expected web "+name);
            if(name=="traversal") check(result=="https://example.test/b","path normalization");
            if(name=="query") check(kind=="query","normal search");
            if(name=="case") check(result=="https://example.test/Ab","case preservation");
        }
    }
}
