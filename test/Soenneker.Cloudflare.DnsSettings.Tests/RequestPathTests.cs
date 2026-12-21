using System;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace Soenneker.Cloudflare.DnsSettings.Tests;

public sealed class RequestPathTests
{
    [Test]
    public void Builders_preserve_the_configured_base_url_and_path_parameters()
    {
        using var adapter = new HttpClientRequestAdapter(new AnonymousAuthenticationProvider()) { BaseUrl = "https://example.invalid/custom" };

        Uri dnssec = CloudflareDnsSettingsUtil.BuildDnssec(adapter, "abc-123").ToGetRequestInformation().URI;
        if (dnssec.AbsoluteUri != "https://example.invalid/custom/zones/abc-123/dnssec")
            throw new InvalidOperationException($"Unexpected request URI {dnssec}");
    }
}
