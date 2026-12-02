using System.Net;
using GuidantShare.Core;
using GuidantShare.Tests.Support;

namespace GuidantShare.Tests.Integration;

/// <summary>Every download is recorded, and each person has a daily limit so a stolen session can't copy everything.</summary>
[Trait("Category", "Integration")]
public class DownloadLimitIntegrationTests : IAsyncLifetime
{
    private readonly FakeShareFile _sf = new();
    private readonly TestApp _app;
    private ApiClient _user = null!, _admin = null!;
    public DownloadLimitIntegrationTests()
    {
        _app = new TestApp(_sf);
        _app.Setting("Download__MaxFilesPerDay", "2");
    }

    public async Task InitializeAsync()
    {
        await _app.AddUserAsync("user@test.local", Roles.User); await _app.AddUserAsync("admin@test.local", Roles.SuperAdmin);
        _user = _app.NewClient(); await _user.Login("user@test.local");
        _admin = _app.NewClient(); await _admin.Login("admin@test.local");
    }
    public Task DisposeAsync() { _app.Dispose(); return Task.CompletedTask; }

    [Fact]
    public async Task The_third_download_of_the_day_is_refused_and_the_first_two_are_recorded()
    {
        var root = _sf.AddFolder().Id; var files = Enumerable.Range(1, 3).Select(i => _sf.AddFile(root, $"f{i}.csv")).ToList();
        var url = _app.Seed("Aetna", Direction.Download, root);
        Assert.Equal(HttpStatusCode.OK, (await _user.Raw($"{url}/files/{files[0].Id}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _user.Raw($"{url}/files/{files[1].Id}/download")).StatusCode);
        var third = await _user.Raw($"{url}/files/{files[2].Id}/download");
        Assert.Equal((HttpStatusCode)429, third.StatusCode); Assert.Contains("Daily download limit", await third.Content.ReadAsStringAsync());
        Assert.Equal(2, _sf.Downloads.Count);

        var audit = (await _admin.Get("/api/audit")).Json.GetProperty("downloads").EnumerateArray().ToList();
        Assert.Equal(new[] { "f2.csv", "f1.csv" }, audit.Select(d => d.GetProperty("file").GetString()));   // newest first
        Assert.All(audit, d => { Assert.Equal("user@test.local", d.GetProperty("who").GetString()); Assert.Equal("Aetna", d.GetProperty("plan").GetString()); });
    }

    [Fact]
    public async Task The_limit_is_per_person()
    {
        var root = _sf.AddFolder().Id; var f = _sf.AddFile(root, "a.csv");
        var url = _app.Seed("Aetna", Direction.Download, root);
        for (var i = 0; i < 2; i++) await _user.Raw($"{url}/files/{f.Id}/download");
        Assert.Equal((HttpStatusCode)429, (await _user.Raw($"{url}/files/{f.Id}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.Raw($"{url}/files/{f.Id}/download")).StatusCode);
    }
}
