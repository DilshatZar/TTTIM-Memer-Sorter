namespace Rules;

public class Disabled
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
