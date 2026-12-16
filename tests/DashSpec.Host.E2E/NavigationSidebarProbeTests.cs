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
        var hostProjectDirectory = DashSpecWebApplicationFactory.ResolveHostProjectDirectory();
        var hostModulePath = Path.GetFullPath(Path.Combine(
            hostProjectDirectory, "..", "..", "samples", "ai-landscape", "ai-host.ds"));
        using var factory = new DashSpecWebApplicationFactory(hostModulePath);
        _ = factory.CreateClient();

        var page = await playwright.Browser.NewPageAsync();
        try
        {
            await page.GotoAsync(factory.BaseUrl + "/", new PageGotoOptions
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

            var inactiveItems = page.Locator(
                ".rz-panel-menu .rz-navigation-item-wrapper:not(.rz-navigation-item-wrapper-active) .rz-navigation-item-link");
            Assert.True(await inactiveItems.CountAsync() > 0, "The menu has no inactive entry to select.");

            var inactiveItem = inactiveItems.First;
            var selectedLabel = (await inactiveItem.InnerTextAsync()).Trim();
            await inactiveItem.ClickAsync();
            await page.WaitForFunctionAsync(@"label => {
                const item = Array.from(document.querySelectorAll('.rz-panel-menu .rz-navigation-item-wrapper'))
                    .find(element => element.innerText.trim() === label);
                return item?.classList.contains('rz-navigation-item-wrapper-active') ?? false;
            }", selectedLabel, new PageWaitForFunctionOptions { Timeout = 5_000 });

            await page.Locator(".rz-sidebar-toggle").ClickAsync();
            await page.WaitForFunctionAsync(@"() => {
                const panel = document.querySelector('.rz-sidebar');
                if (panel == null) return false;

                const bounds = panel.getBoundingClientRect();
                return panel.classList.contains('rz-sidebar-collapsed') &&
                       bounds.right <= 0 &&
                       Number(getComputedStyle(panel).opacity) === 0;
            }", null, new PageWaitForFunctionOptions { Timeout = 5_000 });
        }
        finally
        {
            await page.CloseAsync();
        }
    }
}
