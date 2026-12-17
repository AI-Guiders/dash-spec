using System.Text.Json;
using DashSpec.Host.E2E.Hosting;
using DashSpec.Host.E2E.Playwright;
using Microsoft.Playwright;
using Xunit;

namespace DashSpec.Host.E2E;

[Collection(nameof(E2eTestCollection))]
public sealed class NavigationSidebarProbeTests(PlaywrightBrowserFixture playwright)
{
    [Fact]
    public async Task Radzen_sidebar_selects_navigation_and_collapses_when_toggled()
    {
        var baseUrl = Environment.GetEnvironmentVariable("DASHSPEC_E2E_BASE_URL");
        var hostProjectDirectory = DashSpecWebApplicationFactory.ResolveHostProjectDirectory();
        var hostModulePath = Path.GetFullPath(Path.Combine(
            hostProjectDirectory, "..", "..", "samples", "ai-landscape", "ai-host.ds"));
        using var factory = string.IsNullOrWhiteSpace(baseUrl)
            ? new DashSpecWebApplicationFactory(hostModulePath)
            : null;
        if (factory is not null)
        {
            _ = factory.CreateClient();
            baseUrl = factory.BaseUrl;
        }

        var targetUrl = baseUrl ?? throw new InvalidOperationException("E2E base URL was not set.");
        var context = await playwright.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1024, Height = 453 },
        });
        var page = await context.NewPageAsync();
        try
        {
            await page.GotoAsync(targetUrl.TrimEnd('/') + "/", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 180_000,
            });
            await page.WaitForSelectorAsync(".rz-sidebar .rz-panel-menu", new PageWaitForSelectorOptions
            {
                Timeout = 60_000,
            });
            var toggleAboveSidebar = await page.EvaluateAsync<bool>(@"() => {
                const header = document.querySelector('.dash-radzen-header');
                const sidebar = document.querySelector('.rz-sidebar');
                if (header == null || sidebar == null) return false;
                const headerBounds = header.getBoundingClientRect();
                const sidebarBounds = sidebar.getBoundingClientRect();
                return Math.abs(headerBounds.left - sidebarBounds.left) < 1 &&
                       headerBounds.bottom <= sidebarBounds.top + 1 &&
                       headerBounds.height <= 49;
            }");
            Assert.True(toggleAboveSidebar, "The menu should start directly below the hamburger button.");
            var activeItems = page.Locator(".rz-panel-menu .rz-navigation-item-wrapper-active");
            Assert.True(await activeItems.CountAsync() > 0, "The current navigation entry isn't highlighted.");

            if (factory is not null)
            {
                var inactiveItemIndex = await page.EvaluateAsync<int>(@"() => {
                    const items = Array.from(document.querySelectorAll('.rz-panel-menu .rz-navigation-item-wrapper'));
                    return items.findIndex(item => {
                        const text = item.innerText.trim();
                        return !item.classList.contains('rz-navigation-item-wrapper-active') &&
                               text.length > 0 &&
                               !text.includes('keyboard_arrow_') &&
                               item.querySelector('.rz-navigation-item-link') != null;
                    });
                }");
                Assert.True(inactiveItemIndex >= 0, "The menu has no inactive leaf entry to select.");

                var inactiveItem = page.Locator(".rz-panel-menu .rz-navigation-item-wrapper")
                    .Nth(inactiveItemIndex)
                    .Locator(".rz-navigation-item-link");
                var selectedLabel = (await inactiveItem.InnerTextAsync()).Trim();
                await inactiveItem.ClickAsync();
                await page.WaitForFunctionAsync(@"label => {
                    const item = Array.from(document.querySelectorAll('.rz-panel-menu .rz-navigation-item-wrapper'))
                        .find(element => element.innerText.trim() === label);
                    return item?.classList.contains('rz-navigation-item-wrapper-active') ?? false;
                }", selectedLabel, new PageWaitForFunctionOptions { Timeout = 5_000 });
            }

            Assert.Equal(1, await page.Locator(".rz-layout > .dash-radzen-header > .rz-sidebar-toggle").CountAsync());
            Assert.Equal(1, await page.Locator(".rz-layout > .rz-sidebar").CountAsync());
            Assert.Equal(1, await page.Locator(".rz-layout > .rz-body").CountAsync());

            const string Geometry = @"() => {
                const rect = selector => {
                    const bounds = document.querySelector(selector).getBoundingClientRect();
                    return { left: bounds.left, right: bounds.right, top: bounds.top, bottom: bounds.bottom, width: bounds.width };
                };
                return { header: rect('.dash-radzen-header'), sidebar: rect('.rz-sidebar'), body: rect('.rz-body') };
            }";
            var expanded = await page.EvaluateAsync<JsonElement>(Geometry);
            var expandedBody = expanded.GetProperty("body");
            var expandedSidebar = expanded.GetProperty("sidebar");
            Assert.True(
                expandedBody.GetProperty("left").GetDouble() >= expandedSidebar.GetProperty("right").GetDouble() - 1,
                "The dashboard must start to the right of the menu, not under it.");

            await page.Locator(".rz-sidebar-toggle").ClickAsync();
            await page.WaitForFunctionAsync(@"() => {
                const panel = document.querySelector('.rz-sidebar');
                if (panel == null || !panel.classList.contains('rz-sidebar-collapsed') || !panel.inert) return false;
                const style = getComputedStyle(panel);
                return Number.parseFloat(style.width) <= 1 && Number(style.opacity) === 0;
            }", null, new PageWaitForFunctionOptions { Timeout = 5_000 });

            var collapsed = await page.EvaluateAsync<JsonElement>(Geometry);
            Assert.Equal(
                expanded.GetProperty("header").GetProperty("top").GetDouble(),
                collapsed.GetProperty("header").GetProperty("top").GetDouble(),
                precision: 1);
            Assert.Equal(
                expandedBody.GetProperty("top").GetDouble(),
                collapsed.GetProperty("body").GetProperty("top").GetDouble(),
                precision: 1);
            Assert.True(
                collapsed.GetProperty("body").GetProperty("width").GetDouble() > expandedBody.GetProperty("width").GetDouble(),
                "The dashboard should use the space freed by the hidden menu.");

            await page.Locator(".rz-sidebar-toggle").ClickAsync();
            await page.WaitForFunctionAsync(@"() => {
                const panel = document.querySelector('.rz-sidebar');
                return panel != null && panel.classList.contains('rz-sidebar-expanded') && !panel.inert;
            }", null, new PageWaitForFunctionOptions { Timeout = 5_000 });
        }
        finally
        {
            await page.CloseAsync();
        }
    }
}
