namespace Njord.Serialization.Generators;

/// <summary>A member of a composite: a property, matched to a constructor parameter.</summary>
internal sealed class ShapeMember
{
    public ShapeMember(string propertyName, Shape shape)
    {
        PropertyName = propertyName;
        Shape = shape;
    }

    /// <summary>Name of the property read when writing.</summary>
    public string PropertyName { get; }

    /// <summary>How the member is written.</summary>
    public Shape Shape { get; }
}
