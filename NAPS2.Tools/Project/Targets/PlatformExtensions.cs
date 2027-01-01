namespace NAPS2.Tools.Project.Targets;

public static class PlatformExtensions
{
    public static bool IsWindows(this Platform platform) => platform is Platform.Win64 or Platform.WinArm64;
}