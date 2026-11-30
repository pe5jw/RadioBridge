using System.Runtime.InteropServices;

namespace RadioBridge;

/// <summary>
/// RadioBridge is een vensterprogramma (WinExe), dus Windows opent geen consolevenster.
/// Voor tekstuitvoer (--help, --version, --headless) koppelen we ons alsnog aan een console.
/// Op Linux/macOS doet dit niets: daar is stdout altijd gewoon beschikbaar.
/// </summary>
internal static class WindowsConsole
{
    private const uint AttachParentProcess = 0xFFFFFFFF;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();

    /// <summary>
    /// Koppel aan de terminal waaruit RadioBridge gestart is (cmd / PowerShell).
    /// createIfNone: geen terminal (bijv. snelkoppeling) → eigen consolevenster openen.
    /// Moet aangeroepen worden vóór het eerste gebruik van Console.
    /// </summary>
    public static void Attach(bool createIfNone)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            if (AttachConsole(AttachParentProcess))
            {
                // De prompt van de terminal staat er al; begin op een nieuwe regel
                Console.WriteLine();
                return;
            }
            if (createIfNone) AllocConsole();
        }
        catch { /* geen console beschikbaar: uitvoer gaat verloren, programma werkt verder */ }
    }
}
