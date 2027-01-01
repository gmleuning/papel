using CommandLine;

namespace NAPS2.Tools.Project.Packaging;

[Verb("pkg", HelpText = "Package the project, 'pkg {all|exe|msi|msix|zip}'")]
public class PackageOptions : OptionsBase
{
    [Value(0, MetaName = "package type", Required = false, HelpText = "all|exe|msi|msix|zip")]
    public string? PackageType { get; set; }

    [Option('p', "platform", Required = false, HelpText = "win|win64|winarm")]
    public string? Platform { get; set; }

    [Option("name", Required = false, HelpText = "Name to be appended to the package filename")]
    public string? Name { get; set; }

    [Option("nosign", Required = false, HelpText = "Skip code signing")]
    public bool NoSign { get; set; }

}