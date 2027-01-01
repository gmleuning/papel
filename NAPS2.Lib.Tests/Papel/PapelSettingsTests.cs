using NAPS2.Papel;
using Xunit;

namespace NAPS2.Lib.Tests.Papel;

public class PapelSettingsTests
{
    [Fact]
    public void MigrateAddsUndoAndReplacesSplitSpreads()
    {
        var settings = new PapelSettings { RoteItems = ["open", "splitSpreads", "del", "settings"] };
        Assert.True(settings.Migrate());
        Assert.Equal(["open", "split", "undo", "redo", "del", "settings"], settings.RoteItems);

        // If they're removed again, that should stick
        settings.RoteItems = ["open"];
        Assert.False(settings.Migrate());
        Assert.Equal(["open"], settings.RoteItems);
    }
}
