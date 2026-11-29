using System.Text.Json.Nodes;
using AzurePipelines.Guidelines.Mcp.Host;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;

namespace AzurePipelines.Guidelines.Mcp.Tests.Host;

public sealed class DiscoveryResponseLoggingTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("false")]
    [InlineData("invalid")]
    public void FromValue_WhenValueIsNotTrue_ShouldDisableResponseLogging(string? value)
    {
        DiscoveryResponseLoggingOptions options = DiscoveryResponseLoggingOptions.FromValue(value);

        options.Enabled.Should().BeFalse();
    }

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    public void FromValue_WhenValueIsTrue_ShouldEnableResponseLogging(string value)
    {
        DiscoveryResponseLoggingOptions options = DiscoveryResponseLoggingOptions.FromValue(value);

        options.Enabled.Should().BeTrue();
    }

    [Theory]
    [InlineData("initialize")]
    [InlineData("server/discover")]
    [InlineData("tools/list")]
    [InlineData("resources/list")]
    [InlineData("resources/templates/list")]
    [InlineData("prompts/list")]
    public void IsDiscoveryMethod_WhenMethodIsAllowlisted_ShouldReturnTrue(string method)
    {
        DiscoveryResponseLogger.IsDiscoveryMethod(method).Should().BeTrue();
    }

    [Theory]
    [InlineData("tools/call")]
    [InlineData("resources/read")]
    [InlineData("prompts/get")]
    [InlineData("notifications/tools/list_changed")]
    [InlineData("initialize ")]
    [InlineData("TOOLS/LIST")]
    public void IsDiscoveryMethod_WhenMethodIsNotAllowlisted_ShouldReturnFalse(string method)
    {
        DiscoveryResponseLogger.IsDiscoveryMethod(method).Should().BeFalse();
    }

    [Fact]
    public void LogResponse_GivenCollidingRequestIds_ShouldLogOnlyDiscoveryResponse()
    {
        // Arrange
        ILogger logger = Substitute.For<ILogger>();
        logger.IsEnabled(LogLevel.Information).Returns(true);
        ILoggerFactory factory = Substitute.For<ILoggerFactory>();
        factory.CreateLogger(Arg.Any<string>()).Returns(logger);
        DiscoveryResponseLogger sut = new(new Logger<DiscoveryResponseLogger>(factory));
        JsonRpcRequest discovery = new()
        {
            Id = new RequestId(1),
            Method = "tools/list"
        };
        JsonRpcRequest toolCall = new()
        {
            Id = new RequestId(1),
            Method = "tools/call",
            Context = new JsonRpcMessageContext(),
        };
        DiscoveryResponseLogger.RecordRequest(discovery);
        DiscoveryResponseLogger.RecordRequest(toolCall);
        JsonRpcResponse sensitive = new()
        {
            Id = toolCall.Id,
            Context = toolCall.Context,
            Result = JsonValue.Create("private tool content"),
        };
        JsonRpcResponse advertised = new()
        {
            Id = discovery.Id,
            Context = discovery.Context,
            Result = JsonValue.Create("public tool metadata"),
        };

        // Act
        sut.LogResponse(sensitive);
        sut.LogResponse(advertised);
        sut.LogResponse(advertised);

        // Assert
        string[] messages = logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments()[2]!.ToString()!)
            .ToArray();
        messages.Should().ContainSingle().Which.Should().Contain("tools/list").And.Contain("public tool metadata");
        messages.Should().NotContain(message => message.Contains("private tool content", StringComparison.Ordinal));
    }

    [Fact]
    public void LogResponse_GivenOversizedDiscoveryPayload_ShouldTruncateIt()
    {
        // Arrange
        ILogger logger = Substitute.For<ILogger>();
        logger.IsEnabled(LogLevel.Information).Returns(true);
        ILoggerFactory factory = Substitute.For<ILoggerFactory>();
        factory.CreateLogger(Arg.Any<string>()).Returns(logger);
        DiscoveryResponseLogger sut = new(new Logger<DiscoveryResponseLogger>(factory));
        JsonRpcRequest request = new()
        {
            Id = new RequestId(2),
            Method = "server/discover"
        };
        DiscoveryResponseLogger.RecordRequest(request);
        JsonRpcResponse response = new()
        {
            Id = request.Id,
            Context = request.Context,
            Result = JsonValue.Create(new string('x', 40_000)),
        };

        // Act
        sut.LogResponse(response);

        // Assert
        string message = logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments()[2]!.ToString()!)
            .Should().ContainSingle().Subject;
        message.Should().Contain("server/discover").And.EndWith("... [truncated]");
        message.Should().NotContain(new string('x', 40_000));
    }

    [Fact]
    public void LogResponse_GivenUnmarkedResponse_ShouldNotLog()
    {
        // Arrange
        ILogger logger = Substitute.For<ILogger>();
        ILoggerFactory factory = Substitute.For<ILoggerFactory>();
        factory.CreateLogger(Arg.Any<string>()).Returns(logger);
        DiscoveryResponseLogger sut = new(new Logger<DiscoveryResponseLogger>(factory));
        JsonRpcResponse response = new()
        {
            Id = new RequestId(1),
            Result = JsonValue.Create("sensitive")
        };

        // Act
        sut.LogResponse(response);

        // Assert
        logger.ReceivedCalls().Should().BeEmpty();
    }
}
