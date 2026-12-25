namespace Shared;

public class SharedCounter
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
