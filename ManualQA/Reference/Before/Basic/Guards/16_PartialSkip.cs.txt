namespace Basic;

public class SafePart
{
    public void Clear() => X = 0;
    public int X;
}

public class ProtectedPart
{
    private static int seed = System.Environment.TickCount;
    public static int Result = seed;
}
