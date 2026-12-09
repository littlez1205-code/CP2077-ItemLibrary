using System.Text.RegularExpressions;
using GameTool.Adapters.Cyberpunk2077;
using GameTool.Core;

namespace GameTool.Tests;

/// <summary>
/// 界面文字表（Desktop/wwwroot/i18n.js）：三种语言的键必须一致，说明对话框三个页签的结构（问答条数、列表项、小标题）也必须一致，
/// 免得某种语言漏翻、少一条说明。页面接在「不支持」原因后面的那句也要与宿主给的原因配得上，不重复、不漏说。
/// </summary>
public sealed partial class FrontendTextTests
{
    private static readonly string[] Languages = ["zh-cn", "zh-tw", "en-us"];

    /// <summary>每种语言里「等工具更新」和更新渠道（作者 B 站）的说法。</summary>
    private static readonly Dictionary<string, (string Wait, string Channel)> UnsupportedWords = new(StringComparer.Ordinal)
    {
        ["zh-cn"] = ("等待", "B 站"),
        ["zh-tw"] = ("等待", "B 站"),
        ["en-us"] = ("wait", "Bilibili")
    };

    private static readonly string Source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wwwroot", "i18n.js"));

    [Fact]
    public void EveryLanguage_DefinesTheSameKeys()
    {
        var table = Section("const I18N = {");
        var keys = Languages.ToDictionary(language => language, language =>
            KeyPattern().Matches(Block(table, language)).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal));
        Assert.True(keys["zh-cn"].Count > 100, "没有解析出 zh-cn 的键。");
        foreach (var language in Languages)
        {
            Assert.Empty(keys["zh-cn"].Except(keys[language]));
            Assert.Empty(keys[language].Except(keys["zh-cn"]));
        }
    }

    [Fact]
    public void HelpPanes_HaveTheSameStructureInEveryLanguage()
    {
        var help = Section("const HELP_PANES_HTML = {");
        var shapes = Languages.ToDictionary(language => language, language => Shape(Block(help, language)));
        Assert.Equal(12, shapes["zh-cn"]["faq"].Questions);
        foreach (var language in Languages)
            Assert.Equal(shapes["zh-cn"], shapes[language]);
    }

    /// <summary>说明对话框「关于」页的运行环境要列全支持的游戏版本（游戏更新、版本表加了一项后，三种语言都要跟着改）。</summary>
    [Fact]
    public void AboutPane_ListsEverySupportedGameVersion_InEveryLanguage()
    {
        var help = Section("const HELP_PANES_HTML = {");
        foreach (var language in Languages)
        {
            var about = PanePattern().Matches(Block(help, language)).Single(pane => pane.Groups[1].Value == "about").Groups[2].Value;
            Assert.Contains(Cp2077Format.SupportedVersionList, about);
        }
    }

    /// <summary>
    /// 「不支持」的提示 = 宿主给的原因（Cp2077Adapter.Probe）+ 页面补的 unsupportedHint。原因已经说了怎么办
    /// （游戏更新后的新存档要等工具适配，旧存档重新存档即可升级），页面那句只补安全说明和更新渠道：
    /// 每种语言里新存档的整句只说一次「等待」，旧存档一次都不说；更新渠道正好说一次。
    /// </summary>
    [Fact]
    public void UnsupportedHint_AddsOnlyTheSafetyNoteAndUpdateChannel()
    {
        var table = Section("const I18N = {");
        foreach (var language in Languages)
        {
            var match = UnsupportedHintPattern().Match(Block(table, language));
            Assert.True(match.Success, language + " 缺少 unsupportedHint。");
            var hint = match.Groups[1].Value;
            string newer, older;
            using (UiText.Use(language))
            {
                // 新存档按版本表取「比最新支持版本还新」的一对（现在是 277/2520，即 2.52），版本表加了新版本也不用改这里。
                newer = ProbeReason(Cp2077Format.LatestSaveVersion, Cp2077Format.LatestGameVersion + 10);
                older = ProbeReason(saveVersion: 261, gameVersion: 2100);
            }

            var (wait, channel) = UnsupportedWords[language];
            Assert.True(Occurrences(newer + hint, wait) == 1, $"{language} 新存档应只说一次「{wait}」：{newer} + {hint}");
            Assert.True(Occurrences(older + hint, wait) == 0, $"{language} 旧存档不应说「{wait}」：{older} + {hint}");
            Assert.True(Occurrences(newer + hint, channel) == 1, $"{language} 新存档应说一次更新渠道「{channel}」：{newer} + {hint}");
            Assert.True(Occurrences(older + hint, channel) == 1, $"{language} 旧存档应说一次更新渠道「{channel}」：{older} + {hint}");
        }
    }

    /// <summary>只有存档头（VASC、存档格式、游戏版本）的文件，交给适配器判断是否支持，返回不支持的原因。</summary>
    private static string ProbeReason(uint saveVersion, uint gameVersion)
    {
        var head = new byte[12];
        "VASC"u8.CopyTo(head);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(4), saveVersion);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), gameVersion);
        var path = Path.Combine(Path.GetTempPath(), "GameTool-hint-" + Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(path, head);
        try
        {
            var support = new Cp2077Adapter().Probe(path);
            Assert.False(support.Supported);
            return support.Reason!;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static int Occurrences(string text, string phrase) =>
        Regex.Count(text, Regex.Escape(phrase), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly record struct PaneShape(int Questions, int Answers, int ListItems, int Headings, int Lists);

    private static Dictionary<string, PaneShape> Shape(string languageBlock)
    {
        var shapes = new Dictionary<string, PaneShape>(StringComparer.Ordinal);
        foreach (Match pane in PanePattern().Matches(languageBlock))
        {
            var html = pane.Groups[2].Value;
            shapes[pane.Groups[1].Value] = new PaneShape(
                Count(html, "<dt>"), Count(html, "<dd>"), Count(html, "<li>"), Count(html, "<h4>"), Count(html, "<ul"));
        }

        Assert.Equal(["about", "faq", "start"], shapes.Keys.Order(StringComparer.Ordinal));
        return shapes;
    }

    private static int Count(string text, string tag) => Regex.Count(text, Regex.Escape(tag));

    /// <summary>从声明开始到第一个顶格的 "};" 为止。</summary>
    private static string Section(string declaration)
    {
        var start = Source.IndexOf(declaration, StringComparison.Ordinal);
        Assert.True(start >= 0, "i18n.js 里没有 " + declaration);
        var end = Source.IndexOf("\n};", start, StringComparison.Ordinal);
        Assert.True(end > start);
        return Source[start..end];
    }

    /// <summary>一种语言的那一块：从 `  "zh-cn": {` 到下一个两格缩进的 `  }`。</summary>
    private static string Block(string section, string language)
    {
        var header = "\n  \"" + language + "\": {";
        var start = section.IndexOf(header, StringComparison.Ordinal);
        Assert.True(start >= 0, "缺少语言 " + language);
        var end = BlockEndPattern().Match(section, start + header.Length);
        return end.Success ? section[start..end.Index] : section[start..];
    }

    [GeneratedRegex(@"^    ([A-Za-z][A-Za-z0-9_]*):", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"^    (start|faq|about): `(.*?)`", RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex PanePattern();

    [GeneratedRegex(@"^  \}", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex BlockEndPattern();

    [GeneratedRegex(@"^    unsupportedHint: ""([^""]*)"",", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex UnsupportedHintPattern();
}
