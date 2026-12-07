using BlazorSprintBoard.Client.Pages;
using BlazorSprintBoard.Client.Services;
using BlazorSprintBoard.Core.Services;
using System.Net.Http;

namespace BlazorSprintBoard.Client.Tests;

public sealed class HomePageTests : BunitContext
{
    public HomePageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddSingleton<SprintBoardService>();
        Services.AddScoped<LocalStorageBoardProvider>();
        Services.AddSingleton<SimulatedApiBoardProvider>();
        Services.AddScoped(_ => new HttpClient());
        Services.AddScoped<HttpApiBoardProvider>();
        Services.AddScoped<BoardStateService>();
    }

    [Fact]
    public void HomePage_RendersColumnsAndSeededTasks()
    {
        var cut = Render<Home>();

        Assert.Contains("Backlog", cut.Markup);
        Assert.Contains("In Progress", cut.Markup);
        Assert.Contains("Code Review", cut.Markup);
        Assert.Contains("Done", cut.Markup);
        Assert.Contains("Fix drag-and-drop column edge case", cut.Markup);
    }

    [Fact]
    public void HomePage_AddingTask_DisplaysNewTaskOnBoard()
    {
        var cut = Render<Home>();

        cut.Find("input[placeholder*='flaky CI cache']").Change("Stabilize integration test");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Stabilize integration test", cut.Markup);
        });
    }

    [Fact]
    public void HomePage_SimulatedApiFailure_ShowsWarningBanner()
    {
        var cut = Render<Home>();

        // Switch mode to SimulatedApi
        cut.Find("select").Change(SyncMode.SimulatedApi.ToString());

        // Toggle "Simulate API Failure"
        cut.Find("#simFailureSwitch").Change(true);

        // Trigger sync
        //cut.Find("button:contains('Sync Now')").Click();
        cut.Find("#syncNowBtn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("alert-warning", cut.Markup);
            Assert.Contains("Simulated", cut.Markup);
        });
    }
}