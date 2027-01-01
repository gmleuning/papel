using NAPS2.Tools.Project.Installation;
using NAPS2.Tools.Project.Targets;

namespace NAPS2.Tools.Project.Verification;

public static class ExeSetupVerifier
{
    public static void Verify(Platform platform, string version)
    {
        ExeInstaller.Install(platform, version, false);
        Verifier.RunVerificationTests(ProjectHelper.GetInstallationFolder(platform));

        var exePath = ProjectHelper.GetPackagePath("exe", platform, version);
        Output.OperationEnd($"Verified exe installer: {exePath}");
    }
}