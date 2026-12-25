namespace Rules;

public class Broken
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
