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
        var page = await playwright.Browser.NewPageAsync();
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

            var activeItems = page.Locator(".rz-panel-menu .rz-navigation-item-wrapper-active");
            Assert.True(await activeItems.CountAsync() > 0, "The current navigation entry isn't highlighted.");
            await page.WaitForFunctionAsync(@"() => {
                const sidebar = document.querySelector('.rz-sidebar');
                const content = document.querySelector('.dash-home-column');
                if (sidebar == null || content == null) return false;

                return content.getBoundingClientRect().left >= sidebar.getBoundingClientRect().right;
            }", null, new PageWaitForFunctionOptions { Timeout = 5_000 });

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

            var toggleBefore = await page.EvaluateAsync<double[]>(@"() => {
                const b = document.querySelector('.rz-sidebar-toggle').getBoundingClientRect();
                const sidebar = document.querySelector('.rz-sidebar').getBoundingClientRect();
                return [b.top, b.left, b.bottom, sidebar.top];
            }");
            Assert.True(
                toggleBefore[3] >= toggleBefore[2] - 1,
                "The expanded panel overlaps the toggle: it must start below the hamburger row.");

            await page.Locator(".rz-sidebar-toggle").ClickAsync();
            await page.WaitForFunctionAsync(@"() => {
                const panel = document.querySelector('.rz-sidebar');
                if (panel == null) return false;

                return panel.classList.contains('rz-sidebar-collapsed') &&
                       panel.getBoundingClientRect().width <= 1 &&
                       Number(getComputedStyle(panel).opacity) === 0;
            }", null, new PageWaitForFunctionOptions { Timeout = 5_000 });

            var toggleAfter = await page.EvaluateAsync<double[]>(@"() => {
                const b = document.querySelector('.rz-sidebar-toggle').getBoundingClientRect();
                return [b.top, b.left];
            }");
            Assert.Equal(toggleBefore[0], toggleAfter[0], 1);
            Assert.Equal(toggleBefore[1], toggleAfter[1], 1);
        }
        finally
        {
            await page.CloseAsync();
        }
    }

    [Fact]
    public async Task Settings_root_renders_with_a_section_selected()
    {
        var hostProjectDirectory = DashSpecWebApplicationFactory.ResolveHostProjectDirectory();
        var hostModulePath = Path.GetFullPath(Path.Combine(
            hostProjectDirectory, "..", "..", "samples", "ai-landscape", "ai-host.ds"));
        using var factory = new DashSpecWebApplicationFactory(hostModulePath);
        _ = factory.CreateClient();
        var page = await playwright.Browser.NewPageAsync();
        try
        {
            await page.GotoAsync(factory.BaseUrl + "/admin", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 180_000,
            });
            await page.WaitForSelectorAsync(".admin-header h1", new PageWaitForSelectorOptions
            {
                Timeout = 60_000,
            });

            Assert.Equal("Settings", (await page.Locator(".admin-header h1").InnerTextAsync()).Trim());
            Assert.Equal("/admin", new Uri(page.Url).AbsolutePath.TrimEnd('/'));
            Assert.True(await page.Locator(".admin-shell .rz-sidebar .rz-panel-menu .rz-navigation-item").CountAsync() > 0);
            Assert.True(await page.Locator(".admin-shell .rz-sidebar .rz-navigation-item-wrapper-active").CountAsync() > 0);
            Assert.True(await page.Locator(".admin-data-lead").CountAsync() > 0);
        }
        finally
        {
            await page.CloseAsync();
        }
    }
}
