using System.Text.Json.Serialization;
using DotNut.JsonConverters;

namespace DotNut;

[JsonConverter(typeof(KeysetIdJsonConverter))]
public class KeysetId : IEquatable<KeysetId>, IEqualityComparer<KeysetId>
{
    public bool Equals(KeysetId? x, KeysetId? y)
    {
        if (ReferenceEquals(x, y))
            return true;
        if (ReferenceEquals(x, null))
            return false;
        if (ReferenceEquals(y, null))
            return false;
        if (x.GetType() != y.GetType())
            return false;
        return string.Equals(x._id, y._id, StringComparison.InvariantCultureIgnoreCase);
    }

    public int GetHashCode(KeysetId obj)
    {
        return StringComparer.InvariantCultureIgnoreCase.GetHashCode(obj._id);
    }

    public bool Equals(KeysetId? other)
    {
        return Equals(this, other);
    }

    public override bool Equals(object? obj)
    {
        return Equals(this, obj as KeysetId);
    }

    public override int GetHashCode()
    {
        return StringComparer.InvariantCultureIgnoreCase.GetHashCode(_id);
    }

    public static bool operator ==(KeysetId? left, KeysetId? right)
    {
        return (left is null && right is null)
            || left?.Equals(right) is true
            || right?.Equals(left) is true;
    }

    public static bool operator !=(KeysetId? left, KeysetId? right)
    {
        return !(left == right);
    }

    private readonly string _id;

    public KeysetId(string Id)
    {
        if (!IsValidLength(Id))
        {
            throw new ArgumentException("KeysetId must be 66, 16 or 12 (legacy) characters long");
        }
        _id = Id;
    }

    public static bool TryParse(string? id, out KeysetId? keysetId)
    {
        keysetId = id is not null && IsValidLength(id) ? new KeysetId(id) : null;
        return keysetId is not null;
    }

    private static bool IsValidLength(string id) =>
        id.Length == 66 // full length keysetId v2
        || id.Length == 16 // keysetId v1 or keysetId v2 short
        || id.Length == 12; // old pre-v1 base64 keysetId

    [Obsolete("KeysetId v2 can't be derived with this function. Use only for keysetId v1")]
    public KeysetId(Keyset keyset)
    {
        _id = keyset.GetKeysetId().ToString();
    }

    public override string ToString()
    {
        return _id;
    }

    public byte GetVersion()
    {
        string versionStr = _id.Substring(0, 2);
        return Convert.ToByte(versionStr, 16);
    }

    /// <summary>
    /// Returns true for v3 BLS12-381 keyset IDs (modern hex, version byte 0x02).
    /// Strict gate: does not assume future versions are BLS.
    /// </summary>
    public bool IsBlsKeyset()
    {
        if (_id.Length != 16 && _id.Length != 66) return false;
        if (!System.Text.RegularExpressions.Regex.IsMatch(_id, "^[0-9a-fA-F]+$")) return false;
        return _id.StartsWith("02", StringComparison.OrdinalIgnoreCase);
    }

    public byte[] GetBytes()
    {
        return Convert.FromHexString(_id);
    }
}
