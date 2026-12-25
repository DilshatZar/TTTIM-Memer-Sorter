#nullable enable
namespace Basic;

public class FileNullable
{
    public void Clear() => X = 0;
    public int X;
}

public class LocalNullable
{
    public void Clear() => Y = 0;
#nullable disable
    public int Y;
}
