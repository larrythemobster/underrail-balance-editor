namespace SyntheticFixture;

public class Sample
{
    public int Compute(int value) => value + 7;
    public string Compute(string value) => value + "!";
    public class Nested { public void Marker() { } }
}
