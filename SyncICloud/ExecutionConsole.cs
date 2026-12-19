using System.Runtime.InteropServices;

internal static class ExecutionConsole
{
    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole();
    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    public static void Ouvrir()
    {
        if (OperatingSystem.IsWindows()) AllocConsole();
    }
    public static void Fermer()
    {
        if (OperatingSystem.IsWindows()) FreeConsole();
    }
}

internal sealed class JournalConsole(TextWriter console, TextWriter journal) : TextWriter
{
    public override System.Text.Encoding Encoding => journal.Encoding;
    public override void Write(char value) { console.Write(value); journal.Write(value); }
    public override void WriteLine(string? value) { console.WriteLine(value); journal.WriteLine(value); }
    public override void Flush() { console.Flush(); journal.Flush(); }
}
