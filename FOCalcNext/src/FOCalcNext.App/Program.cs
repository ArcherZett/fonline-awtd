using FOCalcNext.App.Forms;
using FOCalcNext.Core.Catalog;

namespace FOCalcNext.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        PerkCatalog.ValidateCatalog();
        Application.Run(new MainForm());
    }
}
