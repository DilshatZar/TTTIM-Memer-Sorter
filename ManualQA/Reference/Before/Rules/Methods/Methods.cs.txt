namespace Rules;

public class Methods
{
    /// <summary>Increment the count.</summary>
    [System.Diagnostics.DebuggerStepThrough]
    private void Add() => Count++;
    public void Reset() => Count = 0;
    public int Count;

    public int Limit;
}
