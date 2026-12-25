namespace Rules;

public class SpacingCRLF
{
	public void Reset() => Value = 0;


	public int Value;

	public int Limit;
	// Increment.
	private void Add() => Value++;
}
