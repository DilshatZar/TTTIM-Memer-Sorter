namespace Basic;

public class Conditional
{
    public void Clear() => X = 0;
#if DEBUG
    public const int DebugValue = 1;
#endif
    public int X;
}
