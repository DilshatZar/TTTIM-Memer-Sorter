using System;

namespace Basic;

internal static class Program
{
    private static int Main()
    {
        var meter = new Meter { Value = 21 };
        var parts = new Parts { Count = 2 };
        parts.Clear();
        bool ok = Initializers.Read() == 42 && meter.Twice == 42 && parts.Value == 0;
        var probe = new ConditionalRanges();
        probe.Report();
#if DEBUG
        ok &= probe.DebugCount == 1;
        Console.WriteLine("Branch: DEBUG");
#elif STAGING
        ok &= probe.StageCount == 1;
        Console.WriteLine("Branch: STAGING");
#else
        ok &= probe.ReleaseCount == 1;
        Console.WriteLine("Branch: ELSE");
#endif
        Console.WriteLine(ok ? "PASS: initializers=42, extension=42, partial=0" : "FAIL");
        return ok ? 0 : 1;
    }
}
