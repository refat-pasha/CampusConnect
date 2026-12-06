using CampusConnect.Domain.Common;

namespace CampusConnect.Domain.Entities.System;

/// <summary>
/// Configurable key/value policy store. Holds values that must not be hardcoded, such as
/// registration credit limits, the attendance warning threshold and payment grace days.
/// </summary>
public class SystemSetting : SystemEntity
{
    public string Key { get; set; } = null!;

    public string? Value { get; set; }

    /// <summary>String, Int32, Decimal, Boolean, Json.</summary>
    public string ValueType { get; set; } = "String";

    public string? Description { get; set; }

    public string Category { get; set; } = "General";

    /// <summary>When true the value is safe to return to any authenticated client.</summary>
    public bool IsPublic { get; set; }
}