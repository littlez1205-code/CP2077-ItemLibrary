namespace GameTool.Adapters.Cyberpunk2077;

/// <summary>
/// Cyberpunk 2077 v2.31 存档容器常量。数值来自 ManualSave-7 实测，越界即拒绝，不截断。
/// </summary>
public static class Cp2077Format
{
    private static readonly byte[] VascBytes = [0x56, 0x41, 0x53, 0x43];
    private static readonly byte[] FzlcBytes = [0x46, 0x5A, 0x4C, 0x43];
    private static readonly byte[] DoneBytes = [0x45, 0x4E, 0x4F, 0x44];
    private static readonly byte[] NodeBytes = [0x45, 0x44, 0x4F, 0x4E];

    public static ReadOnlySpan<byte> Vasc => VascBytes;
    public static ReadOnlySpan<byte> Fzlc => FzlcBytes;
    public static ReadOnlySpan<byte> Done => DoneBytes;

    /// <summary>节点表魔数，磁盘序 45 44 4F 4E，即小端的 NODE。</summary>
    public static ReadOnlySpan<byte> Node => NodeBytes;

    /// <summary>节点个数安全上限。实测 ManualSave-7 为 1263。超过视为损坏。</summary>
    public const int MaxNodeCount = 1_000_000;

    /// <summary>块头 4 字节，磁盘序 34 5A 4C 58，即小端 u32 0x584C5A34。</summary>
    public const uint ChunkMagic = 0x584C5A34;

    /// <summary>
    /// 白名单：只接受实测过的版本对——2.31 为 269/2310，2.5 为 277/2500，2.51 为 277/2510（存档格式号与 2.5 相同，只有游戏版本号变了）。
    /// 不用范围判断：中间的存档格式或游戏版本没有验证过，宁可拒绝写入。
    /// 游戏更新后先用 info 核对（不支持的存档会在报错里给出两个版本号），再在 <see cref="VerifiedVersions"/> 末尾加一项，
    /// 并同步 <see cref="LatestSaveVersion"/> / <see cref="LatestGameVersion"/>；提示文字按表生成，说明文档由测试检查是否列全。
    /// </summary>
    public const uint SaveVersion231 = 269;
    public const uint GameVersion231 = 2310;

    public const uint SaveVersion250 = 277;
    public const uint GameVersion250 = 2500;

    public const uint SaveVersion251 = 277;
    public const uint GameVersion251 = 2510;

    public const uint SupportedSaveVersion = SaveVersion231;
    public const uint SupportedGameVersion = GameVersion231;

    public const uint LatestSaveVersion = SaveVersion251;
    public const uint LatestGameVersion = GameVersion251;

    /// <summary>实测过的版本对，从旧到新；最后一项必须是 <see cref="LatestSaveVersion"/> / <see cref="LatestGameVersion"/>。</summary>
    public static IReadOnlyList<VerifiedVersion> VerifiedVersions { get; } =
    [
        new(SaveVersion231, GameVersion231, "2.31"),
        new(SaveVersion250, GameVersion250, "2.5"),
        new(SaveVersion251, GameVersion251, "2.51")
    ];

    public static bool IsSupported(uint saveVersion, uint gameVersion) =>
        VerifiedVersions.Any(version => version.SaveVersion == saveVersion && version.GameVersion == gameVersion);

    /// <summary>界面与说明文档里列出的支持版本，如「2.31 / 2.5 / 2.51」。</summary>
    public static string SupportedVersionList => string.Join(" / ", VerifiedVersions.Select(version => version.Label));

    /// <summary>最新的支持版本，如「2.51」。</summary>
    public static string LatestVersionLabel => VerifiedVersions[^1].Label;

    /// <summary>分块表槽位数。合法块数是 1..512。未用槽位原样保留，不再要求全 0。</summary>
    public const int ChunkSlotCount = 512;

    /// <summary>
    /// 单块解压长度上限。实测每块 0x40000（262144）字节。
    /// 安全范围 1..16777216；超过视为损坏，避免解压炸弹。
    /// </summary>
    public const int MaxDecompressedChunkLength = 16 * 1024 * 1024;

    /// <summary>VASC 头到 FZLC 之前的字节数。元数据字符串实测为单字节 00。</summary>
    public const int HeaderBeforeFzlc = 25;

    public const int ChunkEntrySize = 12;
    public const int ChunkHeaderSize = 8;

    public const int FzlcOffset = HeaderBeforeFzlc;
    public const int ChunkCountOffset = HeaderBeforeFzlc + 4;
    public const int ChunkTableOffset = HeaderBeforeFzlc + 8;

    /// <summary>首块文件偏移。实测 ManualSave-7 为 0x1821（6177）。</summary>
    public const int FirstChunkOffset = ChunkTableOffset + (ChunkSlotCount * ChunkEntrySize);

    /// <summary>重新分块时每块的解压长度。实测存档按这个长度切。</summary>
    public const int DecompressedChunkSize = 0x40000;
}

/// <summary>白名单里的一个版本对：存档格式号、游戏版本号，以及界面上显示的版本名（如 2.31）。</summary>
public sealed record VerifiedVersion(uint SaveVersion, uint GameVersion, string Label);
