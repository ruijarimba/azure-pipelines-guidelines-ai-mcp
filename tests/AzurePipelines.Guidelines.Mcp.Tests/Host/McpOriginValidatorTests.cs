using AzurePipelines.Guidelines.Mcp.Host;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AzurePipelines.Guidelines.Mcp.Tests.Host;

public sealed class McpOriginValidatorTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("http://localhost:5050", true)]
    [InlineData("http://localhost:5051", false)]
    [InlineData("https://localhost:5050", false)]
    [InlineData("https://example.invalid", false)]
    [InlineData("null", false)]
    [InlineData("http://localhost:5050/path", false)]
    [InlineData("http://user@localhost:5050", false)]
    public void IsAllowed_GivenLocalRequest_ShouldValidateOrigin(string? origin, bool expected)
    {
        // Arrange
        DefaultHttpContext context = new();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost", 5050);
        if (origin is not null)
        {
            context.Request.Headers.Origin = origin;
        }

        IConfiguration configuration = new ConfigurationBuilder().Build();

        // Act
        bool allowed = McpOriginValidator.IsAllowed(context.Request, configuration);

        // Assert
        allowed.Should().Be(expected);
    }

    [Fact]
    public void IsAllowed_GivenConfiguredOrigin_ShouldAllowIt()
    {
        // Arrange
        DefaultHttpContext context = new();
        context.Request.Headers.Origin = "https://client.example";
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["MCP_ALLOWED_ORIGINS"] = "https://client.example" }).Build();

        // Act
        bool allowed = McpOriginValidator.IsAllowed(context.Request, configuration);

        // Assert
        allowed.Should().BeTrue();
    }

    [Fact]
    public void IsAllowed_GivenMultipleOrigins_ShouldRejectThem()
    {
        // Arrange
        DefaultHttpContext context = new();
        context.Request.Headers.Append("Origin", "http://localhost:5050");
        context.Request.Headers.Append("Origin", "https://example.invalid");
        IConfiguration configuration = new ConfigurationBuilder().Build();

        // Act
        bool allowed = McpOriginValidator.IsAllowed(context.Request, configuration);

        // Assert
        allowed.Should().BeFalse();
    }

    [Fact]
    public void ValidateConfiguration_GivenNoOrigins_ShouldSucceed()
    {
        // Arrange
        IConfiguration configuration = new ConfigurationBuilder().Build();

        // Act
        Action act = () => McpOriginValidator.ValidateConfiguration(configuration);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void IsAllowed_GivenInvalidRequestHost_ShouldRejectOrigin()
    {
        // Arrange
        DefaultHttpContext context = new();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("invalid host");
        context.Request.Headers.Origin = "http://localhost:5050";
        IConfiguration configuration = new ConfigurationBuilder().Build();

        // Act
        bool allowed = McpOriginValidator.IsAllowed(context.Request, configuration);

        // Assert
        allowed.Should().BeFalse();
    }

    [Theory]
    [InlineData("https://example.test/path")]
    [InlineData("*")]
    [InlineData("null")]
    public void ValidateConfiguration_GivenInvalidOrigin_ShouldRejectConfiguration(string origin)
    {
        // Arrange
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["MCP_ALLOWED_ORIGINS"] = origin }).Build();

        // Act
        Action act = () => McpOriginValidator.ValidateConfiguration(configuration);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("MCP_ALLOWED_ORIGINS*");
    }
}
