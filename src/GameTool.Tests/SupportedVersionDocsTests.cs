using GameTool.Adapters.Cyberpunk2077;

namespace GameTool.Tests;

/// <summary>
/// README 和发布包里的《使用说明.txt》要列全支持的游戏版本（与 <see cref="Cp2077Format.VerifiedVersions"/> 一致）：
/// 游戏更新、版本表加了一项后，文档忘了改就会失败。界面说明的同类检查在 <see cref="FrontendTextTests"/>。
/// </summary>
public class SupportedVersionDocsTests
{
    [Theory]
    [InlineData("README.md")]
    [InlineData("release-readme.txt")]
    public void Document_ListsEverySupportedGameVersion(string name)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", name));
        Assert.Contains(Cp2077Format.SupportedVersionList, text);
    }
}
