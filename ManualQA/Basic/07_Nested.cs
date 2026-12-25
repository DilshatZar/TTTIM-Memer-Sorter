namespace Basic;

public class Outer
{
    public class Inner
    {
        public void Clear() => X = 0;
        public int X;
    }
    public void Reset() => Count = 0;
    public int Count;
}

public struct FixedStruct
{
    public void Clear() => X = 0;
    public int X;
}

public record FixedRecord
{
    public void Clear() => X = 0;
    public int X;
}

public interface IFixed
{
    void Clear();
    int X { get; }
}
