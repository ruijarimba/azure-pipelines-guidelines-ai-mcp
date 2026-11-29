using AzurePipelines.Guidelines.Mcp.Host;
using FluentAssertions;
using Xunit;

namespace AzurePipelines.Guidelines.Mcp.Tests.Host;

public sealed class McpHostStartupTests
{
    [Fact]
    public async Task RunSseAsync_GivenInvalidAllowedOrigin_ShouldFailBeforeListening()
    {
        // Arrange
        string[] args = ["--MCP_ALLOWED_ORIGINS", "*"];

        // Act
        Func<Task> act = () => McpHostStartup.RunSseAsync(args);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("MCP_ALLOWED_ORIGINS*");
    }

    [Fact]
    public async Task RunSseAsync_GivenCancelledStartup_ShouldNotStartListening()
    {
        // Arrange
        string[] args = ["--urls", "http://127.0.0.1:0", "--MCP_ALLOWED_ORIGINS", "http://localhost"];
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        // Act
        Func<Task> act = () => McpHostStartup.RunSseAsync(args, cancellation.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
