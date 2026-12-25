namespace Rules;

public class BadSyntax
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
