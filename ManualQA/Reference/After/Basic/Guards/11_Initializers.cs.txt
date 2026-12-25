namespace Basic;

public class Initializers
{
    public static int Read() => Result;
    private static int seed = GetSeed();
    public static int Result = seed + 1;
    private static int GetSeed() => 41;
}

public class Mixed
{
    public int Snapshot { get; } = System.Environment.TickCount;
    public int Stamp = System.Environment.TickCount;
}
