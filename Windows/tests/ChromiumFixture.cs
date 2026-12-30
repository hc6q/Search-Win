using System.Text;

namespace Search;

static class ChromiumFixture
{
    public static byte[] Build(int version = 3)
    {
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write("SNSS"u8);
        writer.Write(version);
        void Record(byte command, params int[] words)
        {
            writer.Write((ushort)(words.Length * 4 + 1));
            writer.Write(command);
            foreach (int word in words) writer.Write(word);
        }
        void Visit(int id, int index, string address)
        {
            byte[] url = Encoding.UTF8.GetBytes(address);
            int padding = (4 - url.Length % 4) % 4;
            int payload = 12 + url.Length + padding + 4 + 8 + 8;
            writer.Write((ushort)(payload + 5));
            writer.Write((byte)6);
            writer.Write(payload);
            writer.Write(id);
            writer.Write(index);
            writer.Write(url.Length);
            writer.Write(url);
            writer.Write(new byte[padding]);
            writer.Write(4);
            writer.Write(Encoding.Unicode.GetBytes("Test"));
            writer.Write(0L);
        }
        Record(0, 11, 2);
        Record(2, 2, 1);
        Visit(2, 0, "https://work.example/");
        Visit(2, 1, "https://old.example/");
        Record(7, 2, 0);
        Record(0, 11, 1);
        Record(2, 1, 0);
        Record(12, 1, 1);
        Visit(1, 0, "https://docs.example/");
        Record(8, 11, 1);
        Record(0, 12, 3);
        Visit(3, 0, "chrome://settings");
        Visit(3, 1, "https://news.example/");
        Record(7, 3, 1);
        Record(24, 3, 0, 1);
        Record(0, 12, 4);
        Visit(4, 0, "https://closed.example/");
        Record(16, 4, 0, 0, 0);
        Record(255);
        return file.ToArray();
    }
}
