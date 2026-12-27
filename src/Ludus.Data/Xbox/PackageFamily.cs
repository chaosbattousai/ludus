using System.Security.Cryptography;
using System.Text;

namespace Ludus.Data.Xbox;

/// <summary>The name by which Windows knows a package in any version.</summary>
public static class PackageFamily
{
    private const string Digits = "0123456789abcdefghjkmnpqrstvwxyz";
    private const int HashLength = 13;

    /// <summary>Windows takes the first 64 bits of the hash of the publisher and writes them five by five.</summary>
    public static string NameOf(string name, string publisher)
    {
        var bits = string.Concat(SHA256.HashData(Encoding.Unicode.GetBytes(publisher)).Take(8).Select(b => b.ToString("b8"))) + "0";
        return $"{name}_{string.Concat(Enumerable.Range(0, HashLength).Select(i => Digits[Convert.ToInt32(bits.Substring(i * 5, 5), 2)]))}";
    }
}
