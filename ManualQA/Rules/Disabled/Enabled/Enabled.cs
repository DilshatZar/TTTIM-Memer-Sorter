namespace Rules;

public class Enabled
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
