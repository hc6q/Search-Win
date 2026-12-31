using System.Drawing.Text;
using System.Runtime.InteropServices;
namespace Search;

static class Typography
{
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    static extern int AddFontResourceEx(string file, uint flags, IntPtr reserved);
    static readonly PrivateFontCollection fonts = new();
    static readonly PrivateFontCollection heavy = new();
    static readonly PrivateFontCollection mediumFonts = new();
    static FontFamily? regular, medium, semibold;
    public static void Load()
    {
        // TextRenderer and native edits use GDI; System.Drawing.Font also needs
        // the GDI+ family. FR_PRIVATE limits registration to this process.
        foreach (string weight in new[] { "Regular", "Bold", "SemiBold", "Medium" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Fonts", "Inter_18pt-" + weight + ".ttf");
            if (!File.Exists(path) || AddFontResourceEx(path, 0x10, IntPtr.Zero) == 0) continue;
            (weight == "SemiBold" ? heavy : weight == "Medium" ? mediumFonts : fonts).AddFontFile(path);
        }
        regular = fonts.Families.FirstOrDefault(); medium = mediumFonts.Families.FirstOrDefault(); semibold = heavy.Families.FirstOrDefault();
    }
    public static Font Medium(float size, GraphicsUnit unit = GraphicsUnit.Point) =>
        medium == null ? UI(size, false, unit) : new Font(medium, size, FontStyle.Regular, unit);

    public static Font Heading(float points) =>
        regular?.IsStyleAvailable(FontStyle.Bold) == true ? new Font(regular, points, FontStyle.Bold) : UI(points, true);
    public static Font UI(float size, bool strong = false, GraphicsUnit unit = GraphicsUnit.Point)
    {
        var family = strong ? semibold : regular;
        if (family == null) return new Font("Segoe UI", size, strong ? FontStyle.Bold : FontStyle.Regular, unit);
        return new Font(family, size, family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold, unit);
    }
}
