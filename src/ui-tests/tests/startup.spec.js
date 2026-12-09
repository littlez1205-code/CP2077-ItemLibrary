// @ts-check
"use strict";

const { test, expect, HostError, CARD_COUNT, UNSUPPORTED_REASONS } = require("./host");

const SLOT = "C:/saves/ManualSave-1/sav.dat";

/** 各语言里「自动」分组的标题、「等工具更新」的说法，以及更新渠道（作者 B 站）的说法。 */
const WORDS = {
  "zh-cn": { auto: "自动", wait: /等待/g, channel: "作者 B 站动态" },
  "zh-tw": { auto: "自動", wait: /等待/g, channel: "作者 B 站動態" },
  "en-us": { auto: "Auto", wait: /wait/gi, channel: "Bilibili" }
};

/**
 * 错误区里「等工具更新」说了几次。
 * @param {import("@playwright/test").Locator} error
 * @param {RegExp} wait
 */
async function waitCount(error, wait) {
  return ((await error.textContent()) || "").match(wait)?.length ?? 0;
}

test("启动后选中第一个可用存档，列出它的物品，标题带游戏名", async ({ page, host }) => {
  await host.open();
  await expect(page.locator("#grid .item")).toHaveCount(CARD_COUNT);
  await expect(page.locator("#title")).toHaveText("Cyberpunk 2077 · 物品库");
  await expect(page.locator("#slot-name")).toHaveText("ManualSave-1");
  expect(host.paramsOf("library.catalog")[0]).toMatchObject({ gameId: "cp2077", slot: SLOT });
});

test("搜索框里的文字交给宿主查询", async ({ page, host }) => {
  await host.open();
  await page.locator("#search").fill("夹克");
  await expect.poll(() => host.paramsOf("library.catalog").map((params) => params.query)).toContain("夹克");
});

test("宿主报错时显示错误信息", async ({ page, host }) => {
  host.on("saves.list", () => {
    throw new HostError("failed", "读不到存档目录");
  });
  await host.open({ waitForItems: false });
  await expect(page.locator("#error")).toContainText("读不到存档目录");
});

for (const language of ["zh-cn", "zh-tw", "en-us"]) {
  test(`不支持的存档：显示原因和更新提示，不读物品目录（${language}）`, async ({ page, host }) => {
    host.state.language = language;
    await host.open({ query: "?lang=" + language });
    const text = await host.text(language);
    const words = WORDS[language];
    const error = page.locator("#error");
    const catalogCalls = host.paramsOf("library.catalog").length;
    await page.locator("#saves-pane .group-title", { hasText: words.auto }).click();

    // 游戏更新后的新存档：宿主的原因已经说了要等工具适配，页面只补安全说明和更新渠道，整句只说一次。
    await page.locator("#saves-pane .slot", { hasText: "AutoSave-1" }).click();
    await expect(page.locator("#slot-name")).toHaveText("AutoSave-1");
    await expect(error).toContainText(UNSUPPORTED_REASONS.newer[language]);
    await expect(error).toContainText(text.unsupportedHint);
    await expect(error).toContainText(words.channel);
    expect(await waitCount(error, words.wait)).toBe(1);

    // 旧版本存档：原因说重新存档即可升级；补的那句不提等待适配，不让人以为这是游戏更新后的新存档。
    await page.locator("#saves-pane .slot", { hasText: "AutoSave-2" }).click();
    await expect(page.locator("#slot-name")).toHaveText("AutoSave-2");
    await expect(error).toContainText(UNSUPPORTED_REASONS.older[language]);
    await expect(error).toContainText(text.unsupportedHint);
    await expect(error).toContainText(words.channel);
    expect(await waitCount(error, words.wait)).toBe(0);

    await expect(page.locator("#library")).toBeHidden();
    expect(host.paramsOf("library.catalog")).toHaveLength(catalogCalls);
  });
}

/** 读存档时才报的「不支持」，与真实宿主一样（SaveContainer，按版本表列出白名单）。 */
const READ_UNSUPPORTED = "存档版本 277、游戏版本 2520 不在白名单内。支持范围：v2.31（存档 269，游戏 2310）、v2.5（存档 277，游戏 2500）、v2.51（存档 277，游戏 2510）。";

test("读存档时才发现不支持（unsupported_save）：原因后面同样补上安全说明和更新渠道", async ({ page, host }) => {
  host.on("library.catalog", () => {
    throw new HostError("unsupported_save", READ_UNSUPPORTED);
  });
  await host.open({ waitForItems: false });
  const text = await host.text("zh-cn");
  const error = page.locator("#error");
  await expect(error).toContainText(READ_UNSUPPORTED);
  await expect(error).toContainText(text.unsupportedHint);
  await expect(error).toContainText(WORDS["zh-cn"].channel);
  await expect(page.locator("#library")).toBeHidden();
});
