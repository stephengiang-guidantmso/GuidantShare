using System.Net;
using GuidantShare.Core;
using GuidantShare.Tests.Support;

namespace GuidantShare.Tests.Integration;

/// <summary>Downloading: the site fetches the file from ShareFile and passes it on, so users need no ShareFile account.</summary>
[Trait("Category", "Integration")]
public class DownloadIntegrationTests : IAsyncLifetime
{
    private readonly FakeShareFile _sf = new();
    private readonly TestApp _app;
    private ApiClient _user = null!;
    public DownloadIntegrationTests() => _app = new TestApp(_sf);

    public async Task InitializeAsync()
    {
        await _app.AddUserAsync("user@test.local", Roles.User);
        _user = _app.NewClient(); await _user.Login("user@test.local");
    }
    public Task DisposeAsync() { _app.Dispose(); return Task.CompletedTask; }

    private static string Url(string folderUrl, string fileId, string? folder = null) =>
        $"{folderUrl}/files/{fileId}/download" + (folder == null ? "" : $"?folder={folder}");

    [Fact]
    public async Task A_listed_file_downloads_with_its_bytes_and_name()
    {
        var root = _sf.AddFolder().Id; var file = _sf.AddFile(root, "claims 1.csv", 4); _sf.Bytes[file.Id] = new byte[] { 1, 2, 3, 4 };
        var url = _app.Seed("Aetna", Direction.Download, root);
        var r = await _user.Raw(Url(url, file.Id));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, await r.Content.ReadAsByteArrayAsync());
        Assert.Contains("claims 1.csv", r.Content.Headers.ContentDisposition!.ToString().Replace("\"", ""));
        Assert.Contains("no-store", r.Headers.CacheControl!.ToString());
        Assert.Equal(new[] { file.Id }, _sf.Downloads);
    }

    [Fact]
    public async Task A_file_in_a_subfolder_downloads_when_reached_through_its_folder()
    {
        var root = _sf.AddFolder().Id; var sub = _sf.AddFolder(name: "Quality", parentId: root); var file = _sf.AddFile(sub.Id, "q.pdf");
        var url = _app.Seed("Clever Care", Direction.Download, root);
        await _user.Get($"{url}/files?refresh=true");                                   // opening the folder is what makes the subfolder reachable
        Assert.Equal(HttpStatusCode.OK, (await _user.Raw(Url(url, file.Id, sub.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _user.Raw(Url(url, file.Id))).StatusCode);   // not in the top folder
    }

    [Fact]
    public async Task A_file_that_is_not_in_the_folder_cannot_be_fetched_by_its_id()
    {
        var root = _sf.AddFolder().Id; var other = _sf.AddFolder(name: "Other").Id; var secret = _sf.AddFile(other, "secret.csv");
        var url = _app.Seed("Aetna", Direction.Download, root);
        Assert.Equal(HttpStatusCode.NotFound, (await _user.Raw(Url(url, secret.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _user.Raw(Url(url, secret.Id, other))).StatusCode);   // a folder outside the plan
        Assert.Empty(_sf.Downloads);
    }

    [Fact]
    public async Task A_folder_id_is_not_a_file()
    {
        var root = _sf.AddFolder().Id; var sub = _sf.AddFolder(name: "Sub", parentId: root);
        var url = _app.Seed("Aetna", Direction.Download, root);
        Assert.Equal(HttpStatusCode.NotFound, (await _user.Raw(Url(url, sub.Id))).StatusCode);
    }

    [Fact]
    public async Task Files_in_upload_folders_can_be_downloaded_too()
    {
        var root = _sf.AddFolder().Id; var file = _sf.AddFile(root, "outgoing.csv");
        var url = _app.Seed("Aetna", Direction.Upload, root);
        var r = await _user.Raw(Url(url, file.Id));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); Assert.Equal("content of outgoing.csv", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_plans_and_folders_are_404_and_signed_out_users_are_refused()
    {
        var root = _sf.AddFolder().Id; var file = _sf.AddFile(root, "a.csv");
        var url = _app.Seed("Aetna", Direction.Download, root);
        Assert.Equal(HttpStatusCode.NotFound, (await _user.Raw($"/api/plans/nope/folders/x/files/{file.Id}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _user.Raw($"/api/plans/aetna/folders/nope/files/{file.Id}/download")).StatusCode);
        var anon = _app.NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.Raw(Url(url, file.Id))).StatusCode);
        Assert.Empty(_sf.Downloads);
    }

    [Fact]
    public async Task A_plan_removed_in_FileSync_can_no_longer_be_downloaded_from()
    {
        var root = _sf.AddFolder().Id; var file = _sf.AddFile(root, "a.csv");
        var url = _app.Seed("Aetna", Direction.Download, root);
        Assert.Equal(HttpStatusCode.OK, (await _user.Raw(Url(url, file.Id))).StatusCode);
        _app.FileSync.Plans.Clear();
        await _user.Get("/api/plans?refresh=true");
        Assert.Equal(HttpStatusCode.NotFound, (await _user.Raw(Url(url, file.Id))).StatusCode);
    }

    [Fact]
    public async Task A_disconnected_sharefile_and_an_outage_give_503_and_502()
    {
        var root = _sf.AddFolder().Id; var file = _sf.AddFile(root, "a.csv");
        var url = _app.Seed("Aetna", Direction.Download, root);
        _sf.DownloadError = new HttpRequestException("ShareFile refused the download (500).");
        Assert.Equal(HttpStatusCode.BadGateway, (await _user.Raw(Url(url, file.Id))).StatusCode);
        _sf.DownloadError = null; _sf.Disconnected = true;
        var r = await _user.Raw(Url(url, file.Id));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Contains("disconnected", await r.Content.ReadAsStringAsync());
    }
}
