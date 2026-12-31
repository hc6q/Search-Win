using System.Buffers.Binary;
using System.Text;
using K4os.Compression.LZ4;

namespace Search;

static class FirefoxFixture
{
    public static byte[] Session()
    {
        var source = Encoding.UTF8.GetBytes("""
            {"windows":[{"selected":2,"tabs":[
                {"pinned":true,"entries":[{"url":"https://news.example/","title":"Notícias"}]},
                {"index":1,"entries":[{"url":"https://work.example/"},{"url":"https://old.example/"}]},
                {"entries":[{"url":"about:config"}]}]},
                {"tabs":[{"entries":[{"url":"https://docs.example/"}]}]},
                {"isPrivate":true,"tabs":[{"entries":[{"url":"https://private.example/"}]}]}]}
            """);
        byte[] output = new byte[12 + LZ4Codec.MaximumOutputSize(source.Length)];
        "mozLz40\0"u8.CopyTo(output);
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(8), source.Length);
        int count = LZ4Codec.Encode(source, output.AsSpan(12));
        return output[..(12 + count)];
    }
}
