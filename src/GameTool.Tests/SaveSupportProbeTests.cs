using System.Buffers.Binary;
using GameTool.Adapters.Cyberpunk2077;

namespace GameTool.Tests;

public class SaveSupportProbeTests
{
    [Fact]
    public void Probe_ReadsOnlyTheHeader()
    {
        var adapter = new Cp2077Adapter();
        var path = Path.Combine(Path.GetTempPath(), "GameTool-probe-" + Guid.NewGuid().ToString("N"));
        var head = new byte[12];
        "VASC"u8.CopyTo(head);
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), 261);
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), 2100);
        File.WriteAllBytes(path, head);
        try
        {
            var support = adapter.Probe(path);
            Assert.False(support.Supported);
            Assert.Contains("2.1", support.Reason);
            Assert.Contains("261", support.Reason);
            Assert.Contains("2.31", support.Reason);
            Assert.Contains("重新存档", support.Reason);

            // 游戏更新后的新存档：不能靠重新存档解决，要等工具适配。
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), 280);
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), 2600);
            File.WriteAllBytes(path, head);
            var newer = adapter.Probe(path);
            Assert.False(newer.Supported);
            Assert.Contains("2.6", newer.Reason);
            Assert.Contains("等待工具适配", newer.Reason);
            Assert.DoesNotContain("重新存档", newer.Reason);

            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), 269);
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), 2310);
            File.WriteAllBytes(path, head);
            Assert.True(adapter.Probe(path).Supported);

            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), 277);
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), 2500);
            File.WriteAllBytes(path, head);
            Assert.True(adapter.Probe(path).Supported);

            // 2.51：存档格式号仍是 277，只有游戏版本号变为 2510。
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), 277);
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), 2510);
            File.WriteAllBytes(path, head);
            Assert.True(adapter.Probe(path).Supported);

            // 只认实测过的版本对：两个版本之间、或存档格式与游戏版本错配的组合一律不支持。
            foreach (var (save, game) in new (uint, uint)[] { (273, 2400), (277, 2310), (269, 2500), (270, 2310), (276, 2500), (277, 2505), (269, 2510), (278, 2510), (277, 2520) })
            {
                BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), save);
                BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), game);
                File.WriteAllBytes(path, head);
                Assert.False(adapter.Probe(path).Supported, $"{save}/{game} 不应被支持");
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// 版本表从旧到新、最后一项就是 Latest 常量；每一对都能通过存档头检查；版本名与提示里显示的游戏版本一致
    /// （游戏更新后只需在表末尾加一项并同步 Latest 常量，这里防止漏改或写错版本名）。
    /// </summary>
    [Fact]
    public void VerifiedVersions_AreOrdered_EndWithLatest_AndEveryPairIsSupported()
    {
        var versions = Cp2077Format.VerifiedVersions;
        Assert.True(versions.Count >= 2);
        Assert.Equal(Cp2077Format.LatestSaveVersion, versions[^1].SaveVersion);
        Assert.Equal(Cp2077Format.LatestGameVersion, versions[^1].GameVersion);
        Assert.Equal(versions[^1].Label, Cp2077Format.LatestVersionLabel);
        Assert.Equal(string.Join(" / ", versions.Select(version => version.Label)), Cp2077Format.SupportedVersionList);
        for (var i = 1; i < versions.Count; i++)
        {
            Assert.True(versions[i].SaveVersion >= versions[i - 1].SaveVersion, $"{versions[i].Label} 的存档格式比上一项旧");
            Assert.True(versions[i].GameVersion > versions[i - 1].GameVersion, $"{versions[i].Label} 的游戏版本不比上一项新");
        }

        var adapter = new Cp2077Adapter();
        var path = Path.Combine(Path.GetTempPath(), "GameTool-probe-" + Guid.NewGuid().ToString("N"));
        var head = new byte[12];
        "VASC"u8.CopyTo(head);
        try
        {
            foreach (var version in versions)
            {
                Assert.True(Cp2077Format.IsSupported(version.SaveVersion, version.GameVersion));
                BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), version.SaveVersion);
                BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), version.GameVersion);
                File.WriteAllBytes(path, head);
                Assert.True(adapter.Probe(path).Supported, $"{version.Label} 应被支持");

                // 同一游戏版本配一个更新的存档格式：不支持，提示里显示的游戏版本就是表里的版本名。
                BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), Cp2077Format.LatestSaveVersion + 1);
                File.WriteAllBytes(path, head);
                var newer = adapter.Probe(path);
                Assert.False(newer.Supported);
                Assert.Contains($"游戏 {version.Label} 版本的存档", newer.Reason);
                Assert.Contains($"比本工具支持的 {Cp2077Format.LatestVersionLabel} 更新", newer.Reason);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }
}
