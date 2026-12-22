public class MyMessage
{
    public string Source { get; set; } = "";
}

public class OtherMessage
{
    public bool Truncated { get; set; }
}

public record Invoice(string Id, decimal Total);
