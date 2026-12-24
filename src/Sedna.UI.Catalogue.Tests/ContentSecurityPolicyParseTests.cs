using Sedna.UI.Catalogue.Http;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>The policy is read out of the documentation: a document without its block is an error, and the block is served whole.</summary>
public class ContentSecurityPolicyParseTests
{
    [Fact]
    public void Documentation_without_the_policy_block_is_an_error_not_an_empty_policy()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ContentSecurityPolicy.Parse("# Getting started\n\nNo policy here.\n"));

        Assert.Contains("A policy for a Blazor Web App", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_block_is_read_as_one_line()
    {
        var policy = ContentSecurityPolicy.Parse(
            "A policy for a Blazor Web App on Sedna.UI\n\n```text\ndefault-src 'self';\n  img-src 'self' data:;\n  script-src 'self' 'nonce-{nonce}'\n```\n");

        Assert.Equal(
            "default-src 'self'; img-src 'self' data:; script-src 'self' 'nonce-{nonce}'",
            policy);
    }
}
