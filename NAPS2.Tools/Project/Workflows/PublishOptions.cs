using CommandLine;

namespace NAPS2.Tools.Project.Workflows;

[Verb("publish", HelpText = "Build, test, package, and verify standard targets")]
public class PublishOptions : OptionsBase
{
    [Value(0, MetaName = "package type", Required = false, HelpText = "all|exe|msi|msix|zip")]
    public string? PackageType { get; set; }
    
    [Option('p', "platform", Required = false, HelpText = "all|win|win64|winarm")]
    public string? Platform { get; set; }

    [Option("noverify", Required = false, HelpText = "Don't run verification tests")]
    public bool NoVerify { get; set; }

    [Option("nogui", Required = false, HelpText = "Only run headless (no gui) tests")]
    public bool NoGui { get; set; }
}