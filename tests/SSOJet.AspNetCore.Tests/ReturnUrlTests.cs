using System.Net;

namespace SSOJet.AspNetCore.Tests;

public class ReturnUrlTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/private")]
    [InlineData("/a/b?c=d&e=%2F#frag")]
    [InlineData("/caf%C3%A9")]
    public void Local_paths_are_safe(string url) => Assert.True(ReturnUrl.IsSafe(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("private")]
    [InlineData("https://evil.test/")]
    [InlineData("//evil.test")]
    [InlineData("/\\evil.test")]
    [InlineData("\\\\evil.test")]
    [InlineData("/%2F/evil.test")]
    [InlineData("/%2f%2fevil.test")]
    [InlineData("%2F%2Fevil.test")]
    [InlineData("/%5Cevil.test")]
    [InlineData("/%252F%252Fevil.test")]
    [InlineData("/%25252F%25252Fevil.test")]
    [InlineData("/a\\b")]
    [InlineData("/a\r\nLocation: x")]
    [InlineData("/a%0d%0aSet-Cookie:x")]
    [InlineData("/\t/evil.test")]
    [InlineData("javascript:alert(1)")]
    public void Unsafe_targets_are_refused(string? url) => Assert.False(ReturnUrl.IsSafe(url));

    [Fact]
    public void Very_long_urls_are_refused() => Assert.False(ReturnUrl.IsSafe("/" + new string('a', 3000)));

    [Fact]
    public void OrDefault_falls_back()
    {
        Assert.Equal("/home", ReturnUrl.OrDefault("//evil", "/home"));
        Assert.Equal("/x", ReturnUrl.OrDefault("/x"));
        Assert.Equal("/", ReturnUrl.OrDefault(null));
    }

    [Theory]
    [InlineData("https://evil.test/")]
    [InlineData("//evil.test")]
    [InlineData("/%2F%2Fevil.test")]
    public async Task Login_ignores_unsafe_return_urls(string returnUrl)
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.LoginAsync(returnUrl);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }
}
