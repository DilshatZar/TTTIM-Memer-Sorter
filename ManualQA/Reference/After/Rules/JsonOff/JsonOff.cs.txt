namespace Rules;

public class JsonOff
{
    public void Reset() => Value = 0;
    private void Add() => Value++;
    public int Value;
}
