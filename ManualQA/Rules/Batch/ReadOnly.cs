namespace Rules;

public class ReadOnlyCase
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
