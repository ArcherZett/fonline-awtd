using System.Drawing;
using System.Reflection;

namespace FOCalcNext.App.Theming;

internal static class AppIcon
{
    private const string ResourceName = "abomb_green.ico";
    private static readonly Lazy<Icon?> CachedIcon = new(LoadIcon, isThreadSafe: true);

    public static Icon? Shared => CachedIcon.Value;

    private static Icon? LoadIcon()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using Stream? stream = asm.GetManifestResourceStream(ResourceName);
            if (stream != null)
                return new Icon(stream);
        }
        catch
        {
            // Fallback below
        }

        try
        {
            string exePath = Application.ExecutablePath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                return Icon.ExtractAssociatedIcon(exePath);
        }
        catch
        {
            // Ignore icon load errors
        }

        return null;
    }
}
