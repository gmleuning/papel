using System.Collections;
using NAPS2.App.Tests.Targets;

namespace NAPS2.App.Tests;

public class AppTestData : IEnumerable<object[]>
{
    public IEnumerator<object[]> GetEnumerator()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return new object[] { new WindowsAppTestTarget() };
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}