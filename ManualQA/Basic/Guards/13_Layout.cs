namespace Basic;

[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public class Layout
{
    public void Clear() => X = 0;
    public int X;
}

[System.Runtime.InteropServices.ComImport]
[System.Runtime.InteropServices.Guid("FAF346FA-32E7-4F56-A52A-6BEB8CBFAEFD")]
public class ComSample
{
    public extern void Clear();
    public int X;
}
