using System.Reflection;

namespace NAPS2.Portable;

class Program
{
    static void Main(string[] args)
    {
        var portableExeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (portableExeDir != null)
        {
            var exePath = Path.Combine(portableExeDir, "App", "Papel.exe");
            Process.Start(exePath, GetRawArgs());
        }
    }

    // Gets the original command line without the exe path, so arguments are forwarded exactly as given
    private static string GetRawArgs()
    {
        var commandLine = Environment.CommandLine;
        // The exe path is either quoted or ends at the first whitespace (with no escaping)
        int end = commandLine.StartsWith("\"")
            ? commandLine.IndexOf('"', 1)
            : commandLine.IndexOfAny([' ', '\t']);
        return end == -1 ? "" : commandLine.Substring(end + 1).TrimStart();
    }
}