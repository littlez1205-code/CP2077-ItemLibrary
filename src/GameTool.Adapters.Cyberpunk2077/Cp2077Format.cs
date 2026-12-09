using System.Globalization;
using GameTool.Core;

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
    /// 白名单：只接受实测过的版本对——2.31 为 269/2310，2.5 为 277/2500。
    /// 不用范围判断：中间的存档格式或游戏版本没有验证过，宁可拒绝写入。游戏更新后先用 info 核对，再在这里加一对，
    /// 并改 <see cref="UnsupportedReason"/> 里写的支持范围。
    /// </summary>
    public const uint SaveVersion231 = 269;
    public const uint GameVersion231 = 2310;

    public const uint SaveVersion250 = 277;
    public const uint GameVersion250 = 2500;

    public const uint SupportedSaveVersion = SaveVersion231;
    public const uint SupportedGameVersion = GameVersion231;

    public const uint LatestSaveVersion = SaveVersion250;
    public const uint LatestGameVersion = GameVersion250;

    public static bool IsSupported(uint saveVersion, uint gameVersion) =>
        (saveVersion == SaveVersion231 && gameVersion == GameVersion231)
        || (saveVersion == SaveVersion250 && gameVersion == GameVersion250);

    /// <summary>
    /// 不在白名单内的存档：是哪个游戏版本的存档、该怎么办。比 2.5 新的（游戏更新后）不能靠重新存档解决，只能等工具适配；
    /// 其余（更旧，或版本对不上）在游戏里读取后重新存档即可升级。
    /// 存档列表（Cp2077Adapter.Probe）和读存档（SaveContainer）用同一句。桌面端在后面接上 i18n.js 的 unsupportedHint
    /// （安全说明和更新渠道）：怎么办只在这里说，更新渠道只在那句说，免得重复。
    /// </summary>
    internal static string UnsupportedReason(uint saveVersion, uint gameVersion)
    {
        var game = FormatGameVersion(gameVersion);
        return saveVersion > LatestSaveVersion || gameVersion > LatestGameVersion
            ? UiText.T($"游戏 {game} 版本的存档（存档格式 {saveVersion}），比本工具支持的 2.5 更新；需要等待工具适配新版本。", $"遊戲 {game} 版本的存檔（存檔格式 {saveVersion}），比本工具支援的 2.5 更新；需要等待工具適配新版本。", $"Save from game version {game} (save format {saveVersion}) is newer than 2.5, the newest version this tool supports; wait for an update of the tool.")
            : UiText.T($"游戏 {game} 版本的存档（存档格式 {saveVersion}），本工具支持 2.31 与 2.5；在游戏里读取后重新存档即可升级。", $"遊戲 {game} 版本的存檔（存檔格式 {saveVersion}），本工具支援 2.31 與 2.5；在遊戲裡讀取後重新存檔即可升級。", $"Save from game version {game} (save format {saveVersion}); this tool supports 2.31 and 2.5. Load it in game and save again to upgrade it.");
    }

    /// <summary>存档头里的游戏版本写成玩家熟悉的样子：2310 → 2.31，2500 → 2.5。</summary>
    internal static string FormatGameVersion(uint gameVersion)
    {
        var major = gameVersion / 1000;
        var minor = gameVersion % 1000;
        var minorText = minor % 100 == 0
            ? minor / 100
            : minor % 10 == 0
                ? minor / 10
                : minor;
        return string.Create(CultureInfo.InvariantCulture, $"{major}.{minorText}");
    }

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
