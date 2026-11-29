using System.Text.Json.Nodes;
using AzurePipelines.Guidelines.Mcp.Host;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace AzurePipelines.Guidelines.Mcp.Tests.Host;

public sealed class DiscoveryResponseFilterTests
{
    [Fact]
    public async Task Filters_GivenDiscoveryRequestAndResponse_ShouldLogAndForwardBothMessages()
    {
        // Arrange
        ILogger logger = Substitute.For<ILogger>();
        logger.IsEnabled(LogLevel.Information).Returns(true);
        ILoggerFactory factory = Substitute.For<ILoggerFactory>();
        factory.CreateLogger(Arg.Any<string>()).Returns(logger);
        DiscoveryResponseLogger responseLogger = new(new Logger<DiscoveryResponseLogger>(factory));
        using ServiceProvider services = new ServiceCollection().AddSingleton(responseLogger).BuildServiceProvider();
        await using StreamServerTransport transport = new(new MemoryStream(), new MemoryStream());
        await using McpServer server = McpServer.Create(transport, new McpServerOptions());
        JsonRpcRequest request = new()
        {
            Id = new RequestId(1),
            Method = "tools/list"
        };
        MessageContext incoming = new(server, request)
        {
            Services = services
        };
        int forwarded = 0;
        using CancellationTokenSource cancellation = new();
        McpMessageHandler next = (context, token) =>
        {
            token.Should().Be(cancellation.Token);
            forwarded++;
            return Task.CompletedTask;
        };

        // Act
        await DiscoveryResponseLogger.CreateIncomingFilter(next)(incoming, cancellation.Token);
        JsonRpcResponse response = new()
        {
            Id = request.Id,
            Context = request.Context,
            Result = JsonValue.Create("metadata")
        };
        await DiscoveryResponseLogger.CreateOutgoingFilter(next)(new MessageContext(server, response) { Services = services }, cancellation.Token);

        // Assert
        forwarded.Should().Be(2);
        string message = logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments()[2]!.ToString()!)
            .Should().ContainSingle().Subject;
        message.Should().Contain("tools/list").And.Contain("metadata");
    }

    [Fact]
    public async Task Filters_GivenNoLoggerService_ShouldForwardWithoutMarkingRequest()
    {
        // Arrange
        await using StreamServerTransport transport = new(new MemoryStream(), new MemoryStream());
        await using McpServer server = McpServer.Create(transport, new McpServerOptions());
        JsonRpcRequest request = new()
        {
            Id = new RequestId(1),
            Method = "tools/list"
        };
        MessageContext context = new(server, request);
        bool forwarded = false;
        McpMessageHandler next = (_, _) =>
        {
            forwarded = true;
            return Task.CompletedTask;
        };

        // Act
        await DiscoveryResponseLogger.CreateIncomingFilter(next)(context, CancellationToken.None);

        // Assert
        forwarded.Should().BeTrue();
        request.Context.Should().BeNull();
    }
}
