namespace Rules;

public class Free
{
    public int Value;
    public int Twice => Value * 2;
    private void Add() => Value++;
    public void Reset() => Value = 0;
}
