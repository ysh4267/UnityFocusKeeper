namespace UnityFocusKeeper;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using var mutex = new Mutex(initiallyOwned: true, name: "UnityFocusKeeper.SingleInstance", out bool createdNew);
        if (!createdNew) return;

        Application.Run(new TrayContext());
    }
}
