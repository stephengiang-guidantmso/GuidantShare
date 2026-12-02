using GuidantShare.Api.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace GuidantShare.Tests.Unit;

[Trait("Category", "Unit")]
public class AuthOptionsTests
{
    private class Env : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "";
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    [Fact]
    public void Two_step_is_required_by_default()
    {
        Assert.True(new AuthOptions().TwoFactorRequired);
        Assert.True(new AuthOptions { TwoFactor = "required" }.TwoFactorRequired);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Turning_two_step_off_is_refused_outside_development(string environment)
    {
        var off = new AuthOptions { TwoFactor = "Off" };
        Assert.Throws<InvalidOperationException>(() => off.EnsureSafe(new Env { EnvironmentName = environment }));
        new AuthOptions().EnsureSafe(new Env { EnvironmentName = environment });          // required is always fine
    }

    [Fact]
    public void Turning_two_step_off_is_allowed_in_development()
    {
        new AuthOptions { TwoFactor = "Off" }.EnsureSafe(new Env { EnvironmentName = "Development" });
    }
}
