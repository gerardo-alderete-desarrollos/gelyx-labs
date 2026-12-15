namespace GelyxLabs.Domain.Entities;

public class Holiday
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateOnly Date { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>True for "puente" (non official day off).</summary>
    public bool IsBridge { get; set; }
}
