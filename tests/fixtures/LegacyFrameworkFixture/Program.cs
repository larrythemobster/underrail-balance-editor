using System;

namespace SyntheticFixture
{
    internal static class LegacyProbe
    {
        private static int Main() => IntPtr.Size == 4 && Environment.Version.Major == 4 ? 0 : 1;
    }
}
