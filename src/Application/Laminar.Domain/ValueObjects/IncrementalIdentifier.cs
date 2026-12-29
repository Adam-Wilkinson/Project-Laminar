namespace Laminar.Domain.ValueObjects;

public static class IncrementalIdentifier
{
    private static readonly Dictionary<Type, int> MaxValues = [];

    public static IncrementalIdentifier<T> Next<T>()
    {
        if (!MaxValues.TryGetValue(typeof(T), out var value))
        {
            MaxValues.Add(typeof(T), 0);
            value = 0;
        }

        MaxValues[typeof(T)] = value + 1;
        return new IncrementalIdentifier<T>(value);
    }
}

public class IncrementalIdentifier<T> : IEquatable<IncrementalIdentifier<T>>
{
    private readonly int _value;
    
    internal IncrementalIdentifier(int value)
    {
        _value = value;
    }

    public bool Equals(IncrementalIdentifier<T>? other) => _value == other?._value;

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((IncrementalIdentifier<T>)obj);
    }

    public override int GetHashCode() => _value.GetHashCode();
    
    public override string ToString() => _value.ToString();
}