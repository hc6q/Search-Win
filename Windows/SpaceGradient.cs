using System.Globalization;
using System.Text.Json;

namespace Search;

// CSS angles, as in SpaceGradient.swift. Value semantics keep the saved
// style independent of the draft in the editor.
public sealed record SpaceGradient(string First, string Last, string? Middle=null, double Angle=135, bool Grain=false, int Strength=0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string[] Colours => Middle==null ? [First,Last] : [First,Middle,Last];
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid => Colours.All(IsHex) && double.IsFinite(Angle) && Strength is >=0 and <=3;
    static bool IsHex(string? s) => s is { Length:7 } && s[0]=='#' && s.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF")<0;
    public static SpaceGradient? Read(JsonElement space)
    {
        if (!space.TryGetProperty("gradient",out var g) || g.ValueKind!=JsonValueKind.Object ||
            !g.TryGetProperty("colours",out var array) || array.ValueKind!=JsonValueKind.Array) return null;
        var colors=array.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()!).Where(IsHex).Take(3).ToArray();
        if(colors.Length<2)return null;
        var angle=g.TryGetProperty("angle",out var a)&&a.ValueKind==JsonValueKind.Number&&a.TryGetDouble(out var d)&&double.IsFinite(d)?d:135;
        var grain=g.TryGetProperty("grain",out var noise)&&noise.ValueKind==JsonValueKind.True;
        var strength=space.TryGetProperty("windowsStrength",out var level)&&level.ValueKind==JsonValueKind.Number&&level.TryGetInt32(out int n)&&n is >=0 and <=3?n:0;
        return new(colors[0],colors[^1],colors.Length==3?colors[1]:null,angle,grain,strength);
    }

    public static readonly (string Name,SpaceGradient Gradient)[] Presets=[
        ("Sunrise",new(Hue(85),Hue(355))), ("Lagoon",new(Hue(185),Hue(250))),
        ("Orchard",new(Hue(125),Hue(185))), ("Dusk",new(Hue(275),Hue(55),Hue(330))),
        ("Glacier",new(Hue(215),Hue(275))), ("Ember",new(Hue(25),Hue(85)))];
    static string Hue(int degrees)
    {
        double a=degrees*Math.PI/180;
        return $"#{new Lab(.70,.14*Math.Cos(a),.14*Math.Sin(a)).Rgb:X6}";
    }
    readonly record struct Lab(double L,double A,double B)
    {
        double Chroma => Math.Sqrt(A*A+B*B);
        public static Lab From(string hex,int strength,bool dark)
        {
            int rgb=int.Parse(hex.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
            static double Linear(int channel)
            {
                double x=(channel&255)/255d;
                return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
            }
            double r=Linear(rgb>>16),g=Linear(rgb>>8),b=Linear(rgb);
            double l=Math.Cbrt(.4122214708*r+.5363325363*g+.0514459929*b);
            double m=Math.Cbrt(.2119034982*r+.6806995451*g+.1073969566*b);
            double s=Math.Cbrt(.0883024619*r+.2817188376*g+.6299787005*b);
            double light=Math.Clamp(.2104542553*l+.793617785*m-.0040720468*s,.56,.80);
            double x=1.9779984951*l-2.428592205*m+.4505937099*s,y=.0259040371*l+.7827717662*m-.808675766*s;
            var (boost,low,high)=strength switch {
                1=>(1.15,0d,dark?.72:1d),2=>(1.3,dark?.48:.62,dark?.58:1d),
                3=>(1.6,dark?.40:.66,dark?.52:.82),_=>(1d,0d,1d)};
            double scale=Math.Min(boost,.20/Math.Max(1e-9,Math.Sqrt(x*x+y*y)));
            return new(Math.Clamp(light,low,high),x*scale,y*scale);
        }
        public Lab Mix(Lab other,double t)
        {
            double x=A+(other.A-A)*t,y=B+(other.B-B)*t;
            double c=Math.Sqrt(x*x+y*y);
            double k=c>1e-9?(Chroma+(other.Chroma-Chroma)*t)/c:1;
            return new(L+(other.L-L)*t,x*k,y*k);
        }
        public int Rgb
        {
            get
            {
                static double Cube(double x)=>x*x*x;
                static int Encode(double x)=>(int)Math.Round(255*Math.Clamp(x<=.0031308?12.92*x:1.055*Math.Pow(x,1/2.4)-.055,0,1));
                double l=Cube(L+.3963377774*A+.2158037573*B),m=Cube(L-.1055613458*A-.0638541728*B),s=Cube(L-.0894841775*A-1.291485548*B);
                return Encode(4.0767416621*l-3.3077115913*m+.2309699292*s)<<16 |
                       Encode(-1.2684380046*l+2.6097574011*m-.3413193965*s)<<8 |
                       Encode(-.0041960863*l-.7034186147*m+1.707614701*s);
            }
        }
    }
    public int[] Stops(bool dark)
    {
        var lab=Colours.Select(s=>Lab.From(s,Strength,dark)).ToArray();
        var stops=new int[24];
        for(int i=0;i<stops.Length;i++){
            double pos=i*(lab.Length-1)/23d;
            int left=Math.Min((int)pos,lab.Length-2);
            stops[i]=lab[left].Mix(lab[left+1],pos-left).Rgb;
        }
        return stops;
    }
    public double Opacity(bool dark)=>Strength switch {1=>dark?.22:.18,2=>dark?.40:.30,3=>dark?.72:.86,_=>dark?.11:.07};
}
