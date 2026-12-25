namespace Rules;

public class Options
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
