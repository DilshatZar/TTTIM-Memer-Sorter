namespace Rules;

public class Unsaved
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
