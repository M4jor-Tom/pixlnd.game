namespace Pixlnd.Domain;

/// <summary>Default means absent; a present null remains distinguishable on the wire.</summary>
public readonly record struct Optional<T>
{
    public bool IsPresent { get; }
    public T Value { get; }

    public Optional(T value)
    {
        IsPresent = true;
        Value = value;
    }
}
