namespace Basic;

public class Access
{
    private void Hidden() { }
    private protected void FamilyLocal() { }
    protected void Family() { }
    protected internal void Shared() { }
    internal void Local() { }
    public void Zebra() { }
    public void Apple() { }
    public int Mutable;
    public readonly int Fixed;
    public static int Global;
    public static readonly int SharedFixed;
    public const int Max = 100;
}
