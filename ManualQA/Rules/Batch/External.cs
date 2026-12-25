namespace Rules;

public class External
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
