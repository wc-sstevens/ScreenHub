using System.IO;
using System.Windows.Media.Imaging;

namespace ScreenHub.App;

public sealed class AppTile
{
    public AppTile(string id, string name, byte[]? iconBytes)
    {
        Id = id;
        Name = name;
        Icon = Decode(iconBytes);
    }

    public string Id { get; }
    public string Name { get; }
    public BitmapImage? Icon { get; }
    public bool HasIcon => Icon is not null;
    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));

    private static BitmapImage? Decode(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 128;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is NotSupportedException or IOException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }
}
