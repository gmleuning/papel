using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NAPS2.Tools;

// TODO: N2Config vs files in Naps2UserFolder?
public static class N2Config
{
    public static string ShareDir
    {
        get
        {
            var dir = EnsureConfigFile().Value<string>("share-dir");
            if (string.IsNullOrEmpty(dir))
            {
                throw new Exception("Expected share-dir to be specified in NAPS2.Tools/n2-config.json");
            }
            return dir;
        }
    }

    public static string? WindowsIdentity => EnsureConfigFile().Value<string>("windows-identity") ?? "";

    private static JToken EnsureConfigFile()
    {
        if (!File.Exists(Paths.ConfigFile))
        {
            File.WriteAllText(Paths.ConfigFile, "{\n    \"share-dir\": \"\",\n    \"windows-identity\": \"\"\n}\n");
        }
        using var file = File.OpenText(Paths.ConfigFile);
        using var reader = new JsonTextReader(file);
        return JToken.ReadFrom(reader);
    }
}