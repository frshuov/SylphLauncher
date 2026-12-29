using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SylphLauncher.Core;

public sealed class OfflinePlayer
{
    public string Name { get; }
    public Guid Id { get; }

    public OfflinePlayer(string name)
    {
        if (!Regex.IsMatch(name, @"\A[a-zA-Z0-9_]{3,16}\z"))
            throw new ArgumentException("玩家名需为 3 至 16 个英文字母、数字或下划线。");

        Name = name;
        Id = CreateOfflineId(name);
    }

    private static Guid CreateOfflineId(string name)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes($"OfflinePlayer:{name}"));
        bytes[6] = (byte)((bytes[6] & 0x0f) | 0x30);
        bytes[8] = (byte)((bytes[8] & 0x3f) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }
}
